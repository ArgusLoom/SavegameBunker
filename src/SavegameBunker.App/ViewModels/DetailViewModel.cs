using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SavegameBunker.App.Formatting;
using SavegameBunker.App.Infrastructure;
using SavegameBunker.App.Properties;
using SavegameBunker.Core.Backup;
using SavegameBunker.Core.Catalog;
using SavegameBunker.Core.Domain;
using SavegameBunker.Core.Outcomes;
using SavegameBunker.Core.Restore;

namespace SavegameBunker.App.ViewModels;

/// <summary>What the detail pane shows: nothing selected, one game, or several games (UI-SPEC section 6).</summary>
internal enum DetailMode
{
    /// <summary>No game is selected: the pane shows one sentence.</summary>
    Empty,

    /// <summary>One game: header, facts and its backups.</summary>
    Single,

    /// <summary>Several games: the multi view with each game's state and size.</summary>
    Multi,
}

/// <summary>One backup of the selected game as the pane lists it.</summary>
/// <param name="Archive">The archive; later plans restore or delete by it.</param>
/// <param name="AgeText">Line 1: the age, relative ("14 days ago").</param>
/// <param name="DateText">Line 2: the date and time, absolute.</param>
/// <param name="SizeText">The archive's size.</param>
/// <param name="Note">What the backup is for this session, such as "your saves from before the restore"; null for none (D-06).</param>
/// <param name="IsNewest">True for the backup Ctrl+R restores, so its tooltip says so (UI-SPEC section 12.8).</param>
/// <param name="RestoreTip">The tooltip of its Restore button when nothing disables it.</param>
internal sealed record BackupEntry(StoredArchive Archive, string AgeText, string DateText, string SizeText, string? Note = null, bool IsNewest = false, string RestoreTip = "") : INotifyPropertyChanged
{
    /// <inheritdoc />
    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Line 1: the age, relative ("14 days ago"). It moves on in place, so the buttons of the row stay the same ones.</summary>
    public string AgeText { get; private set; } = AgeText;

    /// <summary>Takes the age of <paramref name="other"/> when nothing else differs; false when it is another entry.</summary>
    internal bool TryReword(BackupEntry other)
    {
        if (Archive != other.Archive || DateText != other.DateText || SizeText != other.SizeText || Note != other.Note || IsNewest != other.IsNewest || RestoreTip != other.RestoreTip)
        {
            return false;
        }

        if (AgeText != other.AgeText)
        {
            AgeText = other.AgeText;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(AgeText)));
        }

        return true;
    }

    /// <summary>What a screen reader is told of the item (BHV-UI-317).</summary>
    public override string ToString() => DateText;
}

/// <summary>How serious a notice in the detail pane is; the view turns it into the InfoBar's own severity.</summary>
internal enum NoticeSeverity
{
    /// <summary>Something to know.</summary>
    Info,

    /// <summary>Something that may need the player, such as a leftover folder (UI-SPEC section 6).</summary>
    Warning,

    /// <summary>Something that failed or blocks the game.</summary>
    Error,
}

/// <summary>What the one button of a notice does; the view runs the shell command of that name.</summary>
internal enum NoticeAction
{
    /// <summary>Opens <see cref="DetailNotice.ActionPath"/> in Explorer (a folder a restore left behind).</summary>
    OpenFolder,

    /// <summary>Opens the Change save folder dialog of the game (G2, G7).</summary>
    ChangeSaveFolder,

    /// <summary>Reads the games list and checks the games again (G8).</summary>
    CheckAgain,
}

/// <summary>One sentence in the InfoBar slot of the detail pane (UI-SPEC section 6). The plans that own a flow add their cases.</summary>
/// <param name="Severity">How serious it is.</param>
/// <param name="Message">The sentence, with the reason and the fix.</param>
/// <param name="ActionText">The label of the one button the notice carries, or null for none.</param>
/// <param name="ActionPath">The folder the button opens, for <see cref="NoticeAction.OpenFolder"/>.</param>
/// <param name="Action">What the button does.</param>
/// <param name="LinkText">The label of the link under the button (Choose another backup folder…), or null for none.</param>
internal sealed record DetailNotice(
    NoticeSeverity Severity,
    string Message,
    string? ActionText = null,
    string? ActionPath = null,
    NoticeAction Action = NoticeAction.OpenFolder,
    string? LinkText = null)
{
    /// <summary>What a screen reader is told of the item (BHV-UI-317).</summary>
    public override string ToString() => Message;
}

/// <summary>One game of the multi view.</summary>
/// <param name="Id">The game.</param>
/// <param name="Name">Its name.</param>
/// <param name="Monogram">The two letters of its tile.</param>
/// <param name="HueIndex">The colour of its tile.</param>
/// <param name="StateText">Its state, in the short words of the list.</param>
/// <param name="Tone">The colour role of its state.</param>
/// <param name="SizeText">The size of its save data, or Checking… / a dash.</param>
internal sealed record MultiEntry(GameId Id, string Name, string Monogram, int HueIndex, string StateText, GameStateTone Tone, string SizeText)
{
    /// <summary>What a screen reader is told of the item (BHV-UI-317).</summary>
    public override string ToString() => Name + ", " + StateText;
}

/// <summary>
/// The detail pane's view model: it reads the selected row and its list of backups and gives plain values, so the view
/// decides no word (APP-02). It writes nothing back; the row's state comes from the queue (APP-01). The archive list is read off the UI
/// thread, and a list that arrives after the selection moved on is dropped (T-07-17).
/// </summary>
/// <remarks>
/// The pane has data and no commands of its own yet: Back up comes from the shell's command, and the Restore and delete
/// buttons get their actions in later plans, so this plan adds no button without a handler.
/// </remarks>
internal sealed partial class DetailViewModel : ObservableObject
{
    // The multi view stacks this many tiles at most; the title says how many games there are.
    private const int MaxTiles = 3;

    // How many backups the pane shows at first and adds with each press. Every one is a drawn row with two buttons, and the list is as
    // long as the player's history.
    private const int BackupsPerPage = 50;

    // How many unreadable paths the note names before it counts the rest is GameStateText's rule (G9).
    private readonly IShellEngine _engine;
    private readonly IUiDispatcher _ui;
    private readonly RowListViewModel _rows;
    private readonly TimeProvider _clock;
    private CatalogLoad? _catalog;
    private string? _backupRoot;
    private GameId? _shown;
    private ArchiveListing? _listing;
    private readonly Dictionary<GameId, DetailNotice> _failures = [];
    private int _version;

    /// <summary>Creates the pane over the selection of <paramref name="rows"/>.</summary>
    public DetailViewModel(IShellEngine engine, IUiDispatcher ui, RowListViewModel rows, TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(engine);
        ArgumentNullException.ThrowIfNull(ui);
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(clock);
        _engine = engine;
        _ui = ui;
        _rows = rows;
        _clock = clock;
        Title = string.Empty;
        Monogram = string.Empty;
        StatusLine = string.Empty;
        StatusIconName = string.Empty;
        SaveFolder = string.Empty;
        SizeText = string.Empty;
        FileCountText = string.Empty;
        LastChangedText = string.Empty;
        Backups = [];
        Notices = [];
        MultiTitle = string.Empty;
        MultiCaption = string.Empty;
        MultiItems = [];
        MultiTiles = [];
        rows.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(RowListViewModel.SelectedIds))
            {
                Update(relist: false);
            }
        };
        rows.StateApplied += (_, game) => Update(relist: game == _shown);
    }

    /// <summary>Which of the three views the pane shows.</summary>
    [ObservableProperty]
    public partial DetailMode Mode { get; private set; }

    /// <summary>The sentence of the empty pane (UI-SPEC section 5).</summary>
    public string EmptyText { get; } = Strings.Detail_Empty;

    /// <summary>The selected game's name.</summary>
    [ObservableProperty]
    public partial string Title { get; private set; }

    /// <summary>The two letters of the big tile.</summary>
    [ObservableProperty]
    public partial string Monogram { get; private set; }

    /// <summary>The colour index of the big tile.</summary>
    [ObservableProperty]
    public partial int HueIndex { get; private set; }

    /// <summary>The full status line (UI-SPEC section 3, detail column).</summary>
    [ObservableProperty]
    public partial string StatusLine { get; private set; }

    /// <summary>The icon of the status line, or empty.</summary>
    [ObservableProperty]
    public partial string StatusIconName { get; private set; }

    /// <summary>The colour role of the status line.</summary>
    [ObservableProperty]
    public partial GameStateTone StatusTone { get; private set; }

    /// <summary>The save folder as the engine expands it, or as written when it does not expand.</summary>
    [ObservableProperty]
    public partial string SaveFolder { get; private set; }

    /// <summary>True while the size and file count have not been read: the facts show Checking… and not a stale or zero value.</summary>
    [ObservableProperty]
    public partial bool FactsLoading { get; private set; }

    /// <summary>The size of the save data.</summary>
    [ObservableProperty]
    public partial string SizeText { get; private set; }

    /// <summary>The number of files in the save data.</summary>
    [ObservableProperty]
    public partial string FileCountText { get; private set; }

    /// <summary>When the save data last changed, relative.</summary>
    [ObservableProperty]
    public partial string LastChangedText { get; private set; }

    /// <summary>The one computed note (unusually large, or the unreadable paths), or null (G9, G13).</summary>
    [ObservableProperty]
    public partial string? Note { get; private set; }

    /// <summary>The game's backups, newest first; empty while the list is being read or when there are none.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<BackupEntry> Backups { get; private set; }

    /// <summary>The newest of <see cref="Backups"/>, as many as the pane shows.</summary>
    public ObservableCollection<BackupEntry> ShownBackups { get; } = [];

    /// <summary>The text of the button that shows older backups, or null when all are shown.</summary>
    [ObservableProperty]
    public partial string? ShowOlderText { get; private set; }

    /// <summary>The sentence of the empty backups box, or null while there are backups or the list is not read yet.</summary>
    [ObservableProperty]
    public partial string? NoBackupsText { get; private set; }

    /// <summary>True when Back up makes sense for the game's state; the shell's command adds the queue.</summary>
    [ObservableProperty]
    public partial bool CanBackUp { get; private set; }

    /// <summary>True when Restore makes sense for the game's state.</summary>
    [ObservableProperty]
    public partial bool CanRestore { get; private set; }

    /// <summary>Why Back up is off, or null.</summary>
    [ObservableProperty]
    public partial string? BackUpDisabledReason { get; private set; }

    /// <summary>Why Restore is off, or null.</summary>
    [ObservableProperty]
    public partial string? RestoreDisabledReason { get; private set; }

    /// <summary>The notices of the selected game, shown in the pane's InfoBar slot; none until a flow adds one.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<DetailNotice> Notices { get; private set; }

    /// <summary>The multi view's title, "3 games selected".</summary>
    [ObservableProperty]
    public partial string MultiTitle { get; private set; }

    /// <summary>The multi view's caption with the size to back up.</summary>
    [ObservableProperty]
    public partial string MultiCaption { get; private set; }

    /// <summary>The games of the multi view.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<MultiEntry> MultiItems { get; private set; }

    /// <summary>The first games of the multi view, for the stacked tiles beside its title.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<MultiEntry> MultiTiles { get; private set; }

    /// <summary>The archive listing in flight, for a test to wait for; completed when none runs.</summary>
    internal Task ListingTask { get; private set; } = Task.CompletedTask;

    /// <summary>
    /// Remembers what a backup of <paramref name="game"/> came to: a failure stays in the pane as an error notice with its reason and fix
    /// until the game's next backup ends otherwise, as UI-SPEC section 12.4 says; a cancel changes nothing.
    /// </summary>
    internal void RecordBackupResult(GameId game, EnsureBackupResult result)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(result);
        bool changed = result.Match(
            created: _ => _failures.Remove(game),
            reused: _ => _failures.Remove(game),
            partialBackup: _ => _failures.Remove(game),
            nothingToProtect: _ => _failures.Remove(game),
            failed: failed =>
            {
                _failures[game] = new DetailNotice(NoticeSeverity.Error, Messages.Describe(failed.Error));
                return true;
            },
            cancelled: _ => false);
        if (changed && _shown == game)
        {
            Update(relist: false);
        }
    }

    /// <summary>Forgets every remembered failure, because another games list is shown and its ids name other games.</summary>
    internal void ForgetResults() => _failures.Clear();

    /// <summary>
    /// Remembers what a restore of <paramref name="game"/> came to: a failure, a stop before the swap and a cancel that left the restore
    /// open stay in the pane as an error notice with the reason until the game's next restore ends well; every other end changes nothing here (UI-SPEC section 12.4 reasoning, as for a backup).
    /// </summary>
    internal void RecordRestoreResult(GameId game, string name, RestoreOutcome outcome)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(outcome);
        bool changed = outcome.Match(
            restored: _ => _failures.Remove(game),
            declined: _ => false,
            stopped: stopped =>
            {
                _failures[game] = new DetailNotice(NoticeSeverity.Error, string.Join(" ", RestoreActions.StoppedLines(stopped)));
                return true;
            },
            failed: failed =>
            {
                _failures[game] = new DetailNotice(NoticeSeverity.Error, string.Join(" ", RestoreActions.FailureLines(name, failed)));
                return true;
            },
            cancelled: cancelled =>
            {
                if (cancelled.RecoveryPending)
                {
                    _failures[game] = new DetailNotice(NoticeSeverity.Error, Format(Strings.Restore_Pending, name));
                }

                return cancelled.RecoveryPending;
            });
        if (changed && _shown == game)
        {
            Update(relist: false);
        }
    }

    // A list read again keeps what the player has opened; the next game starts with the first page.
    partial void OnBackupsChanged(IReadOnlyList<BackupEntry> value)
    {
        int shown = Math.Max(BackupsPerPage, ShownBackups.Count);
        ShownBackups.Clear();
        ShowMore(shown);
    }

    [RelayCommand]
    private void ShowOlder() => ShowMore(BackupsPerPage);

    private void ShowMore(int count)
    {
        foreach (BackupEntry entry in Backups.Skip(ShownBackups.Count).Take(count).ToList())
        {
            ShownBackups.Add(entry);
        }

        int left = Backups.Count - ShownBackups.Count;
        ShowOlderText = left > 0 ? Format(Strings.Detail_Backups_ShowOlder, SizeFormat.Count(left, CultureInfo.CurrentCulture)) : null;
    }

    // The engine and the listing may spell one path with different separators.
    private static bool SamePath(string left, string right) =>
        string.Equals(left.Replace('/', '\\'), right.Replace('/', '\\'), StringComparison.OrdinalIgnoreCase);

    /// <summary>Takes the loaded catalog and the backup folder the lists are read from.</summary>
    internal void SetCatalog(CatalogLoad? catalog, string? backupRoot)
    {
        _catalog = catalog;
        _backupRoot = backupRoot;
        Update(relist: true);
    }

    /// <summary>Words the pane again for the clock's now, without reading the archive list again.</summary>
    internal void Reword() => Update(relist: false, force: true);

    private void Update(bool relist, bool force = false)
    {
        IReadOnlyList<GameId> ids = _rows.SelectedIds;
        RowViewModel? single = ids.Count == 1 ? _rows.Find(ids[0]) : null;
        if (ids.Count >= 2)
        {
            ShowMulti(ids);
        }
        else if (single is null)
        {
            ShowEmpty();
        }
        else
        {
            bool changed = _shown != single.Id;
            ShowSingle(single, clearBackups: changed);
            if (changed || relist)
            {
                StartListing(single.Id);
            }
            else if (force)
            {
                ApplyListing(single);
            }
        }
    }

    private void ShowEmpty()
    {
        _shown = null;
        _listing = null;
        _version++;
        Mode = DetailMode.Empty;
        Backups = [];
        NoBackupsText = null;
    }

    private void ShowMulti(IReadOnlyList<GameId> ids)
    {
        if (_shown is not null)
        {
            _version++;
        }

        _shown = null;
        _listing = null;
        Mode = DetailMode.Multi;
        CultureInfo culture = CultureInfo.CurrentCulture;
        DateTime now = _clock.GetLocalNow().DateTime;
        RowViewModel[] rows = [.. ids.Select(_rows.Find).OfType<RowViewModel>()];
        MultiTitle = Format(Strings.Detail_Multi_Title, rows.Length.ToString("N0", culture));
        MultiItems =
        [
            .. rows.Select(row => new MultiEntry(
                row.Id,
                row.Name,
                row.Monogram,
                row.HueIndex,
                GameStateText.List(row.State, now, culture),
                row.State.Tone,
                SizeOf(row, culture))),
        ];
        MultiTiles = [.. MultiItems.Take(MaxTiles)];

        // The size is that of the games "Back up selected" takes: the same rule, so the caption and the button cannot disagree.
        long toBackUp = BackupActions.SelectedTargets(rows).Sum(row => row.Report?.Save.TotalBytes ?? 0);
        RowViewModel[] noBackup = [.. rows.Where(row => row.Report is not null && row.Report.Newest is null)];
        string size = SizeFormat.Describe(toBackUp, culture);
        MultiCaption = noBackup.Length switch
        {
            0 => Format(Strings.Detail_Multi_Caption, size),
            1 => Format(Strings.Detail_Multi_CaptionOne, size, noBackup[0].Name),
            _ => Format(Strings.Detail_Multi_CaptionMany, size, noBackup.Length.ToString("N0", culture)),
        };
    }

    private void ShowSingle(RowViewModel row, bool clearBackups)
    {
        CultureInfo culture = CultureInfo.CurrentCulture;
        DateTime now = _clock.GetLocalNow().DateTime;
        Mode = DetailMode.Single;
        Title = row.Name;
        Monogram = row.Monogram;
        HueIndex = row.HueIndex;
        StatusLine = row.Restored is { } restored && row.State.Kind == GameStateKind.Current
            ? Format(Strings.State_Current_RestoredNow, RelativeTimeFormat.Date(restored.ArchiveTakenAt, culture), RelativeTimeFormat.Describe(restored.RestoredAtLocal, now, culture))
            : GameStateText.Detail(row.State, now, culture);
        StatusIconName = GameStateText.IconName(row.State);
        StatusTone = row.State.Tone;
        SaveFolder = SaveFolderOf(row.Id);
        CanBackUp = row.CanBackUp;
        CanRestore = row.CanRestore;
        BackUpDisabledReason = row.BackUpDisabledReason;
        RestoreDisabledReason = row.RestoreDisabledReason;

        // Until the row has a report the facts say Checking…, never a stale or a zero value.
        if (row.Report is not { } report)
        {
            FactsLoading = true;
            SizeText = FileCountText = LastChangedText = Strings.State_Checking;
            Note = null;
        }
        else
        {
            FactsLoading = false;
            bool found = report.Save.State == SaveFolderState.Found;
            SizeText = found ? SizeFormat.Describe(report.Save.TotalBytes, culture) : Strings.Detail_NoValue;
            FileCountText = found
                ? report.Save.FileCount == 1 ? Strings.Detail_Files_One : Format(Strings.Detail_Files_Many, SizeFormat.Count(report.Save.FileCount, culture))
                : Strings.Detail_NoValue;
            LastChangedText = report.Save.LastModifiedLocal is { } changed && found
                ? RelativeTimeFormat.Describe(changed, now, culture)
                : Strings.Detail_NoValue;
            Note = GameStateText.Note(report.Save, culture);
        }

        List<DetailNotice> notices = [];

        // What blocks the game comes first: one notice, whatever order the results arrived in, because the state already decided it.
        if (BlockedNotice.For(row.State, row.Name) is { } blocked)
        {
            notices.Add(blocked);
        }

        if (_failures.TryGetValue(row.Id, out DetailNotice? failure))
        {
            notices.Add(failure);
        }

        // A folder a restore left behind is a warning of its own, with the button that opens it (RST-10, RST-12, table F).
        notices.AddRange(row.Leftovers.Select(leftover => new DetailNotice(
            NoticeSeverity.Warning,
            Format(leftover.FromThisRestore ? Strings.Restore_Leftover_Restored : Strings.Restore_Leftover_Earlier, row.Name, leftover.Path),
            Strings.Restore_OpenFolder,
            leftover.Path)));

        // Only a real change: the view builds new buttons for a new list, and a click that began on an old one would be lost (BHV-UI-327).
        if (!notices.SequenceEqual(Notices))
        {
            Notices = notices;
        }

        _shown = row.Id;
        if (clearBackups)
        {
            _listing = null;
            Backups = [];
            NoBackupsText = null;
        }
    }

    /// <summary>Reads the backups of <paramref name="game"/> again while it is the shown one; another game keeps its own list and read.</summary>
    internal void Relist(GameId game)
    {
        ArgumentNullException.ThrowIfNull(game);
        if (_shown == game)
        {
            StartListing(game);
        }
    }

    // The archive list is read on the thread pool; a result for a game that is no longer shown, or for an older request, is dropped.
    private void StartListing(GameId game)
    {
        int version = ++_version;
        string? root = _backupRoot;
        ListingTask = ListAsync(game, root, version);
    }

    private async Task ListAsync(GameId game, string? root, int version)
    {
        ArchiveListing listing = await Task.Run(() => _engine.ListArchives(root, game)).ConfigureAwait(false);
        _ui.Post(() =>
        {
            if (version != _version || _shown != game || _rows.Find(game) is not { } row)
            {
                return;
            }

            _listing = listing;
            ApplyListing(row);
        });
    }

    private void ApplyListing(RowViewModel row)
    {
        if (_listing is not { } listing)
        {
            return;
        }

        CultureInfo culture = CultureInfo.CurrentCulture;
        DateTimeOffset utcNow = _clock.GetUtcNow();
        DateTime now = _clock.GetLocalNow().DateTime;
        StoredArchive? newest = RestoreActions.NewestRestorable(listing.Archives);
        BackupEntry[] entries =
        [
            .. listing.Archives.Select(archive => new BackupEntry(
                archive,
                RelativeTimeFormat.Describe(archive.TakenAt, now, culture),
                RelativeTimeFormat.Absolute(archive.TakenAt, culture),
                SizeFormat.Describe(archive.SizeBytes, culture),
                row.Restored?.SafetyCopyFile is { } safety && SamePath(safety, archive.FullPath)
                    ? Strings.Detail_Backup_SafetyNote
                    : ArchiveStore.IsDatedAhead(archive, utcNow) ? Strings.Detail_Backup_AheadNote : null,
                ReferenceEquals(archive, newest),
                ReferenceEquals(archive, newest) ? Strings.Detail_Backup_RestoreTipNewest : Strings.Detail_Backup_RestoreTip)),
        ];

        // The same backups keep their entries, and with them the buttons the player may be on; only the ages move on.
        if (entries.Length != Backups.Count || !Backups.Zip(entries).All(pair => pair.First.TryReword(pair.Second)))
        {
            Backups = entries;
        }

        NoBackupsText = listing.Readable && listing.Archives.Count == 0 ? NoBackupsSentence(row) : null;
    }

    // The four cases of section 6; the first that fits wins.
    private static string NoBackupsSentence(RowViewModel row)
    {
        GameState state = row.State;
        if (state is { Kind: GameStateKind.Unknown, Reason: GameStateReason.RootOffline })
        {
            return Strings.Detail_NoBackups_Drive;
        }

        if (state is { Kind: GameStateKind.Attention, Reason: GameStateReason.Overlap })
        {
            return Strings.Detail_NoBackups_Blocked;
        }

        return state.Kind == GameStateKind.NoSaves || state is { Kind: GameStateKind.Attention, Reason: GameStateReason.PathError }
            ? Format(Strings.Detail_NoBackups_NoSaves, row.Name)
            : Format(Strings.Detail_NoBackups_Save, row.Name);
    }

    private string SaveFolderOf(GameId id)
    {
        string? template = _catalog?.Data.Games.FirstOrDefault(game => game.Id == id.Value)?.SaveDirTemplate;
        return template is null ? string.Empty : _engine.ResolveSaveFolder(template) ?? template;
    }

    private static string SizeOf(RowViewModel row, CultureInfo culture) => row.Report switch
    {
        null => Strings.State_Checking,
        { Save.State: SaveFolderState.Found } report => SizeFormat.Describe(report.Save.TotalBytes, culture),
        _ => Strings.Detail_NoValue,
    };

    private static string Format(string template, params object[] arguments) =>
        string.Format(CultureInfo.CurrentCulture, CompositeFormat.Parse(template), arguments);
}
