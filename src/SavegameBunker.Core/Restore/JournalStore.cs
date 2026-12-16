using SavegameBunker.Core.IO;
using SavegameBunker.Core.Paths;

namespace SavegameBunker.Core.Restore;

/// <summary>What a journal listing found.</summary>
/// <param name="Readable">
/// False when the journals folder exists but cannot be listed, so "no journals" is never claimed about a folder nobody
/// looked into (the same shape as <c>ArchiveListing</c>). A missing folder is readable and empty.
/// </param>
/// <param name="Entries">The journal files found, in path order.</param>
public sealed record JournalListing(bool Readable, IReadOnlyList<JournalEntry> Entries);

/// <summary>One journal file as the strict reader judged it (RST-07 input J).</summary>
/// <param name="Path">The file: <c>&lt;id&gt;.json</c>, or a lone <c>&lt;id&gt;.json.tmp</c>.</param>
/// <param name="Condition">What the reader made of it.</param>
/// <param name="Plan">The plan; set for <see cref="JournalCondition.Valid"/> and <see cref="JournalCondition.Conflicting"/>, null otherwise.</param>
/// <param name="Problem">Why the reader refused the file; set for <see cref="JournalCondition.Invalid"/> and <see cref="JournalCondition.StagingOnly"/>, null otherwise.</param>
/// <param name="Unreadable">
/// True when the bytes could not be read at all (a lock, access denied), which says nothing about what the file holds. Such
/// an entry is <see cref="JournalCondition.Invalid"/>, never <see cref="JournalCondition.StagingOnly"/>: only bytes that were
/// read and refused may be deleted without asking.
/// </param>
public sealed record JournalEntry(string Path, JournalCondition Condition, RestorePlan? Plan, string? Problem, bool Unreadable = false);

/// <summary>What <see cref="JournalStore.CheckTargetAsync"/> says a restore of one target may do.</summary>
internal enum JournalBlock
{
    /// <summary>No trusted journal names the target and every journal was read: the restore may start.</summary>
    None,

    /// <summary>A valid or conflicting journal names the target: an interrupted restore owns it.</summary>
    OpenJournal,

    /// <summary>The journals folder cannot be listed or a journal in it cannot be read, so nobody can say whether an interrupted restore owns the target.</summary>
    CannotList,
}

/// <summary>
/// Publishes, lists and deletes restore journals through <see cref="IFileOperations"/> (RST-06). Built once inside
/// <see cref="EngineServices.Create"/>; the folder is <c>&lt;LocalDataRoot&gt;/journals</c> (D-11).
/// </summary>
/// <remarks>
/// Listing reads and never deletes: a journal the reader refuses stays on disk until <see cref="DeleteAsync"/> is
/// called for it, which only the user's KeepFolders choice does (05-09).
/// </remarks>
internal sealed class JournalStore
{
    private const string JsonExtension = ".json";
    private const string TmpExtension = ".json.tmp";
    private const string TmpSuffix = ".tmp";

    private static readonly EnumerationOptions ListEverything = new()
    {
        AttributesToSkip = 0,
        IgnoreInaccessible = false,
        RecurseSubdirectories = false,
    };

    private readonly IFileOperations _files;

    internal JournalStore(IFileOperations files, string folder)
    {
        _files = files;
        Folder = folder;
    }

    /// <summary>The journals folder.</summary>
    internal string Folder { get; }

    /// <summary>
    /// Writes <paramref name="plan"/> once as <c>&lt;restoreId&gt;.json</c> and returns that path: create the folder, write
    /// <c>&lt;restoreId&gt;.json.tmp</c> flushed, then move it to the final name without overwriting. Three counted calls.
    /// </summary>
    /// <remarks>
    /// The content is flushed before the publish, but the publish rename is not: .NET has no portable way to flush a
    /// folder, so a power loss can leave a complete <c>.json.tmp</c> beside restore steps that did reach the disk. That
    /// is why <see cref="ListAsync"/> lists a lone tmp file the strict reader accepts as a valid journal (BHV-RESTORE-053).
    /// </remarks>
    internal async Task<string> PublishAsync(RestorePlan plan, CancellationToken ct)
    {
        byte[] bytes = RestorePlanJson.Serialize(plan);
        string published = Path.Combine(Folder, plan.RestoreId + JsonExtension);
        string staging = Path.Combine(Folder, plan.RestoreId + TmpExtension);

        await _files.CreateDirectoryAsync(Folder, ct).ConfigureAwait(false);
        await _files.WriteDurableAsync(staging, bytes, ct).ConfigureAwait(false);
        await _files.PublishNewAsync(staging, published, ct).ConfigureAwait(false);
        return published;
    }

    /// <summary>Deletes one journal file (one counted call); a file that is already gone is success.</summary>
    internal Task DeleteAsync(string path, CancellationToken ct) => _files.DeleteFileAsync(path, ct);

    /// <summary>
    /// Lists the journals. Never throws for a file problem; a cancel propagates. A missing folder is readable and empty,
    /// a folder that cannot be listed is not readable.
    /// </summary>
    /// <remarks>
    /// A <c>&lt;id&gt;.json.tmp</c> beside its <c>.json</c> is ignored (the publish finished). A lone tmp is read by the
    /// same strict reader: if it parses it is <see cref="JournalCondition.Valid"/> and its path is the tmp file (a power
    /// loss may have lost only the rename), otherwise <see cref="JournalCondition.StagingOnly"/> (the process stopped
    /// before the publish). A file that cannot be read, tmp or not, is <see cref="JournalCondition.Invalid"/> with
    /// <see cref="JournalEntry.Unreadable"/> set. Two valid plans with the same target under <see cref="WindowsPathComparer"/> are both
    /// <see cref="JournalCondition.Conflicting"/>.
    /// </remarks>
    internal async Task<JournalListing> ListAsync(CancellationToken ct)
    {
        List<string> files;
        try
        {
            // GetAttributes, never Directory.Exists, which answers false for a folder that cannot be looked at (see
            // FolderObserver). Only not-found is empty; on the first run the parent is missing too.
            FileAttributes attributes;
            try
            {
                attributes = File.GetAttributes(Folder);
            }
            catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
            {
                return new JournalListing(true, []);
            }

            if ((attributes & FileAttributes.Directory) == 0)
            {
                return new JournalListing(false, []);
            }

            files = [.. Directory.EnumerateFiles(Folder, "*", ListEverything)];
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return new JournalListing(false, []);
        }

        HashSet<string> published = new(
            files.Where(path => path.EndsWith(JsonExtension, StringComparison.OrdinalIgnoreCase)),
            WindowsPathComparer.Instance);
        List<string> candidates =
        [
            .. files
                .Where(path => published.Contains(path)
                    || (path.EndsWith(TmpExtension, StringComparison.OrdinalIgnoreCase)
                        && !published.Contains(path[..^TmpSuffix.Length])))
                .Order(StringComparer.Ordinal),
        ];

        List<JournalEntry> entries = new(candidates.Count);
        foreach (string path in candidates)
        {
            entries.Add(await ReadAsync(path, lone: !published.Contains(path), ct).ConfigureAwait(false));
        }

        return new JournalListing(true, MarkConflicts(entries));
    }

    /// <summary>
    /// The one question a restore asks before it starts (RST-06): does an interrupted restore own
    /// <paramref name="target"/>, a folder that contains it or a folder inside it? Only a valid or conflicting journal names a trusted target, so a file the reader refuses
    /// never blocks; a folder that cannot be listed and a journal that cannot be read block, because the answer is unknown.
    /// </summary>
    internal async Task<JournalBlock> CheckTargetAsync(string target, CancellationToken ct)
    {
        JournalListing listing = await ListAsync(ct).ConfigureAwait(false);
        if (!listing.Readable)
        {
            return JournalBlock.CannotList;
        }

        if (listing.Entries.Any(entry =>
            entry.Condition is JournalCondition.Valid or JournalCondition.Conflicting
            && (WindowsPathComparer.IsSameOrInside(entry.Plan!.Target, target)
                || WindowsPathComparer.IsSameOrInside(target, entry.Plan.Target))))
        {
            return JournalBlock.OpenJournal;
        }

        return listing.Entries.Any(entry => entry.Unreadable) ? JournalBlock.CannotList : JournalBlock.None;
    }

    private async Task<JournalEntry> ReadAsync(string path, bool lone, CancellationToken ct)
    {
        byte[] buffer = new byte[RestorePlanJson.MaxBytes + 1];
        int length = 0;
        try
        {
            Stream stream = await _files.OpenSharedReadAsync(path, ct).ConfigureAwait(false);
            await using (stream.ConfigureAwait(false))
            {
                // One byte more than the cap is read, so an oversized file is refused by the reader without being buffered whole.
                while (length < buffer.Length)
                {
                    int read = await stream.ReadAsync(buffer.AsMemory(length), ct).ConfigureAwait(false);
                    if (read == 0)
                    {
                        break;
                    }

                    length += read;
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Not read is not refused: a lone tmp held by a scanner may be the only record of a half-done swap.
            return new JournalEntry(path, JournalCondition.Invalid, null, $"{path}: The journal could not be read.", Unreadable: true);
        }

        JournalRead parsed = RestorePlanJson.Parse(buffer.AsSpan(0, length), path);
        return parsed.Plan is null
            ? Refused(path, lone, parsed.Problem)
            : new JournalEntry(path, JournalCondition.Valid, parsed.Plan, null);
    }

    // A tmp file the reader refuses is a publish that never finished; a .json the reader refuses is a journal nobody can trust.
    private static JournalEntry Refused(string path, bool lone, string? problem) =>
        new(path, lone ? JournalCondition.StagingOnly : JournalCondition.Invalid, null, problem);

    private static List<JournalEntry> MarkConflicts(List<JournalEntry> entries)
    {
        HashSet<string> conflicting = new(WindowsPathComparer.Instance);
        HashSet<string> seen = new(WindowsPathComparer.Instance);
        foreach (JournalEntry entry in entries.Where(entry => entry.Condition == JournalCondition.Valid))
        {
            if (!seen.Add(entry.Plan!.Target))
            {
                conflicting.Add(entry.Plan.Target);
            }
        }

        return
        [
            .. entries.Select(entry => entry.Condition == JournalCondition.Valid && conflicting.Contains(entry.Plan!.Target)
                ? entry with { Condition = JournalCondition.Conflicting }
                : entry),
        ];
    }
}
