using SavegameBunker.Acceptance.Driver;
using SavegameBunker.Core.Domain;
using SavegameBunker.Core.Outcomes;
using SavegameBunker.Core.Paths;

namespace SavegameBunker.Acceptance.V2;

public sealed partial class V2Driver
{
    public PathResolution Resolve(string? pathTemplate, string? baseDir)
    {
        var result = _engine.Paths.Resolve(pathTemplate, baseDir);
        if (result.IsSuccess)
        {
            return new PathResolution(true, result.Value, null, null);
        }

        var error = result.Error!;
        return new PathResolution(false, null, ToPathFailureKind(error.Code), error.Arguments.Count > 0 ? error.Arguments[0] : null);
    }

    private static PathFailureKind ToPathFailureKind(ErrorCode code) => code switch
    {
        ErrorCode.PathEmpty => PathFailureKind.Empty,
        ErrorCode.PathUnresolvedVariable => PathFailureKind.UnresolvedVariable,
        ErrorCode.PathNotAbsolute => PathFailureKind.NotAbsolute,
        ErrorCode.PathUnusable => PathFailureKind.Unusable,
        _ => throw new InvalidOperationException($"Resolve returned an error code outside the path set: {code}."),
    };

    public string ToTemplate(string absolutePath) => _engine.Paths.ToTemplate(absolutePath);

    public bool IsSafeId(string id) => GameId.IsValid(id);

    public string DeriveId(string displayName) => GameId.Derive(displayName);

    public bool IsSameOrInside(string candidate, string parent) => WindowsPathComparer.IsSameOrInside(candidate, parent);
}
