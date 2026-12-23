namespace SavegameBunker.App.ViewModels;

/// <summary>One found game (stub).</summary>
internal sealed class FindGamesHit
{
    public bool IsTicked { get; set; }

    public string Name { get; } = string.Empty;

    public string? PlayedText { get; }

    public string SizeText { get; } = string.Empty;

    public string Path { get; } = string.Empty;
}

/// <summary>The content of the results dialog (stub).</summary>
internal sealed class FindGamesViewModel
{
    public IReadOnlyList<FindGamesHit> Hits { get; } = [];

    public DialogButtonState AddState { get; } = new();
}
