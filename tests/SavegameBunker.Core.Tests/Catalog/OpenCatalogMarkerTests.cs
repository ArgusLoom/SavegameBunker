namespace SavegameBunker.Core.Tests.Catalog;

/// <summary>
/// The open-catalog marker (CAT-06): the file a running copy leaves so a second copy can name the games
/// list in its notice. It is a convenience, so every unreadable shape reads as "no marker".
/// </summary>
public sealed class OpenCatalogMarkerTests : IDisposable
{
    private readonly CatalogWorld _world = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public void Dispose() => _world.Dispose();

    private string MarkerPath => Path.Combine(_world.Locations.LocalDataRoot, "open-catalog.txt");

    [Fact]
    [Trait("Behavior", "BHV-INSTANCE-006")]
    public async Task The_marker_round_trips_and_an_absent_oversized_or_multi_line_marker_reads_as_null()
    {
        var catalog = _world.Engine().Catalog;
        Assert.Null(catalog.ReadOpenCatalogMarker());

        var recorded = await catalog.RecordOpenCatalogAsync(_world.CatalogPath, Ct);

        Assert.True(recorded.IsSuccess);
        Assert.Equal(_world.CatalogPath, catalog.ReadOpenCatalogMarker());
        Assert.Equal(["open-catalog.txt"], Directory.EnumerateFiles(_world.Locations.LocalDataRoot).Select(Path.GetFileName).ToArray());

        // A second record replaces the first.
        var other = _world.Combine("other", "retro.json");
        Assert.True((await catalog.RecordOpenCatalogAsync(other, Ct)).IsSuccess);
        Assert.Equal(other, catalog.ReadOpenCatalogMarker());

        await File.WriteAllTextAsync(MarkerPath, new string('x', 5000), Ct);
        Assert.Null(catalog.ReadOpenCatalogMarker());

        await File.WriteAllTextAsync(MarkerPath, "first line\nsecond line", Ct);
        Assert.Null(catalog.ReadOpenCatalogMarker());

        await File.WriteAllTextAsync(MarkerPath, string.Empty, Ct);
        Assert.Null(catalog.ReadOpenCatalogMarker());
    }

    [Fact]
    [Trait("Behavior", "BHV-INSTANCE-007")]
    public async Task Clearing_the_marker_makes_it_read_as_null_and_clearing_an_absent_one_does_not_throw()
    {
        var catalog = _world.Engine().Catalog;
        await catalog.ClearOpenCatalogMarkerAsync(Ct);

        Assert.True((await catalog.RecordOpenCatalogAsync(_world.CatalogPath, Ct)).IsSuccess);
        Assert.NotNull(catalog.ReadOpenCatalogMarker());

        await catalog.ClearOpenCatalogMarkerAsync(Ct);

        Assert.Null(catalog.ReadOpenCatalogMarker());
        Assert.False(File.Exists(MarkerPath));
    }
}
