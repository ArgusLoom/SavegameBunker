namespace SavegameBunker.App.ViewModels;

/// <summary>Which drag payload names a save folder (APP-13, UI-SPEC section 5).</summary>
internal static class DropFolder
{
    /// <summary>True only when <paramref name="paths"/> holds exactly one existing folder.</summary>
    public static bool TrySingleExistingDirectory(string[]? paths, out string directory)
    {
        directory = string.Empty;
        return false;
    }
}
