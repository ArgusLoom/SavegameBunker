using Microsoft.Extensions.Time.Testing;
using SavegameBunker.Core.Tests.Architecture;
using SavegameBunker.Core.Tests.Guards;

namespace SavegameBunker.Core.Tests.Outcomes;

/// <summary>
/// CONT-05: Core never picks the clock. Every type that needs time receives a
/// <see cref="TimeProvider"/> (App passes the system one at composition, plan 02-12), and tests drive
/// it with <see cref="FakeTimeProvider"/> instead of sleeping or polling.
/// </summary>
public sealed class TimeProviderTests
{
    private const string SystemClockToken = "TimeProvider.System";

    [Fact]
    public void No_core_source_references_the_system_clock_of_time_provider()
    {
        string coreFolder = Path.Combine(RepoPaths.Src, "SavegameBunker.Core");
        IReadOnlyList<string> files = SourceScan.Files(coreFolder, "*.cs");
        Assert.NotEmpty(files);

        string[] hits =
        [
            .. files.SelectMany(file => SourceScan.CodeLines(file)
                .Where(line => line.Text.Contains(SystemClockToken, StringComparison.Ordinal))
                .Select(line => $"{SourceScan.Relative(file)}:{line.Line}")),
        ];

        Assert.True(hits.Length == 0, "Core picks the system clock: " + string.Join(", ", hits));
    }

    [Fact]
    public void The_scan_ignores_comment_lines_and_finds_code_lines()
    {
        IReadOnlyList<(int Line, string Text)> code = SourceScan.CodeLines(
        [
            "// uses TimeProvider.System in a comment",
            "var clock = TimeProvider.System;",
        ]);

        (int line, string text) = Assert.Single(code, entry => entry.Text.Contains(SystemClockToken, StringComparison.Ordinal));
        Assert.Equal(2, line);
        Assert.Contains("clock", text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_delay_on_a_fake_time_provider_completes_when_the_clock_is_advanced_and_not_before()
    {
        FakeTimeProvider fake = new();
        using CancellationTokenSource source = new();

        Task delay = Task.Delay(TimeSpan.FromSeconds(5), fake, source.Token);

        Assert.False(delay.IsCompleted);
        fake.Advance(TimeSpan.FromSeconds(4));
        Assert.False(delay.IsCompleted);
        fake.Advance(TimeSpan.FromSeconds(1));
        await delay;
        Assert.True(delay.IsCompletedSuccessfully);
    }
}
