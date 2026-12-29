using System.Globalization;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using SavegameBunker.App.Formatting;
using SavegameBunker.App.Properties;
using SavegameBunker.Core.Backup;
using SavegameBunker.Core.Domain;
using SavegameBunker.Core.Operations;
using SavegameBunker.Core.Outcomes;
using SavegameBunker.Core.Progress;

namespace SavegameBunker.App.ViewModels;

/// <summary>The row of the UI-SPEC section 4 table the band shows.</summary>
internal enum BandKind
{
    /// <summary>No games: the band is not shown, the first-run centre is (UI-SPEC section 11).</summary>
    Hidden,

    /// <summary>The first checks are running: "Checking your games…".</summary>
    Checking,

    /// <summary>Some games need a backup.</summary>
    NeedsBackup,

    /// <summary>A game is blocked.</summary>
    Blocked,

    /// <summary>Every game that can be checked is backed up.</summary>
    AllBackedUp,

    /// <summary>Games cannot be checked right now, and nothing else needs the player.</summary>
    CantCheckSome,

    /// <summary>No game has save data yet.</summary>
    NothingToBackUp,

    /// <summary>The backup folder's drive is not connected.</summary>
    DriveMissing,

    /// <summary>The backup folder is not there on a connected drive.</summary>
    FolderMissing,

    /// <summary>One game is being backed up.</summary>
    Backing,

    /// <summary>One game is being restored.</summary>
    Restoring,
}

/// <summary>The colour role of the band's icon tile.</summary>
internal enum BandTone
{
    /// <summary>Something needs a backup.</summary>
    Warn,

    /// <summary>A game is blocked.</summary>
    Bad,

    /// <summary>All backed up.</summary>
    Ok,

    /// <summary>Nothing can be said right now.</summary>
    Mute,

    /// <summary>Something runs.</summary>
    Accent,
}

/// <summary>What a band button does.</summary>
internal enum BandAction
{
    /// <summary>Back up the games that need it.</summary>
    BackUpGames,

    /// <summary>Choose another backup folder.</summary>
    ChooseBackupFolder,

    /// <summary>Check the backup folder again.</summary>
    CheckAgain,

    /// <summary>Cancel the running operation.</summary>
    Cancel,

    /// <summary>Open the backup folder, from the result of a bulk run.</summary>
    ShowInFolder,

    /// <summary>Close the result of a bulk run.</summary>
    DismissResult,
}

/// <summary>One button of the band.</summary>
/// <param name="Action">What it does.</param>
/// <param name="Text">Its label.</param>
/// <param name="IsPrimary">True for the one the spec sets in bold.</param>
/// <param name="DisabledReason">Why the button cannot be pressed right now, shown as its tooltip; null while it can (RST-13).</param>
internal sealed record BandButton(BandAction Action, string Text, bool IsPrimary, string? DisabledReason = null)
{
    /// <summary>The label: a list names its item to a screen reader by this text (BHV-UI-317).</summary>
    public override string ToString() => Text;
}

/// <summary>
/// The verdict band: what the window says about all the games, or about the one operation that runs (UI-SPEC section 4).
/// It picks its row from the queue state first and the states of the rows second, and counts in words: games that are
/// blocked, cannot be checked or have no save data are never folded into the backed-up number (T-07-18).
/// </summary>
/// <remarks>
/// The two-line limit and the tooltip of a long title are view matters; the view model gives the full text. A progress
/// report counts only while its operation is the current one, so a late report of an operation that ended changes nothing
/// (APP-12, T-07-17). The bulk rows of the table come with the bulk run itself.
/// </remarks>
internal sealed partial class VerdictBandViewModel : ObservableObject
{
    private static readonly BandButton[] Empty = [];

    private readonly RowListViewModel _rows;
    private readonly ProgressMeter _meter;
    private readonly ProgressMeter _overall;
    private BulkRun? _run;
    private BulkRunResult? _result;
    private OperationState? _state;
    private RootInfo _root = new(null, null, null);

    /// <summary>Creates the band over the games of <paramref name="rows"/>; the meter reads time from <paramref name="clock"/>.</summary>
    public VerdictBandViewModel(RowListViewModel rows, TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(clock);
        _rows = rows;
        _meter = new ProgressMeter(clock);
        _overall = new ProgressMeter(clock);
        Title = string.Empty;
        IconName = string.Empty;
        Buttons = [];
        rows.StateApplied += (_, _) => Recompute();
        rows.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(RowListViewModel.Groups))
            {
                Recompute();
            }
        };
    }

    /// <summary>Which row of the table the band shows.</summary>
    [ObservableProperty]
    public partial BandKind Kind { get; private set; }

    /// <summary>True unless there are no games.</summary>
    [ObservableProperty]
    public partial bool IsVisible { get; private set; }

    /// <summary>The headline. The view wraps it to two lines and gives the full text as the tooltip.</summary>
    [ObservableProperty]
    public partial string Title { get; private set; }

    /// <summary>The line under the headline, or null when there is nothing to add.</summary>
    [ObservableProperty]
    public partial string? Caption { get; private set; }

    /// <summary>A warning about the backups of the run that just ended, under the caption, or null.</summary>
    [ObservableProperty]
    public partial string? Note { get; private set; }

    /// <summary>The Fluent icon of the tile (UI-SPEC section 12.7).</summary>
    [ObservableProperty]
    public partial string IconName { get; private set; }

    /// <summary>The colour role of the tile.</summary>
    [ObservableProperty]
    public partial BandTone Tone { get; private set; }

    /// <summary>The buttons, left to right.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<BandButton> Buttons { get; private set; }

    /// <summary>True when a bar is shown without a known fill: the first checks, and the reading of the files.</summary>
    [ObservableProperty]
    public partial bool IsIndeterminate { get; private set; }

    /// <summary>The fill of the bar, 0 to 100, or null when it has none.</summary>
    [ObservableProperty]
    public partial double? Percent { get; private set; }

    /// <summary>How many games the primary "Back up n games" button would take; 0 when it is not shown.</summary>
    [ObservableProperty]
    public partial int BackUpCount { get; private set; }

    /// <summary>The figures of the running operation, for the row that shows its percent.</summary>
    internal ProgressMeter Meter => _meter;

    /// <summary>The percent of the game that runs now, or null while its files are read: what its row shows, in a bulk run as in a single one.</summary>
    internal double? GamePercent { get; private set; }

    private (int Place, int Total, DateTime ArchiveTakenAt)? _restore;

    /// <summary>
    /// Names the games of the bulk run that starts next, so the band can say which one runs and sum the bytes. Only the shell calls it,
    /// before it starts the operation.
    /// </summary>
    internal void BeginRun(IReadOnlyList<BulkTarget> targets)
    {
        ArgumentNullException.ThrowIfNull(targets);
        _run = new BulkRun(targets);
    }

    /// <summary>Forgets a run whose operation was refused; a run that already started is not touched.</summary>
    internal void AbandonRun()
    {
        if (_run is { OperationId: null })
        {
            _run = null;
        }
    }

    /// <summary>Closes the result of the last bulk run; the band shows its verdict again.</summary>
    internal void DismissResult()
    {
        if (_result is not null)
        {
            _result = null;
            Recompute();
        }
    }

    /// <summary>Takes the result of a game of the running bulk operation, so the counts and the overall bytes follow the queue.</summary>
    internal void GameCompleted(OperationId id, GameId game, GameOutcome outcome)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(outcome);
        if (_run is { OperationId: { } running } run && running == id && outcome is EnsureBackupResult result)
        {
            run.Add(game, result);
            FeedOverall(id, 0);
            Recompute();
        }
    }

    /// <summary>Takes the queue's state; a new operation starts the figures over and an idle queue ends them.</summary>
    internal void Apply(OperationState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        bool newOperation = _state?.Id != state.Id;
        if (newOperation || state.Phase == QueuePhase.Idle || _state?.CurrentGame != state.CurrentGame)
        {
            _meter.Reset();
        }

        // The run is over once the queue is on another operation or idle: its counts become the result the band keeps.
        if (_run is { OperationId: { } running } && state.Id != running)
        {
            _result = _run.Finish();
            _run = null;
            _overall.Reset();
        }

        // Any operation but the background check ends the result of the run before it (UI-SPEC section 12.4).
        if (newOperation && state.Phase != QueuePhase.Idle && state.Kind is not (null or OperationKind.StatusSweep))
        {
            _result = null;
        }

        if (state.Phase != QueuePhase.Idle && state.Kind == OperationKind.BulkBackup && state.Id is { } id && _run is { OperationId: null } pending)
        {
            pending.Start(id);
            _overall.Reset();
            FeedOverall(id, 0);
        }

        // What a restore puts back belongs to that operation alone.
        if (state.Phase == QueuePhase.Idle || state.Kind is not (OperationKind.Restore or OperationKind.BulkRestore))
        {
            _restore = null;
        }

        _state = state;
        Recompute();
    }

    /// <summary>
    /// The place of the running game in a run of several games, how many games it covers and how many are done, or zeros for any other
    /// operation. The close question names them.
    /// </summary>
    internal (int Place, int Total, int Finished) RunProgress(OperationState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return state.Kind switch
        {
            OperationKind.BulkBackup when _run is { } run => (run.PlaceOf(state.CurrentGame), run.Targets.Count, run.FinishedCount),
            OperationKind.BulkRestore when _restore is { } place => (place.Place, place.Total, place.Place - 1),
            _ => (0, 0, 0),
        };
    }

    /// <summary>
    /// Says which backup a restore puts back and, in a restore of several games, which of them runs now, so the title reads
    /// "Restoring 2 of 3 · name". The restore flow posts it when a game starts and only while its operation is current.
    /// </summary>
    internal void SetRestore(int place, int total, DateTime archiveTakenAt)
    {
        _restore = (place, total, archiveTakenAt);
        Recompute();
    }

    /// <summary>Takes what the root probe found.</summary>
    internal void SetRoot(RootInfo info)
    {
        ArgumentNullException.ThrowIfNull(info);
        _root = info;
        Recompute();
    }

    /// <summary>
    /// Takes a progress report. Returns false, and changes nothing, when the report is not of the operation that runs now:
    /// another operation's, or one that arrives after its operation ended.
    /// </summary>
    internal bool Report(OperationProgress progress)
    {
        ArgumentNullException.ThrowIfNull(progress);
        if (_state is not { Id: { } id, Phase: not QueuePhase.Idle } || id != progress.Id)
        {
            return false;
        }

        _meter.Report(progress);
        if (_run is { OperationId: { } running } run && running == progress.Id)
        {
            if (_state.CurrentGame is { } game && progress.Phase != OperationPhase.Walking)
            {
                run.Learn(game, progress.BytesTotal);
            }

            // The packing of the running game is what moves the bar; once it is packed the game counts whole.
            FeedOverall(
                progress.Id,
                progress.Phase switch
                {
                    OperationPhase.Packing => progress.BytesDone,
                    OperationPhase.Verifying or OperationPhase.Publishing => progress.BytesTotal,
                    _ => 0,
                });
        }

        Recompute();
        return true;
    }

    // The overall figures of a bulk run: the games that finished, plus what the running one has done.
    private void FeedOverall(OperationId id, long runningDone)
    {
        if (_run is not { } run)
        {
            return;
        }

        long current = _state?.CurrentGame is { } game && !run.HasResult(game) ? runningDone : 0;
        _overall.Report(new OperationProgress(id, OperationPhase.Packing, run.FinishedBytes + current, run.TotalBytes, false));
    }

    private void Recompute()
    {
        CultureInfo culture = CultureInfo.CurrentCulture;
        IReadOnlyList<RowViewModel> rows = _rows.AllRows;
        if (_state is { Phase: not QueuePhase.Idle, Kind: OperationKind.Backup or OperationKind.Restore or OperationKind.BulkBackup or OperationKind.BulkRestore or OperationKind.Recovery } running)
        {
            ShowRunning(running, culture);
            return;
        }

        Percent = null;
        if (rows.Count == 0)
        {
            Show(BandKind.Hidden, string.Empty, null, string.Empty, BandTone.Mute, Empty, indeterminate: false);
            IsVisible = false;
            return;
        }

        IsVisible = true;
        if (rows.Any(row => row.State.Kind == GameStateKind.Checking))
        {
            Show(BandKind.Checking, Strings.Band_Checking_Title, null, "Clock24", BandTone.Accent, Empty, indeterminate: true);
            return;
        }

        if (_root.Presence is { } presence and (BackupRootPresence.VolumeOffline or BackupRootPresence.FolderMissing))
        {
            ShowRoot(presence, rows, culture);
            return;
        }

        ShowVerdict(rows, culture);
        if (_result is { } result)
        {
            ShowResult(result, culture);
        }
    }

    // The verdict of the rows stays; the caption and the buttons give way to the counts of the run (UI-SPEC section 4).
    private void ShowResult(BulkRunResult result, CultureInfo culture)
    {
        string line = BulkSummary.Line(result.Counts, culture);
        Caption = result.FailedNames.Count > 0 ? line + Format(Strings.Bulk_Summary_Failed, string.Join(", ", result.FailedNames)) : line;
        Note = result.Limits is { } limits
            ? Format(
                Strings.Bulk_TooLarge,
                string.Join(", ", result.TooLargeNames),
                SizeFormat.Count(limits.Files, culture),
                SizeFormat.Count(limits.EmptyFolders, culture),
                SizeFormat.Describe(limits.Bytes, culture))
            : null;
        Buttons =
        [
            new BandButton(BandAction.ShowInFolder, Strings.Result_ShowInFolder, false),
            new BandButton(BandAction.DismissResult, Strings.Band_Dismiss, false),
        ];
    }

    private void ShowRunning(OperationState state, CultureInfo culture)
    {
        string name = state.CurrentGame is { } game && _rows.Find(game) is { } row ? row.Name : string.Empty;
        bool recovery = state.Kind == OperationKind.Recovery;
        bool restoring = state.Kind is OperationKind.Restore or OperationKind.BulkRestore || recovery;
        bool reading = _meter.Phase is null or OperationPhase.Walking or OperationPhase.Hashing;

        // In the final step of a restore Cancel is off and says why: a stop there could leave the folder half-written (RST-13).
        BandButton[] cancel = [new BandButton(BandAction.Cancel, Strings.Shell_Cancel, false, state.Phase == QueuePhase.Finishing ? Strings.Band_Cancel_FinalStep : null)];
        BulkRun? run = state.Kind == OperationKind.BulkBackup ? _run : null;
        string caption = run is not null
            ? (_overall.BytesDone > 0 ? ProgressLine(_overall, culture) : Strings.Band_Running_Checking)
            : recovery
                ? (state.Phase == QueuePhase.AwaitingConfirmation ? Strings.Band_Recovery_Waiting : CheckingLine(culture))
                : restoring
                ? RestoreLine(state, culture)
                : reading ? CheckingLine(culture) : ProgressLine(_meter, culture);
        bool indeterminate = run is not null ? _overall.Percent is null : recovery || (!restoring && reading) || _meter.Percent is null;
        string title = recovery
            ? Strings.Band_Recovery_Title
            : run is { Targets.Count: > 1 }
            ? Format(Strings.Band_Bulk_Title, Number(Math.Max(1, run.PlaceOf(state.CurrentGame)), culture), Number(run.Targets.Count, culture), name)
            : state.Kind == OperationKind.BulkRestore && _restore is { Total: > 1 } place
                ? Format(Strings.Band_BulkRestoring_Title, Number(place.Place, culture), Number(place.Total, culture), name)
                : Format(restoring ? Strings.Band_Restoring_Title : Strings.Band_Backing_Title, name);
        GamePercent = (!restoring && reading) || _meter.Percent is null ? null : _meter.Percent;
        Show(
            restoring ? BandKind.Restoring : BandKind.Backing,
            title,
            caption,
            restoring ? "ArrowCounterclockwise24" : "ArrowUpload24",
            BandTone.Accent,
            cancel,
            indeterminate);
        Percent = indeterminate ? null : run is not null ? _overall.Percent : _meter.Percent;
    }

    // "62 % · putting back the backup from 25 Nov 2026 · 380 of 612 MB"; nothing while the question is still open.
    private string RestoreLine(OperationState state, CultureInfo culture)
    {
        if (_restore is not { } restore || state.Phase == QueuePhase.AwaitingConfirmation)
        {
            return ProgressLine(_meter, culture);
        }

        string date = RelativeTimeFormat.Date(restore.ArchiveTakenAt, culture);
        return _meter.Percent is null
            ? Format(Strings.Band_Restoring_From, date)
            : ProgressLine(_meter, culture, Format(Strings.Band_Restoring_FromMid, date));
    }

    // "Checking what changed…", then the bytes and the speed once they are known (PA-09).
    private string CheckingLine(CultureInfo culture)
    {
        if (_meter.BytesDone <= 0)
        {
            return Strings.Band_Running_Checking;
        }

        string bytes = SizeFormat.Describe(_meter.BytesDone, culture);
        return _meter.BytesPerSecond is { } rate
            ? Format(Strings.Band_Running_CheckingRate, bytes, Rate(rate, culture))
            : Format(Strings.Band_Running_CheckingBytes, bytes);
    }

    // "64 % · 412 MB of 640 MB · 38 MB/s · about 6 s left"; a figure that is not known is left out. What is done follows the percent.
    private static string ProgressLine(ProgressMeter meter, CultureInfo culture, string? what = null)
    {
        List<string> parts = [];
        if (meter.Percent is { } percent)
        {
            parts.Add(Format(Strings.Row_Percent, Math.Floor(percent).ToString("0", culture)));
        }

        if (what is not null)
        {
            parts.Add(what);
        }

        if (meter.BytesTotal > 0)
        {
            parts.Add(Format(Strings.Progress_Of, SizeFormat.Describe(meter.BytesDone, culture), SizeFormat.Describe(meter.BytesTotal, culture)));
        }
        else if (meter.BytesDone > 0)
        {
            parts.Add(SizeFormat.Describe(meter.BytesDone, culture));
        }

        if (meter.BytesPerSecond is { } rate)
        {
            parts.Add(Rate(rate, culture));
        }

        if (meter.TimeLeft is { } left && left > TimeSpan.Zero)
        {
            parts.Add(TimeLeft(left, culture));
        }

        return string.Join(" \u00B7 ", parts);
    }

    internal static string Rate(double bytesPerSecond, CultureInfo culture) =>
        Format(Strings.Progress_Rate, SizeFormat.Describe((long)bytesPerSecond, culture));

    internal static string TimeLeft(TimeSpan left, CultureInfo culture)
    {
        if (left < TimeSpan.FromMinutes(1))
        {
            return Format(Strings.Progress_TimeLeftSeconds, Math.Max(1, Math.Round(left.TotalSeconds)).ToString("0", culture));
        }

        return left < TimeSpan.FromHours(1)
            ? Format(Strings.Progress_TimeLeftMinutes, Math.Round(left.TotalMinutes).ToString("0", culture))
            : Format(Strings.Progress_TimeLeftHours, Math.Round(left.TotalHours).ToString("0", culture));
    }

    // A folder that isn't there yet is made by the first backup, so the button that backs up stands in for Check again, which could only
    // find the same again; the menu still has Refresh. An offline drive offers no backup.
    private void ShowRoot(BackupRootPresence presence, IReadOnlyList<RowViewModel> rows, CultureInfo culture)
    {
        int needs = presence == BackupRootPresence.FolderMissing ? BackupActions.ChangedTargets(rows).Count : 0;
        string path = _root.Path ?? string.Empty;
        string caption = presence == BackupRootPresence.VolumeOffline
            ? Format(Strings.Band_Drive_Offline, DriveOf(path))
            : Format(Strings.Band_Drive_Missing, path.Replace('/', System.IO.Path.DirectorySeparatorChar));
        Show(
            presence == BackupRootPresence.VolumeOffline ? BandKind.DriveMissing : BandKind.FolderMissing,
            Strings.Band_Drive_Title,
            caption,
            "PlugDisconnected24",
            BandTone.Mute,
            [
                new BandButton(BandAction.ChooseBackupFolder, Strings.Band_ChooseFolder, false),
                needs > 0 ? BackUpButton(needs, culture) : new BandButton(BandAction.CheckAgain, Strings.Band_CheckAgain, true),
            ],
            indeterminate: false);
        BackUpCount = needs;
    }

    private void ShowVerdict(IReadOnlyList<RowViewModel> rows, CultureInfo culture)
    {
        int current = Count(rows, GameStateKind.Current);
        int blocked = Count(rows, GameStateKind.Attention);
        int unknown = Count(rows, GameStateKind.Unknown);
        int noSaves = Count(rows, GameStateKind.NoSaves);
        int needs = rows.Count(row => row.State.Kind is GameStateKind.Changed or GameStateKind.Partial or GameStateKind.NotFullyChecked or GameStateKind.Never);
        RowViewModel? blockedRow = rows.FirstOrDefault(row => row.State.Kind == GameStateKind.Attention);
        RowViewModel? unknownRow = rows.FirstOrDefault(row => row.State.Kind == GameStateKind.Unknown);
        RowViewModel? noSavesRow = rows.FirstOrDefault(row => row.State.Kind == GameStateKind.NoSaves);

        BackUpCount = needs;
        BandButton[] backUp = needs > 0
            ? [BackUpButton(needs, culture)]
            : [];

        // The counts in words, in the order of the table's caption; a game that is blocked, cannot be checked or has no save data is named only when it is one.
        List<string> caption = [];
        int countable = rows.Count - noSaves;
        // "All backed up" names only what is left out; every other row starts with the count.
        if (countable > 0 && (needs > 0 || blocked > 0 || unknown > 0))
        {
            caption.Add(countable == 1
                ? Format(Strings.Band_Cap_Counts_One, Number(current, culture))
                : Format(Strings.Band_Cap_Counts, Number(current, culture), Number(countable, culture)));
        }

        if (blocked > 0)
        {
            caption.Add(blocked == 1 ? Strings.Band_Cap_Attention_One : Format(Strings.Band_Cap_Attention_Many, Number(blocked, culture)));
        }

        if (unknown > 0)
        {
            caption.Add(unknown == 1 ? Strings.Band_Cap_Unknown_One : Format(Strings.Band_Cap_Unknown_Many, Number(unknown, culture)));
        }

        if (noSaves > 0)
        {
            caption.Add(noSaves == 1
                ? Format(Strings.Band_Cap_NoSaves_One, noSavesRow!.Name)
                : Format(Strings.Band_Cap_NoSaves_Many, Number(noSaves, culture)));
        }

        string? captionText = caption.Count > 0 ? string.Join(" \u00B7 ", caption) : null;
        if (blocked > 0)
        {
            string title = blocked == 1 ? Format(Strings.Band_Blocked_One, blockedRow!.Name) : Format(Strings.Band_Blocked_Many, Number(blocked, culture));
            if (needs > 0)
            {
                title += needs == 1 ? Strings.Band_AndNeed_One : Format(Strings.Band_AndNeed_Many, Number(needs, culture));
            }

            Show(BandKind.Blocked, title, captionText, "ShieldError24", BandTone.Bad, backUp, indeterminate: false);
        }
        else if (needs > 0)
        {
            Show(
                BandKind.NeedsBackup,
                needs == 1 ? Strings.Band_Needs_One : Format(Strings.Band_Needs_Many, Number(needs, culture)),
                captionText,
                "ShieldError24",
                BandTone.Warn,
                backUp,
                indeterminate: false);
        }
        else if (unknown > 0)
        {
            Show(
                BandKind.CantCheckSome,
                unknown == 1 ? Format(Strings.Band_Unknown_One, unknownRow!.Name) : Format(Strings.Band_Unknown_Many, Number(unknown, culture)),
                captionText,
                "QuestionCircle24",
                BandTone.Mute,
                Empty,
                indeterminate: false);
        }
        else if (current > 0)
        {
            Show(
                BandKind.AllBackedUp,
                current == 1 ? Strings.Band_AllBackedUp_One : Format(Strings.Band_AllBackedUp_Many, Number(current, culture)),
                captionText,
                "ShieldCheckmark24",
                BandTone.Ok,
                Empty,
                indeterminate: false);
        }
        else
        {
            Show(BandKind.NothingToBackUp, Strings.Band_NoSaves_Title, null, "SubtractCircle24", BandTone.Mute, Empty, indeterminate: false);
        }
    }

    private void Show(BandKind kind, string title, string? caption, string icon, BandTone tone, IReadOnlyList<BandButton> buttons, bool indeterminate)
    {
        Kind = kind;
        Title = title;
        Caption = string.IsNullOrEmpty(caption) ? null : caption;
        Note = null;
        IconName = icon;
        Tone = tone;

        // Progress comes several times a second. A new list makes the view build new buttons, and a click that began on the old
        // one is lost, so the list changes only when a button does (BHV-UI-322).
        if (!Buttons.SequenceEqual(buttons))
        {
            Buttons = buttons;
        }

        IsIndeterminate = indeterminate;
        if (kind is not (BandKind.NeedsBackup or BandKind.Blocked))
        {
            BackUpCount = 0;
        }
    }

    private static BandButton BackUpButton(int needs, CultureInfo culture) =>
        new(BandAction.BackUpGames, needs == 1 ? Strings.Band_BackUp_One : Format(Strings.Band_BackUp_Many, Number(needs, culture)), true);

    private static int Count(IReadOnlyList<RowViewModel> rows, GameStateKind kind) => rows.Count(row => row.State.Kind == kind);

    private static string Number(int value, CultureInfo culture) => value.ToString("N0", culture);

    // "E:" for "E:\SaveBackups", the share for a network path, the path itself when it has no root.
    internal static string DriveOf(string path)
    {
        string normalized = path.Replace('/', System.IO.Path.DirectorySeparatorChar);
        string? root = System.IO.Path.GetPathRoot(normalized);
        return string.IsNullOrEmpty(root) ? normalized : root.TrimEnd(System.IO.Path.DirectorySeparatorChar);
    }

    private static string Format(string template, params object[] arguments) =>
        string.Format(CultureInfo.CurrentCulture, CompositeFormat.Parse(template), arguments);
}
