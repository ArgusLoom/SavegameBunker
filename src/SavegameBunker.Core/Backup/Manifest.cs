namespace SavegameBunker.Core.Backup;

/// <summary>One file the archive holds, as the manifest records it.</summary>
/// <param name="Path">The archive spelling of the path: segments joined with <c>/</c>, no leading or trailing separator.</param>
/// <param name="Length">The byte count of what was packed, not a size taken before packing (BAK-02).</param>
/// <param name="LastWriteUtc">The last write time of the source file, UTC; the ZIP entry time is never trusted (DOS time).</param>
/// <param name="Sha256">The SHA-256 of the packed bytes, 64 lowercase hexadecimal characters.</param>
public sealed record ManifestFile(string Path, long Length, DateTime LastWriteUtc, string Sha256);

/// <summary>
/// The v2 archive manifest (BAK-01, OD12, C1): what an archive holds, written into the reserved entry
/// <c>.savegamebunker/manifest.json</c> and read back by reuse, verification, status and restore.
/// An immutable value built inside one backup call from what that call packed, so no state is shared
/// between operations (OperationQueue and the single-instance guard serialise them, OD14).
/// </summary>
/// <remarks>
/// Every field earns its place. <see cref="Files"/> carry length, time and hash so reuse can compare at
/// content level and status at metadata level without opening the ZIP. <see cref="EmptyDirectories"/>
/// keep folders a game expects to exist. <see cref="IsComplete"/> and <see cref="Skipped"/> say what
/// could not be read, so a partial archive is never mistaken for a complete one (BAK-01, C2).
/// <see cref="ChangedWhileRead"/> lists files whose content changed under the reader, which makes the
/// archive a valid but possibly inconsistent copy. <see cref="SaveDirTemplate"/> and
/// <see cref="GameId"/> let a copied archive say where it came from. There is deliberately no archive
/// kind and no pre-restore marker (OD15): the file name carries the kind and the manifest never
/// contradicts it. A version bump, not a new optional field, is the only way to change the shape (C1).
///
/// All lists are ordered by path with an ordinal comparison, so the serialized bytes do not depend on
/// the order the folder was walked in (BAK-01). Build one with <see cref="Create"/>.
/// </remarks>
public sealed class Manifest
{
    /// <summary>The value of the <c>format</c> member; anything else is not a manifest.</summary>
    public const string FormatName = "savegamebunker-manifest";

    /// <summary>The only version this build reads and writes.</summary>
    public const int CurrentVersion = 1;

    /// <summary>
    /// The largest manifest any reader parses. A manifest of a save folder is some kilobytes; a reader
    /// that reads the entry checks this before parsing so an archive cannot stall it (T-04-04).
    /// </summary>
    public const int MaxBytes = 64 * 1024 * 1024;

    private Manifest(
        string gameId,
        string saveDirTemplate,
        DateTime createdUtc,
        IReadOnlyList<ManifestFile> files,
        IReadOnlyList<string> emptyDirectories,
        IReadOnlyList<UnreadablePath> skipped,
        IReadOnlyList<string> changedWhileRead)
    {
        GameId = gameId;
        SaveDirTemplate = saveDirTemplate;
        CreatedUtc = createdUtc;
        Files = files;
        EmptyDirectories = emptyDirectories;
        Skipped = skipped;
        ChangedWhileRead = changedWhileRead;
    }

    /// <summary>The format discriminator.</summary>
    public string Format { get; } = FormatName;

    /// <summary>The format version.</summary>
    public int Version { get; } = CurrentVersion;

    /// <summary>The id of the game the archive belongs to.</summary>
    public string GameId { get; }

    /// <summary>The save-folder template as the catalog spelled it when the archive was written.</summary>
    public string SaveDirTemplate { get; }

    /// <summary>When the archive was created, UTC.</summary>
    public DateTime CreatedUtc { get; }

    /// <summary>The files in the archive, ordered by path (ordinal).</summary>
    public IReadOnlyList<ManifestFile> Files { get; }

    /// <summary>The folders in the archive that hold nothing, ordered by path (ordinal).</summary>
    public IReadOnlyList<string> EmptyDirectories { get; }

    /// <summary>The paths that could not be read and are not in the archive, ordered by path (ordinal).</summary>
    public IReadOnlyList<UnreadablePath> Skipped { get; }

    /// <summary>The files whose content changed while they were read, ordered by path (ordinal).</summary>
    public IReadOnlyList<string> ChangedWhileRead { get; }

    /// <summary>True exactly when nothing was skipped.</summary>
    public bool IsComplete => Skipped.Count == 0;

    /// <summary>Builds a manifest, copying the lists and ordering each by path with an ordinal comparison.</summary>
    /// <exception cref="ArgumentException">A time is not <see cref="DateTimeKind.Utc"/>.</exception>
    public static Manifest Create(
        string gameId,
        string saveDirTemplate,
        DateTime createdUtc,
        IReadOnlyList<ManifestFile> files,
        IReadOnlyList<string> emptyDirectories,
        IReadOnlyList<UnreadablePath> skipped,
        IReadOnlyList<string> changedWhileRead)
    {
        ArgumentNullException.ThrowIfNull(gameId);
        ArgumentNullException.ThrowIfNull(saveDirTemplate);
        ArgumentNullException.ThrowIfNull(files);
        ArgumentNullException.ThrowIfNull(emptyDirectories);
        ArgumentNullException.ThrowIfNull(skipped);
        ArgumentNullException.ThrowIfNull(changedWhileRead);
        RequireUtc(createdUtc, nameof(createdUtc));
        foreach (ManifestFile file in files)
        {
            RequireUtc(file.LastWriteUtc, nameof(files));
        }

        return new Manifest(
            gameId,
            saveDirTemplate,
            createdUtc,
            [.. files.OrderBy(f => f.Path, StringComparer.Ordinal)],
            [.. emptyDirectories.OrderBy(d => d, StringComparer.Ordinal)],
            [.. skipped.OrderBy(s => s.RelativePath, StringComparer.Ordinal)],
            [.. changedWhileRead.OrderBy(c => c, StringComparer.Ordinal)]);
    }

    /// <summary>
    /// The manifest as a <see cref="Snapshot"/> of <paramref name="root"/>, with every hash filled in, so
    /// <see cref="Diff.Compare"/> can compare an archive with the live folder. Built through
    /// <see cref="Snapshot.Create"/>, so the duplicate-path rule is the same one.
    /// </summary>
    /// <param name="root">The location the snapshot stands for; the archive's own location is meaningless to Diff.</param>
    public Snapshot ToSnapshot(string root)
    {
        ArgumentNullException.ThrowIfNull(root);
        return Snapshot.Create(
            root,
            Presence.Present,
            [.. Files.Select(f => new FileEntry(f.Path, f.Length, f.LastWriteUtc, f.Sha256))],
            EmptyDirectories,
            Skipped);
    }

    private static void RequireUtc(DateTime value, string parameter)
    {
        if (value.Kind != DateTimeKind.Utc)
        {
            throw new ArgumentException("Manifest times are UTC.", parameter);
        }
    }
}
