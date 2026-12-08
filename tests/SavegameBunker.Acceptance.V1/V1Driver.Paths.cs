using SavegameBunker.Acceptance.Driver;
using SavegameBunker.Services;

namespace SavegameBunker.Acceptance.V1;

public sealed partial class V1Driver
{
    public PathResolution Resolve(string? template, string? baseDir)
    {
        if (PathResolver.TryResolve(template, baseDir, out var path, out _))
        {
            return new PathResolution(true, path, null, null);
        }

        // v1 reports failures as prose only; plan 01-08 adds the failure-kind mapping.
        throw new NotImplementedException("V1Driver.Resolve failure mapping is added by plan 01-08.");
    }

    public string ToTemplate(string absolutePath) => PathResolver.ToTemplate(absolutePath);

    public bool IsSafeId(string id) => IdSlug.IsSafe(id);

    public string DeriveId(string displayName) => IdSlug.Derive(displayName);

    public bool IsSameOrInside(string candidate, string parent) => PathCompare.IsSameOrInside(candidate, parent);
}
