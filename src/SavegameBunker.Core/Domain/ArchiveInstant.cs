namespace SavegameBunker.Core.Domain;

/// <summary>
/// Turns the local wall-clock stamp of a legacy archive name into an instant, so a legacy archive
/// and a v2 archive (whose instant is the manifest's <c>createdUtc</c>) can be ordered on one line.
/// </summary>
/// <remarks>
/// A name carries a local stamp and no offset, so two hours a year need a rule (ROADMAP Phase 4 Process,
/// RESEARCH Pitfall 8). When the clocks go back, a stamp in the repeated hour is ambiguous and resolves to
/// the earlier instant, the one still on daylight time (the larger UTC offset). When the clocks go forward,
/// a stamp in the skipped hour never existed on a wall clock, so it moves forward one hour and is read
/// there. The zone is the clock's own (<see cref="TimeProvider.LocalTimeZone"/>); a machine whose zone
/// changed since the backup shifts a legacy archive's instant by the difference, as it did in v1 (A6).
/// A stamp at the very edge of the date range, whose offset would leave it, is read as UTC, so every name that parses has an instant.
/// </remarks>
internal static class ArchiveInstant
{
    /// <summary>The instant <paramref name="localStamp"/> names in <paramref name="zone"/>; its kind is ignored.</summary>
    /// <param name="localStamp">The wall-clock time written in the archive name.</param>
    /// <param name="zone">The zone the name was written in: <see cref="TimeProvider.LocalTimeZone"/>.</param>
    public static DateTimeOffset FromLocalStamp(DateTime localStamp, TimeZoneInfo zone)
    {
        ArgumentNullException.ThrowIfNull(zone);
        DateTime stamp = DateTime.SpecifyKind(localStamp, DateTimeKind.Unspecified);
        if (zone.IsInvalidTime(stamp))
        {
            stamp = stamp.AddHours(1);
        }

        TimeSpan offset = zone.IsAmbiguousTime(stamp)
            ? zone.GetAmbiguousTimeOffsets(stamp).Max()
            : zone.GetUtcOffset(stamp);

        // A name may carry any real date, and the offset of a stamp in year 1 or year 9999 would push the UTC
        // time out of range, where the constructor throws. Read such a stamp as UTC rather than fail the listing.
        long utcTicks = stamp.Ticks - offset.Ticks;
        return utcTicks is < 0 || utcTicks > DateTime.MaxValue.Ticks
            ? new DateTimeOffset(stamp, TimeSpan.Zero)
            : new DateTimeOffset(stamp, offset);
    }
}
