using System.IO.Enumeration;
using SavegameBunker.Core.IO;

namespace SavegameBunker.Core.Backup;

/// <summary>What a walk produced: the snapshot, and what was left out on purpose (OD12).</summary>
/// <param name="Snapshot">The files, empty directories and unreadable paths the walk saw.</param>
/// <param name="Notes">Informational notes, such as the left-out <c>.savegamebunker</c> folder.</param>
public sealed record WalkResult(Snapshot Snapshot, IReadOnlyList<BackupNote> Notes);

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

    private readonly record struct Listed(string Name, string FullPath, FileAttributes Attributes, long Length, DateTime LastWriteUtc);

    /// <summary>Walks <paramref name="root"/>; a missing folder is <see cref="Presence.Missing"/>.</summary>
    /// <exception cref="OperationCanceledException">The token was cancelled; checked once per directory.</exception>
    public static WalkResult Walk(string root, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(root);
        ct.ThrowIfCancellationRequested();

        List<FileEntry> files = [];
        List<string> emptyDirectories = [];
        Stack<(string Full, string Relative)> pending = new();
        pending.Push((root, string.Empty));

        while (pending.Count > 0)
        {
            ct.ThrowIfCancellationRequested();
            (string full, string relative) = pending.Pop();
            List<Listed> entries;
            try
            {
                entries = List(full);
            }
            catch (DirectoryNotFoundException) when (relative.Length == 0)
            {
                return new WalkResult(Snapshot.Create(root, Presence.Missing, [], [], []), []);
            }

            int recorded = 0;
            foreach (Listed entry in entries)
            {
                string entryRelative = relative.Length == 0 ? entry.Name : relative + "/" + entry.Name;
                FileAttributes attributes = entry.Attributes;
                if (attributes.HasFlag(FileAttributes.Directory))
                {
                    if (ReparseRules.IsDirectoryLink(entry.FullPath, attributes))
                    {
                        continue;
                    }

                    pending.Push((entry.FullPath, entryRelative));
                    recorded++;
                }
                else if (!ReparseRules.IsFileLink(entry.FullPath, attributes))
                {
                    files.Add(new FileEntry(entryRelative, entry.Length, entry.LastWriteUtc, null));
                    recorded++;
                }
            }

            if (recorded == 0 && relative.Length > 0)
            {
                emptyDirectories.Add(relative);
            }
        }

        return new WalkResult(Snapshot.Create(root, Presence.Present, files, emptyDirectories, []), []);
    }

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
