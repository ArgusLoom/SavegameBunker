using System.Globalization;
using SavegameBunker.Core.Domain;
using SavegameBunker.Core.Tests.Architecture;

namespace SavegameBunker.Core.Tests.Domain;

/// <summary>
/// CONT-02: <see cref="ArchiveName"/> reads every v1 name form, writes the v2 forms, and orders
/// names by <see cref="ArchiveNameComparer"/> instead of as strings.
/// </summary>
public sealed class ArchiveNameTests
{
    private static readonly DateTime Taken = new(2026, 12, 8, 10, 3, 41, DateTimeKind.Unspecified);

    public static TheoryData<string, ArchiveKind, bool, int> AcceptedForms => new()
    {
        { "2026-12-08_100341.zip", ArchiveKind.Complete, false, 0 },
        { "2026-12-08_100341-partial.zip", ArchiveKind.Partial, false, 0 },
        { "2026-12-08_100341-pre-restore.zip", ArchiveKind.Complete, true, 0 },
        { "2026-12-08_100341-pre-restore-partial.zip", ArchiveKind.Partial, true, 0 },
        { "2026-12-08_100341-1.zip", ArchiveKind.Complete, false, 1 },
        { "2026-12-08_100341-partial-12.zip", ArchiveKind.Partial, false, 12 },
        { "2026-12-08_100341-pre-restore-3.zip", ArchiveKind.Complete, true, 3 },
        { "2026-12-08_100341-pre-restore-partial-100.zip", ArchiveKind.Partial, true, 100 },
        { "2026-12-08_100341-PARTIAL.ZIP", ArchiveKind.Partial, false, 0 },
        { "2026-12-08_100341-999999999.zip", ArchiveKind.Complete, false, 999_999_999 },
    };

    public static TheoryData<string> RejectedNames =>
    [
        string.Empty,
        ".zip",
        "2026-12-08_100341",
        "2026-12-08_100341.zip.bak",
        "renamed-by-user.zip",
        "2026-11-20_183000_slot2.zip",
        "2026-13-45_256199.zip",
        "2026-02-30_100341.zip",
        "2026-12-08_246000.zip",
        "2026-12-08_100341-0.zip",
        "2026-12-08_100341-01.zip",
        "2026-12-08_100341-1000000000.zip",
        "2026-12-08_100341-.zip",
        "2026-12-08_100341-x.zip",
        "2026-12-08_100341-partial-pre-restore.zip",
        "2026-12-08_100341-partialx.zip",
        "2026-12-08_100341 .zip",
        "\u0662\u0660\u0662\u0666-12-08_100341.zip",
        "2026-12-08_\u0661\u0660\u0660\u0663\u0664\u0661.zip",
        "2026-12-08_100341-\u0661.zip",
        "2026-12-08-100341.zip",
        "x2026-12-08_100341.zip",
    ];

    [Fact]
    public void A_bare_name_gives_its_time_with_unspecified_kind()
    {
        ArchiveName? name = ArchiveName.Parse("2026-12-08_100341.zip");

        Assert.NotNull(name);
        Assert.Equal(Taken, name.TakenAt);
        Assert.Equal(DateTimeKind.Unspecified, name.TakenAt.Kind);
        Assert.Equal("2026-12-08_100341.zip", name.FileName);
    }

    [Theory]
    [MemberData(nameof(AcceptedForms))]
    public void Every_v1_and_v2_form_parses_with_its_kind_flag_and_sequence(string fileName, ArchiveKind kind, bool legacy, int sequence)
    {
        ArchiveName? name = ArchiveName.Parse(fileName);

        Assert.NotNull(name);
        Assert.Equal(kind, name.Kind);
        Assert.Equal(legacy, name.IsLegacySafetyCopy);
        Assert.Equal(sequence, name.Sequence);
        Assert.Equal(Taken, name.TakenAt);
    }

    [Theory]
    [MemberData(nameof(RejectedNames))]
    public void A_name_that_is_not_an_archive_name_is_null(string fileName)
    {
        Assert.Null(ArchiveName.Parse(fileName));
    }

    [Fact]
    public void A_null_name_is_not_an_archive_name()
    {
        Assert.Null(ArchiveName.Parse(null));
    }

    // v2 rule, not v1 (review 02-07): v1 took the time of any suffixed archive from the file's
    // modified time (BackupService.cs:517-523@v1.0.2). Here no file exists at all, so the time can
    // only come from the 17 characters of the name.
    [Theory]
    [InlineData("2026-12-08_100341-partial.zip")]
    [InlineData("2026-12-08_100341-pre-restore.zip")]
    [InlineData("2026-12-08_100341-1.zip")]
    public void A_suffixed_name_takes_its_time_from_the_name_not_from_a_file(string fileName)
    {
        Assert.Equal(Taken, ArchiveName.Parse(fileName)!.TakenAt);
    }

    [Fact]
    public void Every_row_of_the_fixture_readme_table_with_a_v1_name_parses()
    {
        string readme = File.ReadAllText(Path.Combine(RepoPaths.Tests, "SavegameBunker.Acceptance", "Fixtures", "README.md"));
        string[] rows = [.. SectionTableRows(readme, "Original v1 archive names")];

        Assert.True(rows.Length >= 6, "The 'Original v1 archive names' table was not found or is too short.");
        int parsed = 0;
        foreach (string row in rows)
        {
            string[] cells = [.. row.Trim().Trim('|').Split('|').Select(cell => cell.Trim().Trim('`'))];
            if (cells[1].StartsWith('(')) // "(copy of plain.zip; no v1 name)"
            {
                Assert.Null(ArchiveName.Parse(cells[0]));
                continue;
            }

            Assert.True(ArchiveName.Parse(cells[1]) is not null, $"The v1 name '{cells[1]}' of {cells[0]} does not parse.");
            parsed++;
        }

        Assert.True(parsed >= 5);
    }

    [Fact]
    public void ForBackup_writes_the_bare_and_partial_forms_and_truncates_to_the_second()
    {
        var now = new DateTimeOffset(2026, 12, 8, 10, 3, 41, 987, TimeSpan.FromHours(1));

        Assert.Equal("2026-12-08_100341.zip", ArchiveName.ForBackup(now, ArchiveKind.Complete).FileName);
        Assert.Equal("2026-12-08_100341-partial.zip", ArchiveName.ForBackup(now, ArchiveKind.Partial).FileName);
        Assert.Equal(Taken, ArchiveName.ForBackup(now, ArchiveKind.Complete).TakenAt);
    }

    [Fact]
    public void WithSequence_appends_the_collision_number_after_the_partial_marker()
    {
        var now = new DateTimeOffset(2026, 12, 8, 10, 3, 41, TimeSpan.Zero);

        Assert.Equal("2026-12-08_100341-3.zip", ArchiveName.ForBackup(now, ArchiveKind.Complete).WithSequence(3).FileName);
        Assert.Equal("2026-12-08_100341-partial-3.zip", ArchiveName.ForBackup(now, ArchiveKind.Partial).WithSequence(3).FileName);
        Assert.Equal("2026-12-08_100341-pre-restore-2.zip", ArchiveName.Parse("2026-12-08_100341-pre-restore.zip")!.WithSequence(2).FileName);
        Assert.Equal(7, ArchiveName.Parse("2026-12-08_100341-2.zip")!.WithSequence(7).Sequence);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(1_000_000_000)]
    public void WithSequence_rejects_a_number_the_parser_would_not_read_back(int sequence)
    {
        ArchiveName name = ArchiveName.ForBackup(DateTimeOffset.UnixEpoch, ArchiveKind.Complete);

        Assert.Throws<ArgumentOutOfRangeException>(() => name.WithSequence(sequence));
    }

    [Fact]
    public void A_produced_name_round_trips_under_a_calendar_that_is_not_gregorian()
    {
        CultureInfo original = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("th-TH");
            var now = new DateTimeOffset(2026, 12, 8, 10, 3, 41, TimeSpan.Zero);

            ArchiveName produced = ArchiveName.ForBackup(now, ArchiveKind.Partial).WithSequence(2);
            ArchiveName? parsed = ArchiveName.Parse(produced.FileName);

            Assert.StartsWith("2026-12-08_100341", produced.FileName, StringComparison.Ordinal);
            Assert.Equal(produced, parsed);
            Assert.Equal(Taken, parsed!.TakenAt);
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }
    }

    [Fact]
    public void Equality_ignores_the_case_of_the_file_name()
    {
        ArchiveName? lower = ArchiveName.Parse("2026-12-08_100341-partial.zip");
        ArchiveName? upper = ArchiveName.Parse("2026-12-08_100341-PARTIAL.ZIP");

        Assert.Equal(lower, upper);
        Assert.Equal(lower!.GetHashCode(), upper!.GetHashCode());
    }

    [Fact]
    public void Names_order_by_time_then_numeric_sequence_then_markers()
    {
        string[] shuffled =
        [
            "2026-12-08_100341-10.zip",
            "2026-12-08_100342.zip",
            "2026-12-08_100341-9.zip",
            "2026-12-08_100341-1.zip",
            "2026-12-08_100341.zip",
        ];

        string[] sorted = [.. shuffled.Select(name => ArchiveName.Parse(name)!).Order(ArchiveNameComparer.Instance).Select(name => name.FileName)];

        Assert.Equal(
            [
                "2026-12-08_100341.zip",
                "2026-12-08_100341-1.zip",
                "2026-12-08_100341-9.zip",
                "2026-12-08_100341-10.zip",
                "2026-12-08_100342.zip",
            ],
            sorted);
    }

    // v2 rule, not v1 (review 02-07): v1 sorted the file path as a string, so "-9" ranked newer than
    // "-10". The comparer orders the sequence as a number; a string sort would give the reverse.
    [Fact]
    public void Sequence_ten_is_newer_than_sequence_nine()
    {
        ArchiveName nine = ArchiveName.Parse("2026-12-08_100341-9.zip")!;
        ArchiveName ten = ArchiveName.Parse("2026-12-08_100341-10.zip")!;

        Assert.True(ArchiveNameComparer.Instance.Compare(nine, ten) < 0);
        Assert.True(string.CompareOrdinal(nine.FileName, ten.FileName) > 0, "The string order is the opposite, which is the point.");
    }

    [Fact]
    public void An_earlier_second_sorts_before_a_later_one_whatever_the_suffix()
    {
        ArchiveName earlierWithSuffix = ArchiveName.Parse("2026-12-08_100341-pre-restore-partial-50.zip")!;
        ArchiveName later = ArchiveName.Parse("2026-12-08_100342.zip")!;

        Assert.True(ArchiveNameComparer.Instance.Compare(earlierWithSuffix, later) < 0);
        Assert.True(ArchiveNameComparer.Instance.Compare(later, earlierWithSuffix) > 0);
    }

    [Fact]
    public void Within_one_second_and_sequence_a_complete_archive_precedes_a_partial_one_and_the_legacy_marker_follows()
    {
        ArchiveName complete = ArchiveName.Parse("2026-12-08_100341.zip")!;
        ArchiveName partial = ArchiveName.Parse("2026-12-08_100341-partial.zip")!;
        ArchiveName legacy = ArchiveName.Parse("2026-12-08_100341-pre-restore.zip")!;

        Assert.True(ArchiveNameComparer.Instance.Compare(complete, partial) < 0);
        Assert.True(ArchiveNameComparer.Instance.Compare(complete, legacy) < 0);
        Assert.Equal(0, ArchiveNameComparer.Instance.Compare(complete, ArchiveName.Parse("2026-12-08_100341.ZIP")));
    }

    [Fact]
    public void Null_sorts_first()
    {
        ArchiveName name = ArchiveName.Parse("2026-12-08_100341.zip")!;

        Assert.Equal(0, ArchiveNameComparer.Instance.Compare(null, null));
        Assert.True(ArchiveNameComparer.Instance.Compare(null, name) < 0);
        Assert.True(ArchiveNameComparer.Instance.Compare(name, null) > 0);
    }

    private static IEnumerable<string> SectionTableRows(string markdown, string heading)
    {
        bool inSection = false;
        bool inTable = false;
        foreach (string raw in markdown.Split('\n'))
        {
            string line = raw.TrimEnd('\r');
            if (!inSection)
            {
                inSection = line.StartsWith("## ", StringComparison.Ordinal) && line.Contains(heading, StringComparison.Ordinal);
                continue;
            }

            if (line.StartsWith('|'))
            {
                inTable = true;
                bool isHeaderOrRule = line.Contains("Fixture", StringComparison.Ordinal) || line.StartsWith("|---", StringComparison.Ordinal);
                if (!isHeaderOrRule)
                {
                    yield return line;
                }
            }
            else if (inTable)
            {
                yield break;
            }
        }
    }
}
