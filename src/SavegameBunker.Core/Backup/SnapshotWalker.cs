using System.IO.Enumeration;
using SavegameBunker.Core.IO;
using SavegameBunker.Core.Outcomes;
using SavegameBunker.Core.Paths;

namespace SavegameBunker.Core.Backup;

/// <summary>What a walk produced: the snapshot, and what was left out on purpose (OD12).</summary>
/// <param name="Snapshot">The files, empty directories and unreadable paths the walk saw.</param>
/// <param name="Notes">Informational notes, such as the left-out <c>.savegamebunker</c> folder.</param>
public sealed record WalkResult(Snapshot Snapshot, IReadOnlyList<BackupNote> Notes)
{
    /// <summary>
    /// True when the walk stepped over a link. A link is in no snapshot and no archive, so a folder that holds one has
    /// content no safety copy holds.
    /// </summary>
    public bool SkippedLinks { get; init; }
}

/// <summary>
/// Reads a save folder's metadata and nothing else (ARCHITECTURE 5.1): path, length and last write
/// time per file, taken from the directory listing. No file is ever opened, so a file another process
/// holds without sharing is still listed with its true length, and a OneDrive placeholder is not
/// downloaded by a status sweep (BAK-09).
/// </summary>
/// <remarks>
/// The tree is walked one directory at a time with an enumeration that skips no attribute and does
/// not ignore inaccessible entries, as <c>PhysicalFileOperations</c> deletes a tree: a directory that
/// cannot be listed must surface as an exception to record, never as an empty listing (BAK-08). Links
/// are never followed (<see cref="ReparseRules"/>), so a junction cannot pull another folder, or the
/// backup root, into an archive.
///
/// The listing is a <see cref="FileSystemEnumerable{TResult}"/> because it hands over attributes,
/// length and last write time straight from the directory read, in one pass and without an extra call
/// per file; <c>FileSystemInfo.Attributes</c> and <c>LastWriteTimeUtc</c> are on the ban list.
/// </remarks>
internal static class SnapshotWalker
{
    private static readonly EnumerationOptions ListEverything = new()
    {
        AttributesToSkip = 0,
        IgnoreInaccessible = false,
        RecurseSubdirectories = false,
    };

    // The archive's own folder (OD12); it is left out of a walk and named in a note.
    private const string ReservedName = ".savegamebunker";

    private readonly record struct Listed(string Name, string FullPath, FileAttributes Attributes, long Length, DateTime LastWriteUtc);

    /// <summary>
    /// Walks <paramref name="root"/>. A missing folder is <see cref="Presence.Missing"/>. A folder that
    /// cannot be listed is recorded as unreadable under its relative path (the root as <c>.</c>) and the
    /// walk goes on with the rest, so one denied subfolder never hides its siblings and never reads as empty.
    /// </summary>
    /// <exception cref="OperationCanceledException">The token was cancelled; checked once per directory.</exception>
    public static WalkResult Walk(string root, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(root);
        ct.ThrowIfCancellationRequested();

        List<FileEntry> files = [];
        List<string> emptyDirectories = [];
        List<UnreadablePath> unreadable = [];
        List<BackupNote> notes = [];
        bool skippedLinks = false;

        // One set for files and folders: a second name equal to an earlier one under the comparer Windows
        // restore uses cannot be extracted next to it, so it is reported, never listed (BAK-01).
        HashSet<string> seen = new(WindowsPathComparer.Instance);
        Stack<(string Full, string Relative)> pending = new();
        pending.Push((root, string.Empty));

        while (pending.Count > 0)
        {
            ct.ThrowIfCancellationRequested();
            (string full, string relative) = pending.Pop();
            bool isRoot = relative.Length == 0;
            List<Listed> entries;
            try
            {
                entries = List(full);
            }
            catch (Exception ex) when (isRoot && ex is DirectoryNotFoundException or FileNotFoundException)
            {
                return new WalkResult(Snapshot.Create(root, Presence.Missing, [], [], []), []);
            }
            catch (Exception ex) when (IsFileSystemFault(ex))
            {
                unreadable.Add(new UnreadablePath(isRoot ? "." : relative, UnreadableClassifier.Classify(ex)));
                continue;
            }

            int recorded = 0;
            foreach (Listed entry in entries)
            {
                // Only the top-level entry is the archive's own bookkeeping (OD12); sub/.savegamebunker and
                // .savegamebunkerx are save data like any other (BAK-01 adjacency).
                if (isRoot && WindowsPathComparer.Instance.Equals(entry.Name, ReservedName))
                {
                    if (notes.Count == 0)
                    {
                        notes.Add(new BackupNote(BackupNoteKind.LeftOutFolder, ReservedName));
                    }

                    continue;
                }

                string entryRelative = isRoot ? entry.Name : relative + "/" + entry.Name;
                bool isDirectory = entry.Attributes.HasFlag(FileAttributes.Directory);
                try
                {
                    bool isLink = isDirectory
                        ? ReparseRules.IsDirectoryLink(entry.FullPath, entry.Attributes)
                        : ReparseRules.IsFileLink(entry.FullPath, entry.Attributes);
                    if (isLink)
                    {
                        skippedLinks = true;
                        continue;
                    }
                }
                catch (Exception ex) when (IsFileSystemFault(ex))
                {
                    unreadable.Add(new UnreadablePath(entryRelative, UnreadableClassifier.Classify(ex)));
                    recorded++;
                    continue;
                }

                // The raw name is kept in the unreadable list: the user needs to see which file it is. Turning
                // it into something a manifest accepts is the writer's job (04-05).
                if (!IsArchivable(entryRelative) || !seen.Add(entryRelative))
                {
                    unreadable.Add(new UnreadablePath(entryRelative, UnreadableReason.Other));
                    recorded++;
                    continue;
                }

                recorded++;
                if (isDirectory)
                {
                    pending.Push((entry.FullPath, entryRelative));
                }
                else
                {
                    files.Add(new FileEntry(entryRelative, entry.Length, entry.LastWriteUtc, null));
                }
            }

            if (recorded == 0 && !isRoot)
            {
                emptyDirectories.Add(relative);
            }
        }

        files.Sort(static (a, b) => string.CompareOrdinal(a.RelativePath, b.RelativePath));
        emptyDirectories.Sort(StringComparer.Ordinal);
        unreadable.Sort(static (a, b) => string.CompareOrdinal(a.RelativePath, b.RelativePath));
        return new WalkResult(Snapshot.Create(root, Presence.Present, files, emptyDirectories, unreadable), notes)
        {
            SkippedLinks = skippedLinks,
        };
    }

    // The same rule a written entry must meet: valid, and already in the one spelling a ZIP and the
    // manifest use, so a name with a backslash in it is refused rather than silently rewritten.
    private static bool IsArchivable(string relativePath)
    {
        Result<ArchiveEntryPath> checkedPath = ArchiveEntryPath.Validate(relativePath);
        return checkedPath.IsSuccess && checkedPath.Value!.ZipName == relativePath;
    }

    private static bool IsFileSystemFault(Exception exception) => exception is IOException or UnauthorizedAccessException;

    private static List<Listed> List(string directory)
    {
        FileSystemEnumerable<Listed> listing = new(
            directory,
            static (ref FileSystemEntry entry) => new Listed(
                entry.FileName.ToString(),
                entry.ToFullPath(),
                entry.Attributes,
                entry.IsDirectory ? 0 : entry.Length,
                entry.LastWriteTimeUtc.UtcDateTime),
            ListEverything);
        return [.. listing];
    }
}
