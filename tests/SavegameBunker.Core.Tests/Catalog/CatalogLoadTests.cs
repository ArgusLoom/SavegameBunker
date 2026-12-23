using System.Text;
using SavegameBunker.Core.Catalog;
using SavegameBunker.Core.Outcomes;
using Microsoft.Extensions.Time.Testing;

namespace SavegameBunker.Core.Tests.Catalog;

/// <summary>
/// Catalog load: the missing folder and the time limit (CAT-02), entry lines, and the size limit that
/// must hold before any read (T-03-01).
/// </summary>
public sealed class CatalogLoadTests : IDisposable
{
    private readonly CatalogWorld _world = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public void Dispose() => _world.Dispose();

    [Fact]
    [Trait("Behavior", "BHV-CATALOG-067")]
    public async Task A_command_line_argument_that_is_not_a_path_does_not_throw_and_loads_as_unreadable()
    {
        var engine = _world.Engine();

        var path = engine.Catalog.ResolveCatalogPath(["bad\0path"]);
        var session = await engine.Catalog.OpenAsync(path, Ct);

        Assert.Equal("bad\0path", path);
        Assert.Equal(ErrorCode.CatalogUnreadable, session.Current.Fatal!.Code);
    }

    [Fact]
    [Trait("Behavior", "BHV-CATALOG-054")]
    public async Task A_catalog_in_a_missing_folder_is_unavailable_and_nothing_is_created()
    {
        var folder = _world.Combine("missing");
        var path = Path.Combine(folder, "games.json");

        var session = await _world.Engine().Catalog.OpenAsync(path, Ct);

        Assert.Equal(ErrorCode.CatalogFolderUnavailable, session.Current.Fatal!.Code);
        Assert.False(Directory.Exists(folder));
        Assert.False(File.Exists(path));
    }

    [Fact]
    [Trait("Behavior", "BHV-CATALOG-055")]
    public async Task A_catalog_path_that_does_not_resolve_within_the_time_limit_is_unavailable_without_waiting()
    {
        using var entered = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        var canonicalizer = new ScriptedCanonicalizer((path, _) =>
        {
            entered.Set();
            release.Wait(TimeSpan.FromSeconds(30));
            return path;
        });
        var clock = new FakeTimeProvider();
        try
        {
            var open = _world.Engine(clock: clock, canonicalizer: canonicalizer).Catalog.OpenAsync(_world.CatalogPath, Ct);

            // The resolve runs on the pool: on a busy machine the clock could pass the limit before it had started.
            Assert.True(await Task.Run(() => entered.Wait(TimeSpan.FromSeconds(30), Ct), Ct), "The resolve was never entered.");
            await CatalogWorld.AdvanceUntilCompletedAsync(clock, open, Ct);

            var session = await open;
            Assert.False(release.IsSet, "the load must finish while the resolve is still blocked");
            Assert.Equal(ErrorCode.CatalogFolderUnavailable, session.Current.Fatal!.Code);
            Assert.False(File.Exists(_world.CatalogPath));
        }
        finally
        {
            release.Set();
        }
    }

    [Fact]
    [Trait("Behavior", "BHV-CATALOG-056")]
    public async Task A_damaged_entry_reports_the_line_its_object_starts_on_with_a_bom_and_comments_present()
    {
        const string Text = """
            // first comment
            /* block
               comment */
            {
              "games": [
                { "id": "ok", "displayName": "ok", "saveDirTemplate": "x" },
                { "displayName": "No Id", "saveDirTemplate": "x" }
              ]
            }
            """;
        await File.WriteAllBytesAsync(_world.CatalogPath, [.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes(Text)], Ct);

        var session = await _world.Engine().Catalog.OpenAsync(_world.CatalogPath, Ct);

        var problem = Assert.Single(session.Current.Problems);
        Assert.Equal(CatalogProblemKind.MissingId, problem.Kind);
        Assert.Equal(2, problem.Position);
        Assert.Equal(7, problem.Line);
        Assert.Equal(["ok"], session.Current.Data.Games.Select(g => g.Id).ToArray());
    }

    [Fact]
    [Trait("Behavior", "BHV-CATALOG-057")]
    public async Task A_file_over_the_size_limit_is_malformed_and_untouched()
    {
        var bytes = new byte[CatalogFile.MaxCatalogBytes + 1];
        Array.Fill(bytes, (byte)' ');
        await File.WriteAllBytesAsync(_world.CatalogPath, bytes, Ct);

        var session = await _world.Engine().Catalog.OpenAsync(_world.CatalogPath, Ct);

        Assert.Equal(ErrorCode.CatalogMalformed, session.Current.Fatal!.Code);
        Assert.Equal(bytes, await _world.ReadAsync(Ct));
        Assert.Equal(["games.json"], _world.CatalogFolderFiles());
    }

    [Fact]
    [Trait("Behavior", "BHV-CATALOG-059")]
    public async Task The_size_check_runs_before_the_read_so_a_one_gibibyte_file_is_reported_without_reading_it()
    {
        const long OneGibibyte = 1L << 30;
        await using (var stream = new FileStream(_world.CatalogPath, FileMode.Create, FileAccess.Write))
        {
            stream.SetLength(OneGibibyte);
        }

        // The file cannot be read at all while the block holds: a read would end as CatalogUnreadable.
        // So CatalogMalformed can only come from the size check, which looks at the length and reads
        // nothing. No timing and no allocation count is involved.
        using var exclusive = OperatingSystem.IsWindows()
            ? new FileStream(_world.CatalogPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None)
            : null;
        try
        {
            if (!OperatingSystem.IsWindows())
            {
                File.SetUnixFileMode(_world.CatalogPath, UnixFileMode.None);
                if (CanRead(_world.CatalogPath))
                {
                    Assert.Skip("platform: file-lock a read of this file cannot be blocked for this user (root ignores permission bits)");
                }
            }

            var session = await _world.Engine().Catalog.OpenAsync(_world.CatalogPath, Ct);

            Assert.Equal(ErrorCode.CatalogMalformed, session.Current.Fatal!.Code);
        }
        finally
        {
            if (!OperatingSystem.IsWindows())
            {
                File.SetUnixFileMode(_world.CatalogPath, UnixFileMode.UserRead | UnixFileMode.UserWrite);
            }
        }

        Assert.Equal(OneGibibyte, new FileInfo(_world.CatalogPath).Length);
        Assert.Equal(["games.json"], _world.CatalogFolderFiles());
    }

    private static bool CanRead(string path)
    {
        try
        {
            using var stream = File.OpenRead(path);
            return true;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }
}
