using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using SavegameBunker.Core.Backup;
using SavegameBunker.Core.Domain;
using SavegameBunker.Core.Outcomes;

namespace SavegameBunker.App.ViewModels;

/// <summary>
/// The games of the loaded catalog, in one collection that is never replaced, and the selection by
/// <see cref="GameId"/>. The queue bridge is the only caller of <see cref="Complete"/>, so row state
/// follows the queue and nothing else (APP-01).
/// </summary>
internal sealed class RowListViewModel : ObservableObject
{
    private readonly TimeProvider _clock;
    private GameId? _selectedGameId;

    /// <summary>Creates an empty list; <paramref name="clock"/> words the last-backup time.</summary>
    public RowListViewModel(TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        _clock = clock;
    }

    /// <summary>The rows. The one collection the list binds to for the whole run.</summary>
    public ObservableCollection<RowViewModel> Rows { get; } = [];

    /// <summary>The selected game, or null. The selection is the id, so a reload keeps it.</summary>
    public GameId? SelectedGameId
    {
        get => _selectedGameId;
        private set
        {
            if (SetProperty(ref _selectedGameId, value))
            {
                OnPropertyChanged(nameof(SelectedRow));
            }
        }
    }

    /// <summary>The row of <see cref="SelectedGameId"/>; the list's selection binds here.</summary>
    public RowViewModel? SelectedRow
    {
        get => _selectedGameId is { } id ? Rows.FirstOrDefault(row => row.Id == id) : null;
        set => SelectedGameId = value?.Id;
    }

    /// <summary>Fills the list from a loaded catalog, keeping the selection when its game is still there.</summary>
    internal void Load(IEnumerable<(GameId Id, string Name, DateTime? NewestBackupAt)> games)
    {
        ArgumentNullException.ThrowIfNull(games);
        GameId? keep = _selectedGameId;
        DateTime now = _clock.GetLocalNow().DateTime;
        Rows.Clear();
        foreach ((GameId id, string name, DateTime? newest) in games)
        {
            var row = new RowViewModel(id, name);
            row.SetLastBackup(newest, now);
            Rows.Add(row);
        }

        SelectedGameId = keep is not null && Rows.Any(row => row.Id == keep) ? keep : null;
    }

    /// <summary>
    /// Applies the outcome of one game's operation. A backup that wrote or reused an archive sets the
    /// row's last backup to that archive's time; every other outcome leaves the row as it was.
    /// </summary>
    internal void Complete(GameId game, GameOutcome outcome)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(outcome);
        RowViewModel? row = Rows.FirstOrDefault(candidate => candidate.Id == game);
        if (row is null || outcome is not EnsureBackupResult backup)
        {
            return;
        }

        DateTime? takenAt = backup.Match<DateTime?>(
            created: result => result.Archive.Name.TakenAt,
            reused: result => result.Archive.Name.TakenAt,
            partialBackup: result => result.Archive.Name.TakenAt,
            nothingToProtect: _ => null,
            failed: _ => null,
            cancelled: _ => null);
        if (takenAt is not null)
        {
            row.SetLastBackup(takenAt, _clock.GetLocalNow().DateTime);
        }
    }
}
