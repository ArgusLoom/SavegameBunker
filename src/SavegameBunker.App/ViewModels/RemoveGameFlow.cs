using CommunityToolkit.Mvvm.Input;
using SavegameBunker.Core.Catalog;
using SavegameBunker.Core.Domain;

namespace SavegameBunker.App.ViewModels;

/// <summary>Remove from list.</summary>
internal sealed class RemoveGameFlow
{
    public RemoveGameFlow(ShellContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        Command = context.Gate.MakeStart<RowViewModel>(_ => { }, row => context.Catalog() is { Fatal: null } && row is not null);
    }

    public RelayCommand<object> Command { get; }

#pragma warning disable CA1822 // Stub of the red phase.
    public Task RunAsync(CatalogLoad catalog, GameId game, string name, CancellationToken cancellationToken) => Task.CompletedTask;
#pragma warning restore CA1822
}
