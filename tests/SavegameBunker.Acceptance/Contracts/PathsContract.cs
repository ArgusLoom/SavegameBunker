namespace SavegameBunker.Acceptance.Contracts;

/// <summary>
/// Path-template behaviours, asserted through the driver only. Each engine runs them through its
/// own concrete subclass.
/// </summary>
public abstract class PathsContract : AcceptanceContract
{
    [Fact]
    [Trait("Behavior", "BHV-PATHS-001")]
    [Trait("Slice", "Paths")]
    public void Forward_and_back_slashes_resolve_identically()
    {
        var driver = CreateDriver();

        var withSlashes = driver.Resolve("%APPDATA%/EldenRing/saves", null);
        var withBackslashes = driver.Resolve(@"%APPDATA%\EldenRing\saves", null);

        Assert.True(withSlashes.Ok);
        Assert.True(withBackslashes.Ok);
        Assert.Equal(withBackslashes.Path, withSlashes.Path);
    }
}
