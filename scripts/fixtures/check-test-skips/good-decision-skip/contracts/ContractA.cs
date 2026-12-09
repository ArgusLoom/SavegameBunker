namespace Fixture;

public abstract class ContractA
{
    [Fact]
    [Trait("Decision", "OD15")]
    [Trait("Decision", "OD13")]
    public void Subject() { }
}
