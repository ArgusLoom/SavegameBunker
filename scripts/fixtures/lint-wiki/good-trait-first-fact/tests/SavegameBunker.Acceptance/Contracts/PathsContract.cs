namespace Fixture;

public abstract class PathsContract
{
    [Trait("Behavior", "BHV-PATHS-001"), Trait("Slice", "Paths"), Fact]
    public void Does_it() { }

    [Trait("Slice", "Fact")]
    public void Helper_that_is_not_a_test() { }
}
