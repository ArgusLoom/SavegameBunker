using SavegameBunker.Core.Paths;

namespace SavegameBunker.Core.IO;

/// <summary>One file to pack: where it is read from, the name it gets in the archive and the time it carries.</summary>
/// <param name="EntryPath">The validated archive name (CONT-03).</param>
/// <param name="SourcePath">The file on disk, opened through the shared-read rule.</param>
/// <param name="LastWriteUtc">The time recorded for the entry. The seam never reads the wall clock for it.</param>
public sealed record ArchivePayloadEntry(ArchiveEntryPath EntryPath, string SourcePath, DateTime LastWriteUtc);

/// <summary>What was actually packed for one file: the byte count and SHA-256 of the bytes read.</summary>
/// <param name="EntryPath">The archive name of the entry. Manifest keys use its <see cref="ArchiveEntryPath.ZipName"/>, the spelling the ZIP holds.</param>
/// <param name="Length">The number of bytes read from the source, not a size taken before packing.</param>
/// <param name="Sha256Hex">The SHA-256 of those bytes, lowercase hexadecimal.</param>
public sealed record PackedEntry(ArchiveEntryPath EntryPath, long Length, string Sha256Hex);

/// <summary>
/// Everything <see cref="IFileOperations.CreateArchiveAsync"/> needs to write one archive.
/// </summary>
/// <remarks>
/// The manifest describes the packed bytes (BAK-02): the seam hashes while it packs and hands the
/// result to <paramref name="BuildManifest"/>, so the manifest cannot disagree with the archive even
/// when a source file changes between the walk and the packing. Phase 4 implements the callback.
/// ZIP entry times are DOS times: a 2-second floor, the wall-clock digits of the local time and a range
/// of 1980-01-01 to 2107-12-31, so they are never trusted to carry a time; the manifest is the record.
/// </remarks>
/// <param name="Entries">The files, packed in this order.</param>
/// <param name="EmptyDirectories">Folders without files that still have to exist after a restore.</param>
/// <param name="ManifestLastWriteUtc">The time recorded for the manifest entry.</param>
/// <param name="BuildManifest">Builds the manifest bytes from what was packed.</param>
public sealed record ArchivePayload(
    IReadOnlyList<ArchivePayloadEntry> Entries,
    IReadOnlyList<ArchiveEntryPath> EmptyDirectories,
    DateTime ManifestLastWriteUtc,
    Func<IReadOnlyList<PackedEntry>, ReadOnlyMemory<byte>> BuildManifest)
{
    /// <summary>The archive entry that holds the manifest. Extraction never writes anything below <c>.savegamebunker/</c>.</summary>
    public const string ManifestEntryName = ".savegamebunker/manifest.json";
}

/// <summary>One file to extract: its archive name and the time it gets on disk.</summary>
/// <param name="EntryPath">The validated archive name, looked up by ordinal comparison of its ZIP form (segments joined with <c>/</c>), so <c>dir\b.bin</c> and <c>dir/b.bin</c> name the same entry.</param>
/// <param name="LastWriteUtc">The time set on the extracted file; it comes from the manifest, never from the ZIP entry.</param>
public sealed record ExtractionEntry(ArchiveEntryPath EntryPath, DateTime LastWriteUtc);

/// <summary>The files and empty folders <see cref="IFileOperations.ExtractArchiveAsync"/> writes, and nothing else.</summary>
/// <param name="Entries">The files to write.</param>
/// <param name="EmptyDirectories">Folders to create without files in them.</param>
public sealed record ExtractionPlan(
    IReadOnlyList<ExtractionEntry> Entries,
    IReadOnlyList<ArchiveEntryPath> EmptyDirectories);
