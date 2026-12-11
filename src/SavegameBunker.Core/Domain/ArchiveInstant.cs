namespace SavegameBunker.Core.Domain;

/// <summary>
/// Turns the local wall-clock stamp of a legacy archive name into an instant, so a legacy archive
/// and a v2 archive (whose instant is the manifest's <c>createdUtc</c>) can be ordered on one line.
/// </summary>
internal static class ArchiveInstant
{
    /// <summary>The instant <paramref name="localStamp"/> names in <paramref name="zone"/>.</summary>
    /// <param name="localStamp">The wall-clock time written in the archive name.</param>
    /// <param name="zone">The zone the name was written in: <see cref="TimeProvider.LocalTimeZone"/>.</param>
    public static DateTimeOffset FromLocalStamp(DateTime localStamp, TimeZoneInfo zone)
    {
        ArgumentNullException.ThrowIfNull(zone);
        DateTime stamp = DateTime.SpecifyKind(localStamp, DateTimeKind.Unspecified);
        return new DateTimeOffset(stamp, zone.GetUtcOffset(stamp));
    }
}
