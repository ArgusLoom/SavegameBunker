using SavegameBunker.Core.Catalog;
using SavegameBunker.Core.Domain;
using SavegameBunker.Core.Outcomes;
using SavegameBunker.Core.Progress;

namespace SavegameBunker.Core.Backup;

/// <summary>An archive on the backup volume, named by game and archive name.</summary>
/// <param name="Game">The game the archive belongs to.</param>
/// <param name="Name">The archive's file name.</param>
/// <param name="FullPath">The archive's full path on the backup volume.</param>
public sealed record BackupArchiveRef(GameId Game, ArchiveName Name, string FullPath);

/// <summary>
/// How a caller wants <c>EnsureBackup</c> to behave. Three named presets exist because the callers
/// differ in exactly these two choices; a caller never builds its own combination.
/// </summary>
/// <param name="AllowReuse">
/// True when an existing complete archive that still matches the save folder may be returned
/// instead of writing a new one (OD8). "Back up anyway" turns this off.
/// </param>
/// <param name="AllowPartial">
/// True when unreadable files may be skipped and the rest packed into a <c>-partial</c> archive.
/// False makes unreadable files a failure that names the file instead of an incomplete archive.
/// </param>
public sealed record EnsureBackupOptions(bool AllowReuse, bool AllowPartial)
{
    /// <summary>The Backup button: reuse a matching archive, and keep what could be read when something could not.</summary>
    public static EnsureBackupOptions ForBackupButton { get; } = new(AllowReuse: true, AllowPartial: true);

    /// <summary>"Back up anyway": always write a new archive; verification is never skipped.</summary>
    public static EnsureBackupOptions ForBackupAnyway { get; } = new(AllowReuse: false, AllowPartial: true);

    /// <summary>
    /// The restore safety copy. It may reuse a matching archive but must not write a partial one:
    /// restore probes readability first and stops before any write, naming the unreadable file
    /// (OD20), so the result is <c>Failed(SaveFilesUnreadable)</c> and the current saves are left
    /// alone. The "partial archive stays" rule of the Backup button does not apply to a restore.
    /// </summary>
    public static EnsureBackupOptions ForRestoreSafetyCopy { get; } = new(AllowReuse: true, AllowPartial: false);
}

/// <summary>Why there was nothing to protect.</summary>
public enum NothingToProtectReason
{
    /// <summary>The save folder does not exist.</summary>
    SaveFolderMissing,

    /// <summary>The save folder exists and was read completely, and holds no file.</summary>
    SaveFolderEmpty,
}

/// <summary>What a backup noticed that is worth telling the user even though it went through.</summary>
public enum BackupNoteKind
{
    /// <summary>A folder named <c>.savegamebunker</c> in the save folder was left out, because that name belongs to the archive's own bookkeeping (OD12).</summary>
    LeftOutFolder,
}

/// <summary>One informational note attached to a result.</summary>
/// <param name="Kind">What was noticed.</param>
/// <param name="RelativePath">The path it concerns, below the save folder, with forward slashes.</param>
public sealed record BackupNote(BackupNoteKind Kind, string RelativePath);

/// <summary>Everything <see cref="IBackupEngine.EnsureBackupAsync"/> needs for one call.</summary>
/// <param name="Catalog">The loaded catalog.</param>
/// <param name="Game">The game to protect.</param>
/// <param name="Options">How the call behaves; one of the named presets.</param>
/// <param name="Operation">The operation the call belongs to.</param>
public sealed record EnsureBackupRequest(CatalogLoad Catalog, GameId Game, EnsureBackupOptions Options, OperationId Operation)
{
    /// <summary>
    /// The loaded catalog: the backup root resolves next to the catalog file, and every game's archive
    /// folder enters the overlap check (CAT-03), so the engine needs the whole catalog, not one game.
    /// </summary>
    public CatalogLoad Catalog { get; } = Catalog ?? throw new ArgumentNullException(nameof(Catalog));

    /// <summary>How the call behaves; one of the named presets.</summary>
    public EnsureBackupOptions Options { get; } = Options ?? throw new ArgumentNullException(nameof(Options));
}

/// <summary>
/// The result of <c>EnsureBackup</c>, the one function behind the Backup button and the restore
/// safety copy (ARCHITECTURE 5.2): a closed union of six cases built only through the static
/// factories here.
/// </summary>
/// <remarks>
/// The case classes have internal constructors and this base a <c>private protected</c> one, so a
/// fake engine cannot fabricate an invalid case such as <c>Reused</c> without an archive
/// (T-02-32). Consumers read a result through <see cref="Match{T}"/>, which takes one function per
/// case, so adding a case breaks every caller at compile time. That replaces ARCHITECTURE 5.2's
/// "exhaustive switch": the compiler cannot prove a switch over a class hierarchy exhaustive, and a
/// switch without a discard arm would warn (CS8509) while one with a discard hides a new case.
/// Restore continuation is decided in one place, <see cref="RestoreGate"/>.
///
/// The cases that end well carry what a user may want to know without it being a failure: Created, Reused,
/// Partial and NothingToProtect expose <c>Notes</c> (BAK-05, a left-out <c>.savegamebunker</c> folder),
/// NothingToProtect names whether the save folder is missing or empty (C4), and Failed can carry the
/// unreadable paths of an all-unreadable save folder (BAK-08).
/// </remarks>
public abstract class EnsureBackupResult : GameOutcome
{
    private protected EnsureBackupResult()
    {
    }

    /// <summary>
    /// The limits of a restore when the archive of this result (written now, or reused) is over one of them, so the app cannot
    /// restore it; null for every other result. It is a warning, not a failure: the archive is verified and kept.
    /// </summary>
    public RestoreLimits? OverRestoreLimits { get; private protected init; }

    /// <summary>A new archive was written and verified, and nothing had to be skipped.</summary>
    public static EnsureBackupResult Created(BackupArchiveRef archive)
    {
        ArgumentNullException.ThrowIfNull(archive);
        return new EnsureBackupCreated(archive, [], null);
    }

    /// <summary>An existing complete archive still matches the save folder, so no new one was written.</summary>
    public static EnsureBackupResult Reused(BackupArchiveRef archive)
    {
        ArgumentNullException.ThrowIfNull(archive);
        return new EnsureBackupReused(archive, [], null);
    }

    /// <summary>
    /// An archive was written without the files that could not be read. At least one unreadable
    /// path is required: a partial archive that skipped nothing would be a complete one.
    /// </summary>
    public static EnsureBackupResult Partial(BackupArchiveRef archive, IReadOnlyList<UnreadablePath> unreadable)
    {
        ArgumentNullException.ThrowIfNull(archive);
        ArgumentNullException.ThrowIfNull(unreadable);
        if (unreadable.Count == 0)
        {
            throw new ArgumentException("A partial result names at least one unreadable path.", nameof(unreadable));
        }

        return new EnsureBackupPartial(archive, unreadable, [], null);
    }

    /// <summary>A new archive was written and verified, with informational notes (BAK-05).</summary>
    public static EnsureBackupResult Created(BackupArchiveRef archive, IReadOnlyList<BackupNote> notes, RestoreLimits? overRestoreLimits = null)
    {
        ArgumentNullException.ThrowIfNull(archive);
        ArgumentNullException.ThrowIfNull(notes);
        return new EnsureBackupCreated(archive, notes, overRestoreLimits);
    }

    /// <summary>An existing archive was reused, with informational notes (BAK-05).</summary>
    public static EnsureBackupResult Reused(BackupArchiveRef archive, IReadOnlyList<BackupNote> notes, RestoreLimits? overRestoreLimits = null)
    {
        ArgumentNullException.ThrowIfNull(archive);
        ArgumentNullException.ThrowIfNull(notes);
        return new EnsureBackupReused(archive, notes, overRestoreLimits);
    }

    /// <summary>A partial archive was written, with informational notes (BAK-05, BAK-08).</summary>
    public static EnsureBackupResult Partial(
        BackupArchiveRef archive,
        IReadOnlyList<UnreadablePath> unreadable,
        IReadOnlyList<BackupNote> notes,
        RestoreLimits? overRestoreLimits = null)
    {
        ArgumentNullException.ThrowIfNull(archive);
        ArgumentNullException.ThrowIfNull(unreadable);
        ArgumentNullException.ThrowIfNull(notes);
        if (unreadable.Count == 0)
        {
            throw new ArgumentException("A partial result names at least one unreadable path.", nameof(unreadable));
        }

        return new EnsureBackupPartial(archive, unreadable, notes, overRestoreLimits);
    }

    /// <summary>
    /// The save folder is missing or provably empty, so there was nothing to protect and nothing was
    /// written. <paramref name="reason"/> says which, because the two read differently to a user (C4).
    /// </summary>
    public static EnsureBackupResult NothingToProtect(NothingToProtectReason reason) =>
        new EnsureBackupNothingToProtect(reason, []);

    /// <summary>
    /// Nothing to protect, with notes: a save folder that holds only a hand-copied <c>.savegamebunker</c>
    /// folder is empty for backup purposes and still names the folder it left out (BAK-05).
    /// </summary>
    public static EnsureBackupResult NothingToProtect(NothingToProtectReason reason, IReadOnlyList<BackupNote> notes)
    {
        ArgumentNullException.ThrowIfNull(notes);
        return new EnsureBackupNothingToProtect(reason, notes);
    }

    /// <summary>
    /// The backup failed and the paths that could not be read are named: an <see cref="ErrorCode.AllUnreadable"/>
    /// failure carries the skipped paths so the message can list them (BAK-08).
    /// </summary>
    public static EnsureBackupResult Failed(OperationError error, IReadOnlyList<UnreadablePath> unreadable)
    {
        ArgumentNullException.ThrowIfNull(error);
        ArgumentNullException.ThrowIfNull(unreadable);
        return new EnsureBackupFailed(error, unreadable);
    }

    /// <summary>The backup failed for the reason <paramref name="error"/> names; nothing usable was written.</summary>
    public static EnsureBackupResult Failed(OperationError error)
    {
        ArgumentNullException.ThrowIfNull(error);
        return new EnsureBackupFailed(error, []);
    }

    /// <summary>The caller cancelled the operation; no archive was published.</summary>
    public static EnsureBackupResult Cancelled() => new EnsureBackupCancelled();

    /// <summary>
    /// Calls the function that belongs to this result's case and returns its value. Every case has
    /// its own function, so a consumer cannot forget one.
    /// </summary>
    public abstract T Match<T>(
        Func<EnsureBackupCreated, T> created,
        Func<EnsureBackupReused, T> reused,
        Func<EnsureBackupPartial, T> partialBackup,
        Func<EnsureBackupNothingToProtect, T> nothingToProtect,
        Func<EnsureBackupFailed, T> failed,
        Func<EnsureBackupCancelled, T> cancelled);
}

/// <summary>A new, verified, complete archive was written.</summary>
public sealed class EnsureBackupCreated : EnsureBackupResult
{
    internal EnsureBackupCreated(BackupArchiveRef archive, IReadOnlyList<BackupNote> notes, RestoreLimits? overRestoreLimits)
    {
        OverRestoreLimits = overRestoreLimits;
        Archive = archive;
        Notes = [.. notes];
    }

    /// <summary>What the backup noticed and left out on purpose; empty when there is nothing to say.</summary>
    public IReadOnlyList<BackupNote> Notes { get; }

    /// <summary>The archive that was written.</summary>
    public BackupArchiveRef Archive { get; }

    /// <inheritdoc />
    public override T Match<T>(
        Func<EnsureBackupCreated, T> created,
        Func<EnsureBackupReused, T> reused,
        Func<EnsureBackupPartial, T> partialBackup,
        Func<EnsureBackupNothingToProtect, T> nothingToProtect,
        Func<EnsureBackupFailed, T> failed,
        Func<EnsureBackupCancelled, T> cancelled)
    {
        ArgumentNullException.ThrowIfNull(created);
        return created(this);
    }
}

/// <summary>An existing complete archive already matched the save folder.</summary>
public sealed class EnsureBackupReused : EnsureBackupResult
{
    internal EnsureBackupReused(BackupArchiveRef archive, IReadOnlyList<BackupNote> notes, RestoreLimits? overRestoreLimits)
    {
        OverRestoreLimits = overRestoreLimits;
        Archive = archive;
        Notes = [.. notes];
    }

    /// <summary>The archive that was reused.</summary>
    public BackupArchiveRef Archive { get; }

    /// <summary>What the backup noticed and left out on purpose; empty when there is nothing to say.</summary>
    public IReadOnlyList<BackupNote> Notes { get; }

    /// <inheritdoc />
    public override T Match<T>(
        Func<EnsureBackupCreated, T> created,
        Func<EnsureBackupReused, T> reused,
        Func<EnsureBackupPartial, T> partialBackup,
        Func<EnsureBackupNothingToProtect, T> nothingToProtect,
        Func<EnsureBackupFailed, T> failed,
        Func<EnsureBackupCancelled, T> cancelled)
    {
        ArgumentNullException.ThrowIfNull(reused);
        return reused(this);
    }
}

/// <summary>An archive was written, but some files could not be read and are not in it.</summary>
public sealed class EnsureBackupPartial : EnsureBackupResult
{
    internal EnsureBackupPartial(BackupArchiveRef archive, IReadOnlyList<UnreadablePath> unreadable, IReadOnlyList<BackupNote> notes, RestoreLimits? overRestoreLimits)
    {
        OverRestoreLimits = overRestoreLimits;
        Archive = archive;
        Unreadable = [.. unreadable];
        Notes = [.. notes];
    }

    /// <summary>The partial archive that was written.</summary>
    public BackupArchiveRef Archive { get; }

    /// <summary>The paths that are missing from the archive, with the reason each could not be read; never empty.</summary>
    public IReadOnlyList<UnreadablePath> Unreadable { get; }

    /// <summary>What the backup noticed and left out on purpose; empty when there is nothing to say.</summary>
    public IReadOnlyList<BackupNote> Notes { get; }

    /// <inheritdoc />
    public override T Match<T>(
        Func<EnsureBackupCreated, T> created,
        Func<EnsureBackupReused, T> reused,
        Func<EnsureBackupPartial, T> partialBackup,
        Func<EnsureBackupNothingToProtect, T> nothingToProtect,
        Func<EnsureBackupFailed, T> failed,
        Func<EnsureBackupCancelled, T> cancelled)
    {
        ArgumentNullException.ThrowIfNull(partialBackup);
        return partialBackup(this);
    }
}

/// <summary>The save folder is missing or provably empty; nothing was written.</summary>
public sealed class EnsureBackupNothingToProtect : EnsureBackupResult
{
    internal EnsureBackupNothingToProtect(NothingToProtectReason reason, IReadOnlyList<BackupNote> notes)
    {
        Reason = reason;
        Notes = [.. notes];
    }

    /// <summary>Whether the save folder is missing or empty.</summary>
    public NothingToProtectReason Reason { get; }

    /// <summary>What the backup noticed and left out on purpose; empty when there is nothing to say.</summary>
    public IReadOnlyList<BackupNote> Notes { get; }

    /// <inheritdoc />
    public override T Match<T>(
        Func<EnsureBackupCreated, T> created,
        Func<EnsureBackupReused, T> reused,
        Func<EnsureBackupPartial, T> partialBackup,
        Func<EnsureBackupNothingToProtect, T> nothingToProtect,
        Func<EnsureBackupFailed, T> failed,
        Func<EnsureBackupCancelled, T> cancelled)
    {
        ArgumentNullException.ThrowIfNull(nothingToProtect);
        return nothingToProtect(this);
    }
}

/// <summary>The backup failed; nothing usable was written.</summary>
public sealed class EnsureBackupFailed : EnsureBackupResult
{
    internal EnsureBackupFailed(OperationError error, IReadOnlyList<UnreadablePath> unreadable)
    {
        Error = error;
        Unreadable = [.. unreadable];
    }

    /// <summary>Why it failed, including <see cref="ErrorCode.AllUnreadable"/> and <see cref="ErrorCode.SaveFilesUnreadable"/>.</summary>
    public OperationError Error { get; }

    /// <summary>The paths that could not be read when that is why it failed; empty unless the failure carries them (BAK-08).</summary>
    public IReadOnlyList<UnreadablePath> Unreadable { get; }

    /// <inheritdoc />
    public override T Match<T>(
        Func<EnsureBackupCreated, T> created,
        Func<EnsureBackupReused, T> reused,
        Func<EnsureBackupPartial, T> partialBackup,
        Func<EnsureBackupNothingToProtect, T> nothingToProtect,
        Func<EnsureBackupFailed, T> failed,
        Func<EnsureBackupCancelled, T> cancelled)
    {
        ArgumentNullException.ThrowIfNull(failed);
        return failed(this);
    }
}

/// <summary>The caller cancelled the operation.</summary>
public sealed class EnsureBackupCancelled : EnsureBackupResult
{
    internal EnsureBackupCancelled()
    {
    }

    /// <inheritdoc />
    public override T Match<T>(
        Func<EnsureBackupCreated, T> created,
        Func<EnsureBackupReused, T> reused,
        Func<EnsureBackupPartial, T> partialBackup,
        Func<EnsureBackupNothingToProtect, T> nothingToProtect,
        Func<EnsureBackupFailed, T> failed,
        Func<EnsureBackupCancelled, T> cancelled)
    {
        ArgumentNullException.ThrowIfNull(cancelled);
        return cancelled(this);
    }
}

/// <summary>
/// The one place that decides whether a restore may go on after its safety copy: it continues when
/// the current saves are protected or provably absent, and stops in every other case (OD13, OD20).
/// </summary>
/// <remarks>
/// Created and Reused mean the current saves are on the backup volume; NothingToProtect means there
/// is nothing to lose. Partial stops because the skipped files would be destroyed by the swap with
/// no copy anywhere; Failed and Cancelled stop because no copy exists. The rule goes through
/// <see cref="EnsureBackupResult.Match{T}"/>, so a new case cannot be added without choosing a side.
/// </remarks>
public static class RestoreGate
{
    /// <summary>True when the restore may extract and swap; false when it must stop before changing anything.</summary>
    public static bool MayContinue(EnsureBackupResult safetyCopy)
    {
        ArgumentNullException.ThrowIfNull(safetyCopy);
        return safetyCopy.Match(
            created: _ => true,
            reused: _ => true,
            partialBackup: _ => false,
            nothingToProtect: _ => true,
            failed: _ => false,
            cancelled: _ => false);
    }
}
