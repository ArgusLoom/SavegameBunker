using System.IO.Compression;
using System.Security.Cryptography;
using Microsoft.Extensions.Time.Testing;
using SavegameBunker.Core.Backup;
using SavegameBunker.Core.IO;
using SavegameBunker.Core.Outcomes;
using SavegameBunker.Core.Tests.IO;

namespace SavegameBunker.Core.Tests.Backup;

/// <summary>
/// <see cref="ArchiveWriter"/>: stages an archive whose manifest is built from the bytes the seam packed, not
/// from the walk (BAK-01, BAK-02), and reads the same archive back through <see cref="ArchiveVerifier"/>.
/// </summary>
public sealed class ArchiveWriterTests : IDisposable
{
    private readonly TempFolder _temp = new();
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 11, 8, 0, 0, TimeSpan.Zero));
    private readonly ArchiveWriter _writer;
    private readonly ArchiveVerifier _verifier;

    public ArchiveWriterTests()
    {
        PhysicalFileOperations files = new(_clock);
        _writer = new ArchiveWriter(files, _clock);
        _verifier = new ArchiveVerifier(files, _clock);
    }

    public void Dispose() => _temp.Dispose();

    private string Save => _temp.Combine("save");

    private string Archives => _temp.Combine("archives", "game");

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-260")]
    public async Task A_walked_tree_is_staged_with_its_files_at_the_root_and_a_manifest_of_the_packed_hashes_and_verifies()
    {
        Write("a.dat", "alpha");
        Write("nested/deep/b.dat", "beta beta beta");
        Write("nested/c.txt", "gamma");
        Directory.CreateDirectory(Archives);
        WalkResult walk = SnapshotWalker.Walk(Save, CancellationToken.None);

        StagingResult result = await _writer.WriteStagingAsync(Archives, walk, "game", "%DOCUMENTS%/Game", null, TestContext.Current.CancellationToken);

        StagingResult.Written written = Assert.IsType<StagingResult.Written>(result);
        Assert.Equal(Archives, Path.GetDirectoryName(written.StagingPath));
        Assert.EndsWith(".zip.tmp", written.StagingPath, StringComparison.Ordinal);
        Assert.StartsWith(".", Path.GetFileName(written.StagingPath), StringComparison.Ordinal);
        Assert.Equal(3, written.Manifest.Files.Count);
        Assert.True(written.Manifest.IsComplete);
        Assert.Empty(written.Manifest.ChangedWhileRead);
        Assert.Equal(new DateTime(2026, 12, 11, 8, 0, 0, DateTimeKind.Utc), written.Manifest.CreatedUtc);
        foreach (ManifestFile file in written.Manifest.Files)
        {
            byte[] onDisk = await File.ReadAllBytesAsync(Path.Combine(Save, file.Path.Replace('/', Path.DirectorySeparatorChar)), TestContext.Current.CancellationToken);
            Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(onDisk)), file.Sha256);
            Assert.Equal(onDisk.Length, file.Length);
        }

        await using (ZipArchive zip = await ZipFile.OpenReadAsync(written.StagingPath, TestContext.Current.CancellationToken))
        {
            Assert.Equal(
                [ArchivePayload.ManifestEntryName, "a.dat", "nested/c.txt", "nested/deep/b.dat"],
                zip.Entries.Select(e => e.FullName).Order(StringComparer.Ordinal));
        }

        Result<VerifiedArchive> verified = await _verifier.VerifyAsync(written.StagingPath, null, TestContext.Current.CancellationToken);

        Assert.True(verified.IsSuccess, verified.Error?.Detail);
        Assert.Equal(3, verified.Value!.Entries);
        Assert.Equal(written.Manifest.Files.Sum(f => f.Length), verified.Value.PayloadBytes);
        Assert.Equal([written.StagingPath], Directory.GetFiles(Archives));
    }

    private void Write(string relative, string content)
    {
        string path = Path.Combine(Save, relative.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
    }
}
