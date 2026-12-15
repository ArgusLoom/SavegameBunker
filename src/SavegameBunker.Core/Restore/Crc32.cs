namespace SavegameBunker.Core.Restore;

/// <summary>
/// CRC-32 as the ZIP format defines it (IEEE 802.3, reflected polynomial <c>0xEDB88320</c>), written out here because
/// <c>System.IO.Hashing</c> is not in the shared framework and the two-package rule forbids adding it (05-05 review
/// finding 3).
/// </summary>
/// <remarks>
/// Restore needs it for legacy archives, which have no manifest hashes. .NET 10 does not check an entry's CRC while it
/// reads the entry (measured on 10.0.16: a stored entry with one flipped byte reads without error), so comparing the
/// entry stream with the file extracted from that same stream can never catch a damaged byte. The CRC of the extracted
/// file against <c>ZipArchiveEntry.Crc32</c> from the central directory can. This detects damage, not deliberate
/// tampering: a CRC is easy to forge. That is enough, because the archive itself is the user's source of truth and the
/// restore only has to prove it wrote what the archive says.
/// </remarks>
internal static class Crc32
{
    private const uint Polynomial = 0xEDB88320;
    private const int BufferSize = 81920;

    private static readonly uint[] Table = BuildTable();

    /// <summary>
    /// Adds <paramref name="data"/> to a running CRC. Start with <c>0</c>; the value is already finished (pre- and
    /// post-inverted like the ZIP CRC), so splitting the input over several calls gives the same value as one call.
    /// </summary>
    internal static uint Append(uint crc, ReadOnlySpan<byte> data)
    {
        uint value = ~crc;
        foreach (byte b in data)
        {
            value = Table[(value ^ b) & 0xFF] ^ (value >> 8);
        }

        return ~value;
    }

    /// <summary>Reads <paramref name="stream"/> to its end and returns the byte count and the CRC-32 of what was read.</summary>
    internal static async Task<(long Length, uint Crc)> ComputeAsync(Stream stream, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(stream);
        byte[] buffer = new byte[BufferSize];
        long length = 0;
        uint crc = 0;
        int read;
        while ((read = await stream.ReadAsync(buffer.AsMemory(), ct).ConfigureAwait(false)) > 0)
        {
            crc = Append(crc, buffer.AsSpan(0, read));
            length += read;
        }

        return (length, crc);
    }

    private static uint[] BuildTable()
    {
        uint[] table = new uint[256];
        for (uint index = 0; index < table.Length; index++)
        {
            uint value = index;
            for (int bit = 0; bit < 8; bit++)
            {
                value = (value & 1) != 0 ? (value >> 1) ^ Polynomial : value >> 1;
            }

            table[index] = value;
        }

        return table;
    }
}
