using System.IO.Compression;
using SavegameBunker.Core.Restore;

namespace SavegameBunker.Core.Tests.Restore;

/// <summary>
/// <see cref="Crc32"/>: the ZIP CRC without a package, the instrument that catches a damaged byte of a legacy archive
/// after extraction (review finding 3).
/// </summary>
public sealed class Crc32Tests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-086")]
    public void The_check_value_of_the_standard_test_string_is_0xCBF43926_and_empty_input_is_zero()
    {
        Assert.Equal(0xCBF43926u, Crc32.Append(0, "123456789"u8));
        Assert.Equal(0u, Crc32.Append(0, ReadOnlySpan<byte>.Empty));
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-086")]
    public void An_input_split_into_three_calls_gives_the_value_of_one_call()
    {
        byte[] data = Pattern(100_000);

        uint split = Crc32.Append(Crc32.Append(Crc32.Append(0, data.AsSpan(0, 7)), data.AsSpan(7, 60_000)), data.AsSpan(60_007));

        Assert.Equal(Crc32.Append(0, data), split);
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-086")]
    public async Task The_crc_of_a_stream_equals_the_crc_a_zip_writer_stored_in_the_central_directory()
    {
        byte[] data = Pattern(300_000);
        ZipArchiveEntry stored = StoredEntry(data, out ZipArchive reader);
        using ZipArchive _ = reader;

        (long length, uint crc) = await Crc32.ComputeAsync(new MemoryStream(data), Ct);

        Assert.Equal(stored.Length, length);
        Assert.Equal(stored.Crc32, crc);
    }

    // Bytes that are not all alike, so a table or a reflection mistake cannot hide behind a repeating value.
    private static byte[] Pattern(int length)
    {
        byte[] data = new byte[length];
        for (int index = 0; index < data.Length; index++)
        {
            data[index] = unchecked((byte)((index * 31) + (index / 7)));
        }

        return data;
    }

    // A stored entry written by ZipArchive, read back so its Crc32 comes from the central directory.
    private static ZipArchiveEntry StoredEntry(byte[] data, out ZipArchive reader)
    {
        MemoryStream archive = new();
        using (ZipArchive writer = new(archive, ZipArchiveMode.Create, leaveOpen: true))
        {
            using Stream entry = writer.CreateEntry("data.bin", CompressionLevel.NoCompression).Open();
            entry.Write(data);
        }

        archive.Position = 0;
        reader = new ZipArchive(archive, ZipArchiveMode.Read);
        return reader.GetEntry("data.bin")!;
    }
}
