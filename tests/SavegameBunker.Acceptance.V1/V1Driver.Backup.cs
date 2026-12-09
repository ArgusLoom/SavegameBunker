using System.Text.RegularExpressions;
using SavegameBunker.Acceptance.Driver;
using SavegameBunker.Models;
using SavegameBunker.Services;

namespace SavegameBunker.Acceptance.V1;

// Backup slice: write, verify and list archives over v1's BackupService.
public sealed partial class V1Driver
{
    private const string BackupServiceSource = "src/SavegameBunker/Services/BackupService.cs";
    private const string StringsSource = "src/SavegameBunker/Themes/Strings.en.xaml";

    /// <summary>
    /// Every failure text <c>BackupService.Backup</c> produces at v1.0.2 that this slice maps. v1 reports
    /// why a backup failed as prose only, so this table is how the driver learns the code; unfamiliar
    /// text throws <see cref="UnmappedV1MessageException"/> instead of being guessed at. The patterns are
    /// disjoint: the general <see cref="BackupFailureCode.WriteFailed"/> rule excludes the texts that have
    /// their own rule, and the two "save folder is also the backup folder" texts (OD1 layouts) have no rule
    /// here, so they fail closed until the layout contract maps them. A <c>subject</c> group is what the message
    /// names (a folder, or the game for an unresolvable template; for an unavailable backup folder it ends at the
    /// last " (" before the closing detail); a <c>skipped</c> group is the list of paths v1 names.
    /// </summary>
    private static readonly MessageRule<BackupFailureCode>[] BackupRules =
    [
        new(BackupFailureCode.PathUnresolvable, Exact: null,
            Pattern: "Save folder for (?<subject>.*?): .*",
            Source: BackupServiceSource + "#L87@v1.0.2"),
        new(BackupFailureCode.SaveFolderMissing, Exact: null,
            Pattern: "Save folder not found: (?<subject>.*)",
            Source: BackupServiceSource + "#L90@v1.0.2"),
        new(BackupFailureCode.SaveFolderEmpty, Exact: null,
            Pattern: "Save folder is empty: (?<subject>.*)",
            Source: BackupServiceSource + "#L95@v1.0.2 and #L175@v1.0.2"),
        new(BackupFailureCode.SaveFolderUnreadable, Exact: null,
            Pattern: "Save folder could not be read: (?<subject>.*)",
            Source: BackupServiceSource + "#L97@v1.0.2"),
        new(BackupFailureCode.BackupRootUnavailable, Exact: null,
            Pattern: "Backup folder not available: (?<subject>.*) \\(.*\\)",
            Source: BackupServiceSource + "#L574@v1.0.2"),
        new(BackupFailureCode.AllFilesUnreadable, Exact: null,
            Pattern: "Backup failed for .*: no file in the save folder could be read, so nothing was backed up\\. "
                     + "Close the game or anything else using these and try again: (?<skipped>.*)",
            Source: StringsSource + " str_backup_nothingReadable, used at " + BackupServiceSource + "#L184@v1.0.2"),
        new(BackupFailureCode.VerificationFailed, Exact: null,
            Pattern: "Backup verification failed for .*",
            Source: BackupServiceSource + "#L195@v1.0.2"),
        new(BackupFailureCode.RenameLimitReached, Exact: null,
            Pattern: "Backup failed for .*: rename retry limit reached — .*",
            Source: BackupServiceSource + "#L297@v1.0.2"),
        new(BackupFailureCode.WriteFailed, Exact: null,
            Pattern: "Backup failed for (?!.*(?:rename retry limit reached"
                     + "|no file in the save folder could be read"
                     + "| holds nothing but "
                     + "| is also the backup folder, so )).*",
            Source: BackupServiceSource + "#L154@v1.0.2, #L219@v1.0.2 and #L243@v1.0.2"),
    ];

    /// <summary>
    /// The note v1 appends when it left backup folders out of an archive on purpose
    /// (<c>DescribeLeftOutNote</c>, <c>BackupService.cs#L350-L351@v1.0.2</c>). The paths exist only in the message.
    /// </summary>
    private static readonly Regex LeftOutNote = new(
        @"\sLeft out: (?<list>.+?) \((?:backup folder|backup folders)\)\.",
        RegexOptions.CultureInvariant | RegexOptions.Singleline);

    /// <summary>
    /// Backs up one game with v1's <see cref="BackupService"/>. <see cref="BackupRequest.AllowReuse"/>
    /// has no v1 equivalent: v1 always writes a new archive, so the flag is ignored and the outcome is
    /// never <see cref="OutcomeKind.Reused"/>. v1's backup cannot be cancelled while it runs, so
    /// <paramref name="ct"/> is not observed either. Derivation order: the result's own flags, the archive
    /// name, the skipped paths v1 reports as data, then the message only for the failure code and the
    /// left-out folders.
    /// </summary>
    public async Task<BackupOutcome> BackupAsync(
        string catalogPath,
        string gameId,
        BackupRequest request,
        IProgress<long>? progress = null,
        CancellationToken ct = default)
    {
        var context = await LoadGameAsync(catalogPath, gameId);
        if (context.BackupRoot is null)
        {
            return Failed(BackupFailureCode.BackupRootUnavailable, []);
        }

        // v1 is synchronous; Task.Run keeps the caller's thread free, as the app does.
        var (result, archivePath, skipped) = await Task.Run(() =>
        {
            var outcome = _backup.Backup(context.Game, context.BackupRoot, "", out var path, out var skippedPaths, progress);
            return (outcome, path, skippedPaths);
        });

        if (result.Cancelled)
        {
            return new BackupOutcome(OutcomeKind.Cancelled, null, null, [], [], null);
        }

        if (!result.Success)
        {
            var code = V1MessageMap.Map(BackupRules, result.Message);
            var named = code == BackupFailureCode.AllFilesUnreadable
                ? SplitNamedList(NamedGroup(result.Message, "skipped"))
                : [];
            var subject = NamedGroup(result.Message, "subject");
            return Failed(code, named, subject.Length > 0 ? subject : null);
        }

        var nameKind = NameKindOf(archivePath!);
        var warnings = skipped
            .Select(path => new BackupWarning(BackupWarningKind.SkippedPath, path))
            .Concat(SplitNamedList(LeftOutList(result.Message))
                .Select(path => new BackupWarning(BackupWarningKind.LeftOutFolder, path)))
            .ToList();

        return new BackupOutcome(
            nameKind == ArchiveNameKind.Partial ? OutcomeKind.Partial : OutcomeKind.Created,
            archivePath,
            nameKind,
            [.. skipped],
            warnings,
            null);
    }

    /// <summary>
    /// Lists with the game overload of <c>TryListBackups</c>, the one the app uses, so a save folder that
    /// is also its archive folder never offers the game's own zip files. An unresolvable backup folder
    /// is reported as not readable: nothing was looked at.
    /// </summary>
    public async Task<ArchiveListing> ListArchivesAsync(string catalogPath, string gameId)
    {
        var context = await LoadGameAsync(catalogPath, gameId);
        if (context.BackupRoot is null)
        {
            return new ArchiveListing(false, []);
        }

        var readable = _backup.TryListBackups(context.BackupRoot, context.Game, out var archives);
        return new ArchiveListing(
            readable,
            archives.Select(a => new ArchiveInfo(a.FilePath, a.TakenAt, a.SizeBytes, NameKindOf(a))).ToList());
    }

    public Task<DeleteOutcome> DeleteArchiveAsync(string archivePath) =>
        Task.Run(() => new DeleteOutcome(
            _backup.DeleteArchive(archivePath).Success ? OutcomeKind.Deleted : OutcomeKind.Failed));

    /// <summary>The catalog is read synchronously because the interface member is; the test host has no synchronization context to deadlock on.</summary>
    public bool IsBackupRootReachable(string catalogPath)
    {
        var load = GameCatalog.LoadAsync(catalogPath).GetAwaiter().GetResult();
        return GameCatalog.TryResolveBackupRoot(load, out var root, out _) && _backup.IsBackupRootReachable(root);
    }

    /// <summary>
    /// v1's <c>ComputeSaveDataSize</c> with the catalog's backup folder, the way the app calls it, so the
    /// figure follows the archive walk's own exclusions. It never throws and returns zero for a save
    /// folder it cannot resolve.
    /// </summary>
    public async Task<long> ComputeSaveDataSizeAsync(string catalogPath, string gameId)
    {
        var context = await LoadGameAsync(catalogPath, gameId);
        return await Task.Run(() => _backup.ComputeSaveDataSize(context.Game, context.BackupRoot));
    }

    /// <summary>v1's <c>TryGetAvailableFreeSpace</c>: false with zero bytes becomes null.</summary>
    public long? TryGetAvailableFreeSpace(string path) =>
        _backup.TryGetAvailableFreeSpace(path, out var freeBytes) ? freeBytes : null;

    private static BackupOutcome Failed(BackupFailureCode code, IReadOnlyList<string> skippedPaths, string? subject = null) =>
        new(OutcomeKind.Failed, null, null, skippedPaths, [], code, subject);

    /// <summary>
    /// What the file name says, through v1's own <see cref="BackupArchive"/> rules so the collision suffix
    /// (<c>-partial-1</c>) is read the way the app reads it. A safety archive wins over partial because
    /// restore treats it as the safety copy first.
    /// </summary>
    private static ArchiveNameKind NameKindOf(string archivePath) => NameKindOf(new BackupArchive(archivePath, default, 0));

    private static ArchiveNameKind NameKindOf(BackupArchive archive) =>
        archive.IsSafetyBackup ? ArchiveNameKind.PreRestore
        : archive.IsPartial ? ArchiveNameKind.Partial
        : ArchiveNameKind.Plain;

    /// <summary>The named group of the first <see cref="BackupRules"/> pattern that matches <paramref name="message"/>, or empty.</summary>
    private static string NamedGroup(string message, string group)
    {
        foreach (var rule in BackupRules)
        {
            if (rule.Pattern is null)
            {
                continue;
            }

            var match = Regex.Match(
                message,
                @"\A(?:" + rule.Pattern + @")\z",
                RegexOptions.CultureInvariant | RegexOptions.Singleline);
            if (match.Success && match.Groups[group].Success)
            {
                return match.Groups[group].Value;
            }
        }

        return "";
    }

    /// <summary>
    /// The folders v1 named in its left-out note, or empty when the message has none. A message that
    /// announces a note this pattern cannot read throws, because the note is the only place the paths exist.
    /// </summary>
    private static string LeftOutList(string message)
    {
        var match = LeftOutNote.Match(message);
        if (match.Success)
        {
            return match.Groups["list"].Value;
        }

        return message.Contains(" Left out: ", StringComparison.Ordinal)
            ? throw new UnmappedV1MessageException(message, 0)
            : "";
    }

    /// <summary>
    /// Splits the list v1 writes with <c>FormatSkippedList</c> (up to five items joined by <c>", "</c>,
    /// then <c>", and N more"</c>). v1 does not quote items, so a path that itself holds <c>", "</c> is
    /// split in two; the trailing "and N more" is not a path and is dropped.
    /// </summary>
    private static List<string> SplitNamedList(string list) =>
        list.Length == 0
            ? []
            : list.Split(", ", StringSplitOptions.None)
                .Where(item => !Regex.IsMatch(item, @"\Aand \d+ more\z"))
                .ToList();
}
