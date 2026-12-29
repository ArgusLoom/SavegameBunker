using SavegameBunker.Core.Backup;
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

/// <summary>A file the seam could not open at pack time: it is not in the archive, and no half entry exists for it.</summary>
/// <param name="EntryPath">The archive name the file would have had.</param>
/// <param name="Reason">Why it could not be opened, classified the way a walk classifies a read failure (BAK-12).</param>
public sealed record SkippedEntry(ArchiveEntryPath EntryPath, UnreadableReason Reason);

/// <summary>A source file was opened, but reading it failed: a locked byte range, a bad sector, a cloud file that does not arrive.</summary>
/// <param name="entryPath">The archive name the file would have had.</param>
/// <param name="cause">The failure of the read.</param>
#pragma warning disable CA1032 // It is only ever thrown with the file and the cause; the standard constructors would lose both.
internal sealed class SourceReadException(ArchiveEntryPath entryPath, Exception cause) : IOException(cause.Message, cause)
#pragma warning restore CA1032
{
    /// <summary>The archive name the file would have had.</summary>
    public ArchiveEntryPath EntryPath { get; } = entryPath;
}

/// <summary>
/// Everything <see cref="IFileOperations.CreateArchiveAsync"/> needs to write one archive.
/// </summary>
/// <remarks>
/// The manifest describes the packed bytes (BAK-02): the seam hashes while it packs and hands the
/// result to <paramref name="BuildManifest"/>, so the manifest cannot disagree with the archive even
/// when a source file changes between the walk and the packing. A source that fails to open (a game holds
/// it without sharing, it vanished, access is denied) is skipped before its entry is created and handed to
/// the callback as a <see cref="SkippedEntry"/>, so one locked file never costs the whole backup (BAK-08).
/// A failure after an entry was created still fails the whole call: a half entry must never be published. When it was the
/// source that could not be read, the call fails with a <see cref="SourceReadException"/>, so the caller can write the
/// archive again without that file.
/// ZIP entry times are DOS times: a 2-second floor, the wall-clock digits of the local time and a range
/// of 1980-01-01 to 2107-12-31, so they are never trusted to carry a time; the manifest is the record.
/// </remarks>
/// <param name="Entries">The files, packed in this order.</param>
/// <param name="EmptyDirectories">Folders without files that still have to exist after a restore.</param>
/// <param name="ManifestLastWriteUtc">The time recorded for the manifest entry.</param>
/// <param name="BuildManifest">Builds the manifest bytes from what was packed and what was skipped.</param>
public sealed record ArchivePayload(
    IReadOnlyList<ArchivePayloadEntry> Entries,
    IReadOnlyList<ArchiveEntryPath> EmptyDirectories,
    DateTime ManifestLastWriteUtc,
    Func<IReadOnlyList<PackedEntry>, IReadOnlyList<SkippedEntry>, ReadOnlyMemory<byte>> BuildManifest)
{
    /// <summary>The archive entry that holds the manifest. Extraction never writes anything below <c>.savegamebunker/</c>.</summary>
    public const string ManifestEntryName = ".savegamebunker/manifest.json";
}

/// <summary>One file to extract: its archive name, the time it gets on disk and the length it must have.</summary>
/// <param name="EntryPath">The validated archive name, looked up by ordinal comparison of its ZIP form (segments joined with <c>/</c>), so <c>dir\b.bin</c> and <c>dir/b.bin</c> name the same entry.</param>
/// <param name="LastWriteUtc">The time set on the extracted file; it comes from the manifest. <c>null</c> keeps the ZIP entry's own time (a legacy archive has no manifest); only the seam reads that time.</param>
/// <param name="Length">The expected uncompressed length: the manifest length for a v2 archive, the central-directory length for a legacy one. The extractor writes at most one byte beyond it and fails with <see cref="InvalidDataException"/> unless exactly this many bytes arrive, so an archive with lying sizes cannot fill the disk (RST-03). Never negative.</param>
public sealed record ExtractionEntry(ArchiveEntryPath EntryPath, DateTime? LastWriteUtc, long Length);

/// <summary>The files and empty folders <see cref="IFileOperations.ExtractArchiveAsync"/> writes, and nothing else.</summary>
/// <param name="Entries">The files to write.</param>
/// <param name="EmptyDirectories">Folders to create without files in them.</param>
public sealed record ExtractionPlan(
    IReadOnlyList<ExtractionEntry> Entries,
    IReadOnlyList<ArchiveEntryPath> EmptyDirectories);
