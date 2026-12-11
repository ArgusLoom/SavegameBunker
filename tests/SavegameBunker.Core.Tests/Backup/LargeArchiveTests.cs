using System.Diagnostics;
using Microsoft.Extensions.Time.Testing;
using SavegameBunker.Core.Backup;
using SavegameBunker.Core.IO;
using SavegameBunker.Core.Outcomes;
using SavegameBunker.Core.Tests.IO;

namespace SavegameBunker.Core.Tests.Backup;

/// <summary>
/// A save set above 65,535 files needs Zip64 in the archive (assumption A4 of phase 4): the proof is a
/// generated tree of 65,536 files written and verified. The tree exists only for the run and is never committed.
/// </summary>
public sealed class LargeArchiveTests : IDisposable
{
    private const int FileCount = 65_536;

    private readonly TempFolder _temp = new();
    private readonly FakeTimeProvider _clock = new();

    public void Dispose() => _temp.Dispose();

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-277")]
    public async Task A_save_set_of_65536_files_is_written_and_verified_as_a_Zip64_archive()
    {
        Stopwatch clock = Stopwatch.StartNew();
        string save = _temp.Combine("save");
        string archives = _temp.Combine("archives");
        Directory.CreateDirectory(archives);
        for (int folder = 0; folder < 256; folder++)
        {
            string directory = Path.Combine(save, "d" + folder.ToString("x2", System.Globalization.CultureInfo.InvariantCulture));
            Directory.CreateDirectory(directory);
            for (int file = 0; file < 256; file++)
            {
                await File.WriteAllBytesAsync(Path.Combine(directory, "f" + file.ToString("x2", System.Globalization.CultureInfo.InvariantCulture)), [(byte)file], TestContext.Current.CancellationToken);
            }
        }

        TimeSpan generateTime = clock.Elapsed;
        PhysicalFileOperations files = new(_clock);
        WalkResult walk = SnapshotWalker.Walk(save, CancellationToken.None);
        StagingResult.Written written = Assert.IsType<StagingResult.Written>(
            await new ArchiveWriter(files, _clock).WriteStagingAsync(archives, walk, "game", "tpl", null, TestContext.Current.CancellationToken));
        TimeSpan writeTime = clock.Elapsed - generateTime;
        Result<VerifiedArchive> verified = await new ArchiveVerifier(files, _clock).VerifyAsync(written.StagingPath, null, TestContext.Current.CancellationToken);
        TimeSpan verifyTime = clock.Elapsed - generateTime - writeTime;

        Assert.True(verified.IsSuccess, verified.Error?.Detail);
        Assert.Equal(FileCount, written.Manifest.Files.Count);
        Assert.Equal(FileCount, verified.Value!.Entries);

        // The Zip64 end-of-central-directory record (PK 06 06) sits just before its locator and the plain record.
        byte[] archive = await File.ReadAllBytesAsync(written.StagingPath, TestContext.Current.CancellationToken);
        Assert.True(archive.AsSpan(archive.Length - 128).IndexOf("PK\u0006\u0006"u8) >= 0, "The archive has no Zip64 end-of-central-directory record.");
        TestContext.Current.TestOutputHelper?.WriteLine($"65,536 entries: generate {generateTime.TotalSeconds:F1} s, walk and write {writeTime.TotalSeconds:F1} s, verify {verifyTime.TotalSeconds:F1} s on {Environment.OSVersion.Platform}.");
    }
}
