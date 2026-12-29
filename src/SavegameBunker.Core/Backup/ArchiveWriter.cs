using SavegameBunker.Core.IO;
using SavegameBunker.Core.Outcomes;
using SavegameBunker.Core.Paths;

namespace SavegameBunker.Core.Backup;

/// <summary>What <see cref="ArchiveWriter.WriteStagingAsync"/> produced.</summary>
internal abstract record StagingResult
{
    private StagingResult()
    {
    }

    /// <summary>The staging file is complete; the caller verifies it and publishes it, or deletes it.</summary>
    /// <param name="StagingPath">The staging file inside the archive folder.</param>
    /// <param name="Manifest">The manifest written into it, built from the packed bytes.</param>
    internal sealed record Written(string StagingPath, Manifest Manifest) : StagingResult;

    /// <summary>Not one file could be read, so no archive exists and no staging file was left behind.</summary>
    /// <param name="Skipped">Every path that could not be read, under the names the walk and the seam reported.</param>
    internal sealed record AllUnreadable(IReadOnlyList<UnreadablePath> Skipped) : StagingResult;

    /// <summary>The archive could not be written; the staging file was removed on a best-effort basis.</summary>
    /// <param name="Error">The failure, with the exception text as detail.</param>
    internal sealed record Failed(OperationError Error) : StagingResult;
}

/// <summary>
/// Stages one archive in a game's archive folder: the files of a walk at the archive root and a manifest
/// built from what the seam actually packed (BAK-01, BAK-02). The caller verifies the staging file and
/// publishes it; the writer never makes a final name.
/// </summary>
/// <remarks>
/// The manifest takes length and SHA-256 only from the packed bytes. A file that changed between the walk
/// and the pack is archived with the bytes the pack read and is listed in <c>changedWhileRead</c>, so the
/// archive stays a valid, verifiable copy that says it may be inconsistent. A file that cannot be opened
/// is skipped by the seam before its entry exists and is named in <c>skipped</c>.
/// <para>
/// A manifest path list must stay parseable, and the parser refuses every name <see cref="ArchiveEntryPath"/>
/// refuses. The walk keeps such a name (a trailing dot, a device name, a name that collides under the Windows
/// comparison of another entry) in its unreadable list under its raw spelling, so the writer writes
/// <see cref="UnrepresentableName"/> in its place. The raw names still reach the user through
/// <see cref="StagingResult.AllUnreadable"/> and the walk itself; the manifest only has to say that something
/// was left out.
/// </para>
/// </remarks>
internal sealed class ArchiveWriter(IFileOperations files, TimeProvider clock)
{
    /// <summary>
    /// The path a manifest's <c>skipped</c> list holds for an unreadable name that no archive path can spell.
    /// It lies in the reserved folder, which a walk leaves out and extraction never writes, so it cannot be a real file.
    /// </summary>
    internal const string UnrepresentableName = ".savegamebunker/unrepresentable";

    /// <summary>
    /// Writes the staging file for <paramref name="walk"/> into <paramref name="archiveFolder"/>, which must exist.
    /// </summary>
    /// <param name="archiveFolder">The game's archive folder; the staging file is a hidden <c>.&lt;guid&gt;.zip.tmp</c> in it.</param>
    /// <param name="walk">What the walk saw; the files are read from <see cref="Snapshot.Root"/>.</param>
    /// <param name="gameId">The id recorded in the manifest.</param>
    /// <param name="saveDirTemplate">The save-folder template recorded in the manifest.</param>
    /// <param name="packedBytes">Receives the source bytes packed so far, across all files.</param>
    /// <param name="ct">Cancels the write. The staging file is removed under <see cref="CancellationToken.None"/> first and the cancellation is rethrown.</param>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public async Task<StagingResult> WriteStagingAsync(
        string archiveFolder,
        WalkResult walk,
        string gameId,
        string saveDirTemplate,
        IProgress<long>? packedBytes,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(archiveFolder);
        ArgumentNullException.ThrowIfNull(walk);
        ArgumentNullException.ThrowIfNull(gameId);
        ArgumentNullException.ThrowIfNull(saveDirTemplate);

        Snapshot snapshot = walk.Snapshot;
        string staging = ArchiveStore.NewStagingPath(archiveFolder);
        Dictionary<string, FileEntry> walked = snapshot.Files.ToDictionary(f => f.RelativePath, StringComparer.Ordinal);
        List<ArchivePayloadEntry> entries = [.. snapshot.Files
            .OrderBy(f => f.RelativePath, StringComparer.Ordinal)
            .Select(f => new ArchivePayloadEntry(Require(f.RelativePath), SourcePath(snapshot, f.RelativePath), f.LastWriteUtc))];
        List<ArchiveEntryPath> emptyDirectories = [.. snapshot.EmptyDirectories.Select(Require)];

        Manifest? manifest = null;
        List<UnreadablePath> unreadable = [];
        List<UnreadablePath> failedReads = [];
        DateTime stamp = clock.GetUtcNow().UtcDateTime;
        ArchivePayload payload = new(
            entries,
            emptyDirectories,
            stamp,
            (packed, skipped) =>
            {
                unreadable = [.. snapshot.Unreadable, .. failedReads, .. skipped.Select(s => new UnreadablePath(s.EntryPath.ZipName, s.Reason))];
                manifest = BuildManifest(snapshot, walked, packed, unreadable, gameId, saveDirTemplate, stamp);
                return ManifestJson.Serialize(manifest);
            });

        // Removing the staging file is the cleanup of every outcome except Written, so the helper runs it
        // under CancellationToken.None after a cancel or a failure alike.
        bool keep = false;
        return await Cancellable.RunAsync<StagingResult>(
            async token =>
            {
                bool packed = false;
                while (!packed)
                {
                    try
                    {
                        await files.CreateArchiveAsync(staging, payload, packedBytes, token).ConfigureAwait(false);
                        packed = true;
                    }
                    catch (SourceReadException ex) when (entries.RemoveAll(entry => entry.EntryPath == ex.EntryPath) > 0)
                    {
                        // The half entry cannot be taken out of the ZIP, so it is written again without that file, which is
                        // then left out and named like one that could not be opened (BAK-08). Each turn has one file less.
                        failedReads.Add(new UnreadablePath(ex.EntryPath.ZipName, UnreadableClassifier.Classify(ex.InnerException!)));
                        await files.DeleteFileAsync(staging, token).ConfigureAwait(false);
                    }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                    {
                        return new StagingResult.Failed(OperationError.Of(ErrorCode.WriteFailed, staging).WithDetail(ex.Message));
                    }
                }

                if (manifest!.Files.Count == 0 && unreadable.Count > 0)
                {
                    return new StagingResult.AllUnreadable(unreadable);
                }

                keep = true;
                return new StagingResult.Written(staging, manifest);
            },
            () => throw new OperationCanceledException(ct),
            async cleanupToken =>
            {
                if (keep)
                {
                    return;
                }

                try
                {
                    await files.DeleteFileAsync(staging, cleanupToken).ConfigureAwait(false);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    // Best effort: a hidden *.zip.tmp is never listed as an archive, and the engine sweeps leftovers.
                }
            },
            ct).ConfigureAwait(false);
    }

    private static Manifest BuildManifest(
        Snapshot snapshot,
        Dictionary<string, FileEntry> walked,
        IReadOnlyList<PackedEntry> packed,
        List<UnreadablePath> unreadable,
        string gameId,
        string saveDirTemplate,
        DateTime createdUtc)
    {
        List<ManifestFile> manifestFiles = new(packed.Count);
        List<string> changedWhileRead = [];
        foreach (PackedEntry entry in packed)
        {
            string path = entry.EntryPath.ZipName;
            FileEntry seen = walked[path];

            // Length and hash are the packed bytes' and nothing else; the walk only supplies the time the file had then.
            manifestFiles.Add(new ManifestFile(path, entry.Length, seen.LastWriteUtc, entry.Sha256Hex));
            if (entry.Length != seen.Length || ChangedOnDisk(SourcePath(snapshot, path), seen))
            {
                changedWhileRead.Add(path);
            }
        }

        HashSet<string> listed = new(StringComparer.Ordinal);
        List<UnreadablePath> skipped = [];
        foreach (UnreadablePath path in unreadable)
        {
            UnreadablePath representable = IsRepresentable(path.RelativePath) ? path : new UnreadablePath(UnrepresentableName, path.Reason);
            if (listed.Add(representable.RelativePath))
            {
                skipped.Add(representable);
            }
        }

        return Manifest.Create(gameId, saveDirTemplate, createdUtc, manifestFiles, snapshot.EmptyDirectories, skipped, changedWhileRead);
    }

    // The same test the manifest parser applies to a path: valid, and already in the one spelling an archive uses.
    private static bool IsRepresentable(string path)
    {
        Result<ArchiveEntryPath> checkedPath = ArchiveEntryPath.Validate(path);
        return checkedPath.IsSuccess && !checkedPath.Value!.IsDirectory && checkedPath.Value.ZipName == path;
    }

    // A file that is gone, or that cannot be asked, counts as changed: the pack read it, so its state afterwards is unknown.
    private static bool ChangedOnDisk(string sourcePath, FileEntry walked)
    {
        try
        {
            return new FileInfo(sourcePath).Length != walked.Length || File.GetLastWriteTimeUtc(sourcePath) != walked.LastWriteUtc;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return true;
        }
    }

    private static string SourcePath(Snapshot snapshot, string relativePath) =>
        Path.Combine(snapshot.Root, relativePath.Replace('/', Path.DirectorySeparatorChar));

    // The walk only lists names it already validated, so a refusal here is a caller bug, not a user error.
    private static ArchiveEntryPath Require(string relativePath)
    {
        Result<ArchiveEntryPath> checkedPath = ArchiveEntryPath.Validate(relativePath);
        return checkedPath.IsSuccess
            ? checkedPath.Value!
            : throw new ArgumentException($"The walk holds the name '{relativePath}', which no archive can hold.", nameof(relativePath));
    }
}
