using System.IO.Compression;

namespace SavegameBunker.Acceptance.World;

/// <summary>
/// Read-only look into a backup folder and into the entries of a ZIP archive. A contract uses it to
/// check what an archive holds without extracting anything to disk: names come from the central
/// directory and content is read into memory one entry at a time. Nothing here writes, so a test
/// that inspects an archive can never leave a half-extracted tree behind.
/// </summary>
public static class ArchiveInspector
{
    /// <summary>The folder a manifest-writing engine (OD12) keeps its own files in; never save data.</summary>
    private const string ManifestFolder = ".savegamebunker/";

    /// <summary>
    /// The names of the archive's file entries, with forward slashes, as a set. Folder placeholder
    /// entries are not names of files and anything under <c>.savegamebunker/</c> is the engine's own
    /// bookkeeping, so a contract that compares this set against the game's files holds for an archive
    /// with or without a manifest (OD12). Order is never part of the answer.
    /// </summary>
    public static IReadOnlySet<string> EntryNames(string zipPath)
    {
        using var zip = ZipFile.OpenRead(zipPath);
        return zip.Entries
            .Select(entry => entry.FullName.Replace('\\', '/'))
            .Where(name => !name.EndsWith('/'))
            .Where(name => !name.StartsWith(ManifestFolder, StringComparison.OrdinalIgnoreCase))
            .ToHashSet(StringComparer.Ordinal);
    }

    /// <summary>
    /// The uncompressed content of one entry, read into memory. The name is matched ordinally after
    /// turning backslashes into forward slashes, the same form <see cref="EntryNames"/> returns.
    /// </summary>
    public static byte[] ReadEntryBytes(string zipPath, string name)
    {
        using var zip = ZipFile.OpenRead(zipPath);
        var entry = zip.Entries.SingleOrDefault(e => string.Equals(
                e.FullName.Replace('\\', '/'), name, StringComparison.Ordinal))
            ?? throw new FileNotFoundException($"The archive '{zipPath}' has no entry '{name}'.");

        using var stream = entry.Open();
        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        return buffer.ToArray();
    }

    /// <summary>
    /// The <c>*.zip</c> files directly in <paramref name="folder"/>, sorted by name; an empty list
    /// when the folder does not exist. A staging file ends in <c>.zip.tmp</c> and is not listed.
    /// </summary>
    public static IReadOnlyList<string> ArchivesIn(string folder) =>
        Directory.Exists(folder)
            ? Directory.GetFiles(folder, "*.zip")
                .Where(path => path.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
                .Order(StringComparer.OrdinalIgnoreCase)
                .ToList()
            : [];
}
