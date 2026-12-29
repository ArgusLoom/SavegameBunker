using System.Collections.ObjectModel;
using System.Globalization;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using SavegameBunker.App.Properties;
using SavegameBunker.Core.Backup;
using SavegameBunker.Core.Domain;
using SavegameBunker.Core.Layout;
using SavegameBunker.Core.Operations;
using SavegameBunker.Core.Outcomes;
using SavegameBunker.Core.Restore;

namespace SavegameBunker.App.ViewModels;

/// <summary>One group header of the list: which group, its words, how many rows it holds right now, and whether it is folded.</summary>
/// <param name="Group">The group.</param>
/// <param name="Name">The header text.</param>
/// <param name="Count">The rows of the group that the search lets through.</param>
/// <param name="IsCollapsed">The fold state, kept for the session (UI-SPEC section 5).</param>
internal sealed record GroupSummary(GameGroup Group, string Name, int Count, bool IsCollapsed);

/// <summary>
/// The games of the loaded catalog: grouped, ordered, filtered and selected here, in one collection that is
/// changed in place and never replaced (APP-02). The queue bridge is the only caller of <see cref="Complete"/>
/// and the activity setters, so row state follows the queue and nothing else (APP-01).
/// </summary>
/// <remarks>
/// <see cref="Rows"/> holds the rows the search lets through, already in display order: group, then (inside
/// "Needs you") urgency, then name by the culture's rule, then id, so the order never depends on the order the
/// sweep results arrive in. A view groups on <see cref="RowViewModel.Group"/> and adds no sort and no filter. A
/// status change that moves a row is one <c>Move</c>; the collection raises no <c>Reset</c> after its first fill.
/// The selection is a <see cref="GameId"/>, so it survives a search, a reload and a move to another group (APP-12).
/// </remarks>
internal sealed class RowListViewModel : ObservableObject
{
    private readonly TimeProvider _clock;
    private readonly List<RowViewModel> _all = [];
    private readonly Dictionary<GameId, RowViewModel> _byId = [];
    private readonly Dictionary<GameId, LayoutVerdict> _layout = [];
    private readonly HashSet<GameGroup> _collapsed = [];
    private BackupRootPresence _root;
    private readonly HashSet<GameId> _restoreLocked = [];
    private readonly Dictionary<GameId, StoredArchive> _restoring = [];
    private readonly HashSet<GameId> _bulkIds = [];
    private readonly HashSet<GameId> _bulkDone = [];
    private bool _bulkStarted;
    private GameId? _activeGame;
    private GameId? _selectedGameId;
    private string _searchText = string.Empty;
    private bool _filled;
    private IReadOnlyList<GroupSummary> _groups = [];

    /// <summary>Creates an empty list; <paramref name="clock"/> words the times.</summary>
    public RowListViewModel(TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        _clock = clock;
    }

    /// <summary>Raised once when the selected game moved to another group, so the view scrolls it into view (UI-SPEC section 12.1).</summary>
    public event EventHandler<GameId>? BringIntoViewRequested;

    /// <summary>Raised after a status was applied to the row of a game, for whoever derives a command's or a pane's state from it.</summary>
    public event EventHandler<GameId>? StateApplied;

    /// <summary>The visible rows in display order. The one collection the list binds to for the whole run.</summary>
    public ObservableCollection<RowViewModel> Rows { get; } = [];

    /// <summary>The group headers over <see cref="Rows"/>; a group without a visible row is absent.</summary>
    public IReadOnlyList<GroupSummary> Groups
    {
        get => _groups;
        private set => SetProperty(ref _groups, value);
    }

    /// <summary>The text of the search box; setting it filters the list at once, across every group.</summary>
    public string SearchText
    {
        get => _searchText;
        set
        {
            string text = value ?? string.Empty;
            if (SetProperty(ref _searchText, text))
            {
                ApplyFilter();
            }
        }
    }

    /// <summary>The search box's placeholder: "Search n games", or "Search 1 game".</summary>
    public string SearchPlaceholder => _all.Count == 1
        ? Strings.List_SearchPlaceholder_One
        : string.Format(CultureInfo.CurrentCulture, CompositeFormat.Parse(Strings.List_SearchPlaceholder), _all.Count);

    /// <summary>True when a search is typed, games exist, and none of them matches (the no-match state of UI-SPEC section 5).</summary>
    public bool HasNoMatch => _searchText.Length > 0 && _all.Count > 0 && Rows.Count == 0;

    /// <summary>How many games the catalog has, matching the search or not.</summary>
    public int TotalCount => _all.Count;

    /// <summary>The focused game, or null. The selection is the id, so a reload keeps it.</summary>
    public GameId? SelectedGameId
    {
        get => _selectedGameId;
        private set
        {
            if (SetProperty(ref _selectedGameId, value))
            {
                OnPropertyChanged(nameof(SelectedRow));
                OnPropertyChanged(nameof(SelectedIds));
                OnPropertyChanged(nameof(IsMultiSelect));
            }
        }
    }

    /// <summary>The row of <see cref="SelectedGameId"/> when it is visible; the list's selection binds here.</summary>
    public RowViewModel? SelectedRow
    {
        get => _selectedGameId is { } id && _byId.TryGetValue(id, out RowViewModel? row) && Rows.Contains(row) ? row : null;
        set => SelectedGameId = value?.Id;
    }

    /// <summary>
    /// Every selected game: the ticked ones, hidden or not, in list order, else the focused one. A ticked game that a
    /// search hides stays part of the selection (BHV-UI-010).
    /// </summary>
    public IReadOnlyList<GameId> SelectedIds
    {
        get
        {
            GameId[] ticked = [.. _all.Where(row => row.IsChecked).OrderBy(row => row, Comparer<RowViewModel>.Create(Compare)).Select(row => row.Id)];
            return ticked.Length > 0 ? ticked : _selectedGameId is { } id ? [id] : [];
        }
    }

    /// <summary>True when two or more games are selected: the detail pane shows the multi view.</summary>
    public bool IsMultiSelect => SelectedIds.Count >= 2;

    /// <summary>Every row, visible or not, in no particular order.</summary>
    internal IReadOnlyList<RowViewModel> AllRows => _all;

    /// <summary>Every row, visible or not, in the order the list shows them: group, urgency, name, id. A bulk run takes its games in this order.</summary>
    internal IReadOnlyList<RowViewModel> InListOrder => [.. _all.Order(Comparer<RowViewModel>.Create(Compare))];

    /// <summary>True while the last probe found the backup folder; false before the first probe and without one (UI-SPEC section 12.2).</summary>
    internal bool BackupFolderReachable => _root == BackupRootPresence.Available;

    /// <summary>True while an interrupted restore of <paramref name="game"/> is still open (R-01).</summary>
    internal bool IsRestoreLocked(GameId game) => _restoreLocked.Contains(game);

    /// <summary>
    /// Locks or unlocks Restore for a game whose interrupted restore is open or ended. The set lives here and not on the rows, so a row
    /// made by a later reload reads it too. Only the bridge calls it; a lock ends with the process or with a recovery that ended it (07-10).
    /// </summary>
    internal void SetRestoreLocked(GameId game, bool locked)
    {
        ArgumentNullException.ThrowIfNull(game);
        if (locked ? !_restoreLocked.Add(game) : !_restoreLocked.Remove(game))
        {
            return;
        }

        if (_byId.TryGetValue(game, out RowViewModel? row))
        {
            row.SetRestoreLocked(locked);
            StateApplied?.Invoke(this, game);
        }
    }

    /// <summary>
    /// Says which archive the next restore outcome of <paramref name="game"/> belongs to: the outcome itself does not carry it. The
    /// restore flow posts this before the queue delivers the outcome, so the order of the posts is the order of the facts.
    /// </summary>
    internal void BeginRestore(GameId game, StoredArchive archive)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(archive);
        _restoring[game] = archive;
    }

    /// <summary>The archive a restore of <paramref name="game"/> is working from, or null when none runs; the close question names its date.</summary>
    internal StoredArchive? RestoringArchive(GameId game) => _restoring.GetValueOrDefault(game);

    /// <summary>The row of <paramref name="game"/>, visible or not, or null.</summary>
    internal RowViewModel? Find(GameId game) => _byId.GetValueOrDefault(game);

    /// <summary>
    /// Brings the list in line with a loaded catalog without replacing anything: a row of a game that is still there keeps
    /// its instance and state, a removed game goes (its selection passes to the next game of its group, else the previous
    /// one), a renamed game is renamed in place and a new game starts as Checking. The first fill selects
    /// <paramref name="savedGame"/>, else the first game in "Needs you", else the first game.
    /// </summary>
    /// <param name="games">The games with the newest backup the load saw for each.</param>
    /// <param name="layout">The layout verdict per game, or null for none.</param>
    /// <param name="savedGame">The game selected when the app last closed, or null.</param>
    internal void Load(
        IEnumerable<(GameId Id, string Name, DateTime? NewestBackupAt)> games,
        IReadOnlyList<GameLayout>? layout = null,
        GameId? savedGame = null)
    {
        ArgumentNullException.ThrowIfNull(games);
        (GameId Id, string Name, DateTime? NewestBackupAt)[] incoming = [.. games];

        _layout.Clear();
        foreach (GameLayout entry in layout ?? [])
        {
            _layout[entry.Id] = entry.Verdict;
        }

        HashSet<GameId> keep = [.. incoming.Select(game => game.Id)];
        foreach (RowViewModel gone in _all.Where(row => !keep.Contains(row.Id)).ToList())
        {
            Remove(gone);
        }

        DateTime now = _clock.GetLocalNow().DateTime;
        foreach ((GameId id, string name, DateTime? newest) in incoming)
        {
            if (_byId.TryGetValue(id, out RowViewModel? row))
            {
                if (row.Name != name)
                {
                    row.Rename(name);
                    Place(row);
                }

                row.SeedBackup(newest);
            }
            else
            {
                row = new RowViewModel(id, name);
                row.SetRestoreLocked(_restoreLocked.Contains(id));
                row.SeedBackup(newest);
                row.Refresh(now, CultureInfo.CurrentCulture);
                _all.Add(row);
                _byId[id] = row;
                Place(row);
            }
        }

        if (!_filled)
        {
            SelectedGameId = savedGame is { } saved && _byId.ContainsKey(saved) && Rows.Any(row => row.Id == saved)
                ? saved
                : (Rows.FirstOrDefault(row => row.Group == GameGroup.NeedsYou) ?? Rows.FirstOrDefault())?.Id;
        }

        _filled |= _all.Count > 0;

        // A list that was read again can rename the focused game out of the search.
        DropHiddenSelection();
        OnPropertyChanged(nameof(SearchPlaceholder));
        OnPropertyChanged(nameof(TotalCount));
        RebuildGroups();
    }

    /// <summary>
    /// Takes every game out, before another games list is shown: a game of the same id there is another game, so nothing the session
    /// knew of this one may stay on its row. The locks of interrupted restores stay, as in <see cref="Load"/>.
    /// </summary>
    internal void Clear()
    {
        SelectedGameId = null;
        foreach (RowViewModel row in _all.ToList())
        {
            Remove(row);
        }

        _filled = false;
        RebuildGroups();
    }

    /// <summary>
    /// Applies the outcome of one game's operation. A status check sets the row's state; a backup that wrote or reused an
    /// archive sets the row's newest backup (its own check follows as a second completion); every other outcome, and a
    /// game that is not listed, leaves the list as it was. The outcome of a recovery changes the lock of Restore for its game and nothing
    /// else, and it does so for a game with no row too: the set keeps the id for a list loaded later in this session.
    /// </summary>
    internal void Complete(GameId game, GameOutcome outcome)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(outcome);
        if (outcome is RecoveryOutcome recovery)
        {
            SetRestoreLocked(game, recovery is not RecoveryCompleted);
            return;
        }

        if (!_byId.TryGetValue(game, out RowViewModel? row))
        {
            return;
        }

        switch (outcome)
        {
            case StatusChecked checkedStatus:
                ApplyStatus(row, checkedStatus.Report);
                break;
            case EnsureBackupResult backup:
                EndBulkGame(game, backup);
                DateTime? takenAt = backup.Match<DateTime?>(
                    created: result => result.Archive.Name.TakenAt,
                    reused: result => result.Archive.Name.TakenAt,
                    partialBackup: result => result.Archive.Name.TakenAt,
                    nothingToProtect: _ => null,
                    failed: _ => null,
                    cancelled: _ => null);
                if (takenAt is { } at)
                {
                    row.SetNewestBackup(at);

                    // A newer backup of the game ends what the session knew of the restore: the saves no longer equal its backup.
                    row.SetRestored(null);
                }

                break;
            case RestoreOutcome restore:
                CompleteRestore(row, restore);
                break;
            default:
                break;
        }
    }

    // The facts of a restore that ended: the backup the saves equal, the folders it left, and the lock of an interrupted one. A declined
    // question and a stop leave the row as it was. The check that follows reports the state; the words come from these facts (D-04, D-06).
    private void CompleteRestore(RowViewModel row, RestoreOutcome outcome)
    {
        _restoring.Remove(row.Id, out StoredArchive? archive);
        bool changed = outcome.Match(
            restored: restored =>
            {
                if (archive is not null)
                {
                    row.SetRestored(new RestoreSession(archive.TakenAt, _clock.GetLocalNow().DateTime, restored.SafetyCopy?.FullPath));
                }

                List<LeftoverNotice> leftovers = [];
                if (restored.LeftoverPath is { } left)
                {
                    leftovers.Add(new LeftoverNotice(left, FromThisRestore: true));
                }

                leftovers.AddRange(restored.FoundLeftovers
                    .Where(found => !leftovers.Any(known => SamePath(known.Path, found.Path)))
                    .Select(found => new LeftoverNotice(found.Path, FromThisRestore: false)));
                row.SetLeftovers(leftovers);
                return true;
            },
            declined: _ => false,
            stopped: _ => false,
            failed: failed => LockIf(row.Id, failed.RecoveryPending),
            cancelled: cancelled => LockIf(row.Id, cancelled.RecoveryPending));
        if (changed)
        {
            StateApplied?.Invoke(this, row.Id);
        }
    }

    /// <summary>Takes the folders earlier restores left behind for a game; the detail pane shows one warning for each. A game with no row shows nothing.</summary>
    internal void SetLeftovers(GameId game, IReadOnlyList<LeftoverNotice> leftovers)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(leftovers);
        if (_byId.TryGetValue(game, out RowViewModel? row))
        {
            row.SetLeftovers(leftovers);
            StateApplied?.Invoke(this, game);
        }
    }

    // An outcome that left its journal open locks Restore of the game; the lock raises the row's own change.
    private bool LockIf(GameId game, bool pending)
    {
        if (pending)
        {
            SetRestoreLocked(game, true);
        }

        return false;
    }

    private static bool SamePath(string left, string right) =>
        string.Equals(left.Replace('/', '\\'), right.Replace('/', '\\'), StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Takes what the backup root is like. A change words every checked row again, because the root decides between
    /// "backed up" and "can't check" (UI-SPEC section 3, PA-14). A report that found no backup folder says nothing once there
    /// is one, so its row waits for the check that the sweep makes after such a change.
    /// </summary>
    internal void SetRoot(BackupRootPresence root)
    {
        if (root == _root)
        {
            return;
        }

        _root = root;
        foreach (RowViewModel row in _all.Where(row => row.Report is not null).ToList())
        {
            if (root == BackupRootPresence.Available && row.Report!.Verdict.Kind == StatusVerdictKind.BackupFolderNotAvailable)
            {
                row.ForgetStatus(_clock.GetLocalNow().DateTime, CultureInfo.CurrentCulture);
                StateApplied?.Invoke(this, row.Id);
            }
            else
            {
                ApplyStatus(row, row.Report!);
            }
        }
    }

    /// <summary>
    /// Follows the queue: the game of a running backup or restore shows its activity, and the row goes back to its state
    /// when the operation ends or moves to another game. Only the bridge calls it.
    /// </summary>
    internal void ApplyOperation(OperationState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (state.Phase != QueuePhase.Idle && state.Kind == OperationKind.BulkBackup && _bulkIds.Count > 0)
        {
            ApplyBulk(state.CurrentGame);
            return;
        }

        EndBulk();
        // A restore that waits for the answer to its question has changed nothing yet, so its row does not say "Restoring" (UI-SPEC section 3).
        GameId? running = state.Phase is not (QueuePhase.Idle or QueuePhase.AwaitingConfirmation) && state.Kind is OperationKind.Backup or OperationKind.Restore or OperationKind.BulkRestore ? state.CurrentGame : null;
        if (running == _activeGame)
        {
            return;
        }

        if (_activeGame is { } previous)
        {
            SetActivity(previous, RowActivity.None, null);
        }

        _activeGame = running;
        if (running is { } game)
        {
            SetActivity(game, state.Kind is OperationKind.Restore or OperationKind.BulkRestore ? RowActivity.Restoring : RowActivity.Running, null);
        }
    }

    /// <summary>
    /// Names the games of the bulk backup that starts next, so each row can wait its turn once the run begins. An empty list forgets
    /// a run that did not start. Only the shell calls it, before it starts the operation.
    /// </summary>
    internal void ExpectBulk(IReadOnlyCollection<GameId> games)
    {
        ArgumentNullException.ThrowIfNull(games);
        _bulkIds.Clear();
        _bulkDone.Clear();
        _bulkStarted = false;
        _bulkIds.UnionWith(games);
    }

    // The running game shows its activity, the games to come say Waiting, and a game that finished keeps what its own completion set.
    private void ApplyBulk(GameId? current)
    {
        _bulkStarted = true;
        foreach (GameId id in _bulkIds.Where(id => !_bulkDone.Contains(id)))
        {
            RowActivity wanted = id == current ? RowActivity.Running : RowActivity.Waiting;
            if (_byId.TryGetValue(id, out RowViewModel? row) && row.Activity != wanted)
            {
                SetActivity(id, wanted, null);
            }
        }

        _activeGame = current;
    }

    // A game that was backed up shows its state again; one that was found unchanged says so until the run ends.
    private void EndBulkGame(GameId game, EnsureBackupResult result)
    {
        if (!_bulkStarted || !_bulkIds.Contains(game))
        {
            return;
        }

        _bulkDone.Add(game);
        bool unchanged = result.Match(
            created: _ => false,
            reused: _ => true,
            partialBackup: _ => false,
            nothingToProtect: _ => true,
            failed: _ => false,
            cancelled: _ => false);
        SetActivity(game, unchanged ? RowActivity.NoChanges : RowActivity.None, null);
    }

    // The run is over (or another operation runs): every row it still marks goes back to its state.
    private void EndBulk()
    {
        if (!_bulkStarted)
        {
            return;
        }

        GameId[] marked = [.. _bulkIds.Where(id => _byId.TryGetValue(id, out RowViewModel? row) && row.Activity != RowActivity.None)];
        foreach (GameId id in marked)
        {
            SetActivity(id, RowActivity.None, null);
        }

        _bulkIds.Clear();
        _bulkDone.Clear();
        _bulkStarted = false;
        _activeGame = null;

        // Whoever counts the games that are not busy, such as the caption of several selected games, counts again.
        foreach (GameId id in marked)
        {
            StateApplied?.Invoke(this, id);
        }
    }

    /// <summary>Shows the percent of the running backup on its row; nothing changes when no backup runs.</summary>
    internal void SetPercent(int? percent)
    {
        if (_activeGame is { } game && _byId.TryGetValue(game, out RowViewModel? row) && row.Activity == RowActivity.Running)
        {
            SetActivity(game, RowActivity.Running, percent);
        }
    }

    /// <summary>Sets what a game's row shows over its state while something runs, or <see cref="RowActivity.None"/> to end it.</summary>
    internal void SetActivity(GameId game, RowActivity activity, int? percent)
    {
        ArgumentNullException.ThrowIfNull(game);
        if (_byId.TryGetValue(game, out RowViewModel? row))
        {
            row.SetActivity(activity, percent, _clock.GetLocalNow().DateTime, CultureInfo.CurrentCulture);
        }
    }

    /// <summary>Words every row again for the clock's now, so relative times move on without a new check (UI-SPEC section 12.3).</summary>
    internal void RefreshTimes()
    {
        DateTime now = _clock.GetLocalNow().DateTime;
        foreach (RowViewModel row in _all)
        {
            row.Refresh(now, CultureInfo.CurrentCulture);
        }
    }

    /// <summary>Folds or unfolds a group; the state is kept for the session and a search does not change it.</summary>
    internal void SetCollapsed(GameGroup group, bool collapsed)
    {
        if (collapsed ? _collapsed.Add(group) : _collapsed.Remove(group))
        {
            RebuildGroups();
        }
    }

    /// <summary>
    /// Sets the selection from the view: with two or more games they are ticked (visible rows only; a hidden ticked game
    /// keeps its tick), with one or none every tick ends. <paramref name="focused"/> is the game the detail pane follows.
    /// </summary>
    /// <param name="ids">The selected games of the view.</param>
    /// <param name="focused">The game the detail pane follows.</param>
    /// <param name="extend">True for a Ctrl or Shift gesture, which adds to the ticked games that a search hides.</param>
    internal void SetSelection(IReadOnlyCollection<GameId> ids, GameId? focused, bool extend = false)
    {
        ArgumentNullException.ThrowIfNull(ids);
        int hidden = extend ? _all.Count(row => row.IsChecked && !Matches(row)) : 0;
        bool multi = ids.Count + hidden >= 2;
        foreach (RowViewModel row in _all)
        {
            if (Matches(row))
            {
                row.SetChecked(multi && ids.Contains(row.Id));
            }
            else if (!multi || (!extend && ids.Count < 2))
            {
                row.SetChecked(false);
            }
        }

        SelectedGameId = focused ?? (ids.Count == 1 ? ids.First() : null);
        NotifySelection();
    }

    /// <summary>A plain click: ends the multi-select and selects <paramref name="game"/> alone.</summary>
    internal void SelectOnly(GameId game)
    {
        ArgumentNullException.ThrowIfNull(game);
        foreach (RowViewModel row in _all)
        {
            row.SetChecked(false);
        }

        SelectedGameId = game;
        NotifySelection();
    }

    /// <summary>Esc: unticks every game, hidden ones too, and keeps the focused game.</summary>
    internal void EndMultiSelect()
    {
        foreach (RowViewModel row in _all)
        {
            row.SetChecked(false);
        }

        NotifySelection();
    }

    private void NotifySelection()
    {
        OnPropertyChanged(nameof(SelectedIds));
        OnPropertyChanged(nameof(IsMultiSelect));
    }

    private void ApplyStatus(RowViewModel row, StatusReport report)
    {
        // The row's remembered backup time stands in only where the report knows none (a backup folder out of reach).
        DateTime? lastKnown = report.Verdict.NewestTakenAt is null ? row.NewestBackupAt : null;
        GameState state = GameState.From(report, _layout.GetValueOrDefault(row.Id), _root, lastKnown);
        GameGroup before = row.Group;
        row.Apply(state, report, _clock.GetLocalNow().DateTime, CultureInfo.CurrentCulture);
        Place(row);
        RebuildGroups();
        if (row.Group != before && row.Id == _selectedGameId)
        {
            BringIntoViewRequested?.Invoke(this, row.Id);
        }

        StateApplied?.Invoke(this, row.Id);
    }

    // The row after a change of its sort key or its match: inserted, moved or taken out, always in place.
    private void Place(RowViewModel row)
    {
        if (!Matches(row))
        {
            Rows.Remove(row);
            return;
        }

        int target = 0;
        foreach (RowViewModel other in Rows)
        {
            if (other != row && Compare(other, row) < 0)
            {
                target++;
            }
        }

        int current = Rows.IndexOf(row);
        if (current < 0)
        {
            Rows.Insert(target, row);
        }
        else if (current != target)
        {
            Rows.Move(current, target);
        }
    }

    private void Remove(RowViewModel row)
    {
        GameId? successor = _selectedGameId == row.Id ? SuccessorOf(row) : null;
        bool wasSelected = _selectedGameId == row.Id;
        bool wasTicked = row.IsChecked;
        _all.Remove(row);
        _byId.Remove(row.Id);
        Rows.Remove(row);
        if (wasSelected)
        {
            SelectedGameId = successor;
        }

        if (wasTicked)
        {
            // A multi-select is two games or more: one tick alone ends, and the selection is the focused game again.
            if (_all.Count(other => other.IsChecked) < 2)
            {
                _all.ForEach(other => other.SetChecked(false));
            }

            NotifySelection();
        }
    }

    // The next game of the same group in display order, else the previous one, else nobody (UI-SPEC section 12.1).
    private GameId? SuccessorOf(RowViewModel row)
    {
        int index = Rows.IndexOf(row);
        if (index < 0)
        {
            return null;
        }

        if (index + 1 < Rows.Count && Rows[index + 1].Group == row.Group)
        {
            return Rows[index + 1].Id;
        }

        return index > 0 && Rows[index - 1].Group == row.Group ? Rows[index - 1].Id : null;
    }

    private void ApplyFilter()
    {
        foreach (RowViewModel row in _all)
        {
            Place(row);
        }

        DropHiddenSelection();
        RebuildGroups();
    }

    // A game the search hides is not focused any more, so clearing the search does not bring it back as the target of a shortcut
    // (UI-SPEC section 12.1, D-04).
    private void DropHiddenSelection()
    {
        if (_selectedGameId is { } selected && !Rows.Any(row => row.Id == selected))
        {
            SelectedGameId = null;
        }
    }

    private bool Matches(RowViewModel row) =>
        _searchText.Length == 0 || row.Name.Contains(_searchText, StringComparison.CurrentCultureIgnoreCase);

    // Group, then urgency inside "Needs you", then the name by the culture's rule, then the id: a total order.
    private static int Compare(RowViewModel left, RowViewModel right)
    {
        int byGroup = left.Group.CompareTo(right.Group);
        if (byGroup != 0)
        {
            return byGroup;
        }

        if (left.Group == GameGroup.NeedsYou)
        {
            int byUrgency = left.Urgency.CompareTo(right.Urgency);
            if (byUrgency != 0)
            {
                return byUrgency;
            }
        }

        int byName = StringComparer.CurrentCultureIgnoreCase.Compare(left.Name, right.Name);
        return byName != 0 ? byName : string.CompareOrdinal(left.Id.Value, right.Id.Value);
    }

    private void RebuildGroups()
    {
        GroupSummary[] groups =
        [
            .. Rows
                .GroupBy(row => row.Group)
                .OrderBy(group => group.Key)
                .Select(group => new GroupSummary(group.Key, GroupName(group.Key), group.Count(), _collapsed.Contains(group.Key))),
        ];
        if (!groups.SequenceEqual(_groups))
        {
            Groups = groups;
        }

        foreach (RowViewModel row in Rows)
        {
            row.SetCollapsed(_collapsed.Contains(row.Group));
        }

        OnPropertyChanged(nameof(HasNoMatch));
    }

    private static string GroupName(GameGroup group) => group switch
    {
        GameGroup.NeedsYou => Strings.Group_NeedsYou,
        GameGroup.CantCheck => Strings.Group_CantCheck,
        GameGroup.NoSaveData => Strings.Group_NoSaveData,
        GameGroup.BackedUp => Strings.Group_BackedUp,
        _ => throw new ArgumentOutOfRangeException(nameof(group), group, "A group without a name."),
    };
}
