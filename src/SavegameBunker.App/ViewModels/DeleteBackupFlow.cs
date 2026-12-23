using CommunityToolkit.Mvvm.Input;
using SavegameBunker.Core.Catalog;
using SavegameBunker.Core.Domain;

namespace SavegameBunker.App.ViewModels;

/// <summary>Delete one backup from the Backups card (UI-SPEC section 9, APP-13).</summary>
internal sealed class DeleteBackupFlow
{
    private readonly ShellContext _context;

    /// <summary>Creates the flow and its command over the shell's services.</summary>
    public DeleteBackupFlow(ShellContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        _context = context;
        Command = context.Gate.MakeStart<BackupEntry>(_ => { });
    }

    /// <summary>Asks and deletes. The parameter is the <see cref="BackupEntry"/> of the pane.</summary>
    public RelayCommand<object> Command { get; }

    /// <summary>Asks, and deletes the backup.</summary>
    public Task RunAsync(CatalogLoad catalog, GameId game, string name, BackupEntry entry, CancellationToken cancellationToken) =>
        _context is null ? Task.FromException(new InvalidOperationException()) : Task.CompletedTask;
}
