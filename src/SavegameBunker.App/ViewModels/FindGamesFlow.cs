using CommunityToolkit.Mvvm.Input;
using SavegameBunker.Core.Catalog;

namespace SavegameBunker.App.ViewModels;

/// <summary>Find games on this PC (stub).</summary>
internal sealed class FindGamesFlow
{
    public FindGamesFlow(ShellContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        Command = context.Gate.MakeStart(() => { }, () => false);
    }

    public RelayCommand Command { get; }

    public Task RunAsync(CatalogLoad catalog, CancellationToken cancellationToken) => Command.CanExecute(null) ? Task.FromCanceled(cancellationToken) : Task.CompletedTask;
}
