using SavegameBunker.Core.Paths;
using SavegameBunker.Tests.SharedContracts;

namespace SavegameBunker.Core.Tests.Paths;

/// <summary>Runs the shared canonicalizer contract against the portable implementation (CONT-09).</summary>
public sealed class PortablePathCanonicalizerContractTests : PathCanonicalizerContract
{
    protected override IPathCanonicalizer Create() => new PortablePathCanonicalizer();
}
