using System.Globalization;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using SavegameBunker.App.Properties;
using SavegameBunker.Core.Backup;
using SavegameBunker.Core.Domain;

namespace SavegameBunker.App.ViewModels;

/// <summary>What a row shows over its state while something is happening to the game (UI-SPEC section 3, transient states).</summary>
internal enum RowActivity
{
    /// <summary>Nothing: the row shows its state.</summary>
    None,

    /// <summary>The game is in a bulk run and its turn has not come.</summary>
    Waiting,

    /// <summary>The game's backup is running; a percent is shown when one is known.</summary>
    Running,

    /// <summary>The game is being restored.</summary>
    Restoring,

    /// <summary>A bulk run found the game unchanged.</summary>
    NoChanges,
}

/// <summary>What this session knows about the last restore of a game; it ends with the process (D-06).</summary>
/// <param name="ArchiveTakenAt">When the restored backup was taken (local wall clock).</param>
/// <param name="RestoredAtLocal">When the restore ended (local wall clock), for "just now".</param>
/// <param name="SafetyCopyFile">The full path of the backup that protected the saves from before the restore, or null when there was nothing to protect.</param>
internal sealed record RestoreSession(DateTime ArchiveTakenAt, DateTime RestoredAtLocal, string? SafetyCopyFile);

/// <summary>A folder left beside a save folder by a restore, shown as a warning in the game's detail pane (RST-10, RST-12).</summary>
/// <param name="Path">The folder.</param>
/// <param name="FromThisRestore">True when the restore of this session left it, false when an earlier one did.</param>
internal sealed record LeftoverNotice(string Path, bool FromThisRestore);

/// <summary>
/// One game as the list shows it. Its state is written only through <see cref="RowListViewModel"/>, which the
/// queue bridge drives, and nothing a view binds to has a public setter (APP-01). Every word and icon name is a
/// plain value decided here, so the view adds none (APP-02).
/// </summary>
internal sealed partial class RowViewModel : ObservableObject
{
    // Eight monogram hues exist (Tokens.Light.xaml, UI-SPEC section 2).
    private const int Hues = 8;

    /// <summary>Creates a row for <paramref name="id"/> whose first check has not arrived: it shows Checking… and has no buttons.</summary>
    public RowViewModel(GameId id, string name)
    {
        ArgumentNullException.ThrowIfNull(id);
        ArgumentNullException.ThrowIfNull(name);
        Id = id;
        Name = name;
        Monogram = MonogramOf(name);
        HueIndex = HueOf(name);
        State = GameState.Checking;
        ListText = Strings.State_Checking;
        IconName = GameStateText.IconName(GameState.Checking);
        Tone = GameState.Checking.Tone;
        BackUpDisabledReason = Strings.Reason_Checking;
        RestoreDisabledReason = Strings.Reason_Checking;
    }

    /// <summary>The game's id; the selection and every later lookup go by it, never by the row instance.</summary>
    public GameId Id { get; }

    /// <summary>The name the user gave the game.</summary>
    [ObservableProperty]
    public partial string Name { get; private set; }

    /// <summary>Two letters of the name for the round tile.</summary>
    [ObservableProperty]
    public partial string Monogram { get; private set; }

    /// <summary>Which of the eight tile colours the game has: a hash of the name, the same on every run.</summary>
    [ObservableProperty]
    public partial int HueIndex { get; private set; }

    /// <summary>The state the last status check gave; <see cref="GameState.Checking"/> until the first one arrives.</summary>
    [ObservableProperty]
    public partial GameState State { get; private set; }

    /// <summary>
    /// The group the row sits in. Until the first check it is the group of the last known state, so the list does
    /// not jump when results arrive: a game with a known backup starts in "Backed up", another in "Needs you".
    /// </summary>
    [ObservableProperty]
    public partial GameGroup Group { get; private set; }

    /// <summary>The short text of the list's status column: the state's, or the transient one while something runs.</summary>
    [ObservableProperty]
    public partial string ListText { get; private set; }

    /// <summary>The Fluent icon name of the status column (UI-SPEC section 12.7); empty for none.</summary>
    [ObservableProperty]
    public partial string IconName { get; private set; }

    /// <summary>The colour role of the status column.</summary>
    [ObservableProperty]
    public partial GameStateTone Tone { get; private set; }

    /// <summary>The share of the running backup in percent, for the bar of the row; null when no share is known.</summary>
    [ObservableProperty]
    public partial int? Percent { get; private set; }

    /// <summary>True while the row's group is folded in the list: the view hides the row, the collection keeps it (UI-SPEC section 5).</summary>
    [ObservableProperty]
    public partial bool IsCollapsed { get; private set; }

    /// <summary>True while the game is ticked for a bulk action (multi-select).</summary>
    [ObservableProperty]
    public partial bool IsChecked { get; private set; }

    /// <summary>True when Back up makes sense for the game's state (UI-SPEC section 12.2); a run elsewhere is the gate's business.</summary>
    [ObservableProperty]
    public partial bool CanBackUp { get; private set; }

    /// <summary>True when the game has a backup to restore and the state allows it.</summary>
    [ObservableProperty]
    public partial bool CanRestore { get; private set; }

    /// <summary>The tooltip that says why Back up is off, or null when it is on.</summary>
    [ObservableProperty]
    public partial string? BackUpDisabledReason { get; private set; }

    /// <summary>The tooltip that says why Restore is off, or null when it is on.</summary>
    [ObservableProperty]
    public partial string? RestoreDisabledReason { get; private set; }

    /// <summary>When the newest backup was taken (local wall clock), or null when none is known.</summary>
    [ObservableProperty]
    public partial DateTime? NewestBackupAt { get; private set; }

    /// <summary>The last restore of this session, or null (D-04, D-06).</summary>
    internal RestoreSession? Restored { get; private set; }

    /// <summary>The folders a restore left beside the save folder, shown until the process ends.</summary>
    internal IReadOnlyList<LeftoverNotice> Leftovers { get; private set; } = [];

    /// <summary>True while an interrupted restore of this game is still open: Restore is off for it, Back up is not (R-01).</summary>
    internal bool RestoreLocked { get; private set; }

    /// <summary>What the row shows over its state while something runs.</summary>
    internal RowActivity Activity { get; private set; }

    /// <summary>The last status report; null until the first check arrives.</summary>
    internal StatusReport? Report { get; private set; }

    /// <summary>The row's rank inside "Needs you" (lower first); it keeps the last state's rank while the row is checking.</summary>
    internal int Urgency { get; private set; } = GameState.Checking.Urgency;

    /// <summary>Names the game again after a reload; the tile follows the name.</summary>
    internal void Rename(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        Name = name;
        Monogram = MonogramOf(name);
        HueIndex = HueOf(name);
    }

    /// <summary>
    /// Takes the newest backup the catalog load saw, before any check has arrived, so the row starts in a plausible group.
    /// A row that has been checked keeps its state.
    /// </summary>
    internal void SeedBackup(DateTime? newest)
    {
        if (Report is not null)
        {
            return;
        }

        NewestBackupAt = newest;
        Group = newest is null ? GameGroup.NeedsYou : GameGroup.BackedUp;
    }

    /// <summary>Records that a backup of the game wrote or reused an archive taken at <paramref name="takenAt"/>.</summary>
    internal void SetNewestBackup(DateTime takenAt) => NewestBackupAt = takenAt;

    /// <summary>Takes the result of a status check as the row's state and words it.</summary>
    internal void Apply(GameState state, StatusReport report, DateTime nowLocal, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(report);
        State = state;
        Report = report;
        if (state.Group is { } group)
        {
            Group = group;
        }

        Urgency = state.Urgency;
        NewestBackupAt = state.Kind == GameStateKind.Unknown
            ? state.LastBackupAt ?? NewestBackupAt
            : report.Newest?.TakenAt ?? state.LastBackupAt;

        (bool canBackUp, string? backUpReason, bool canRestore, string? restoreReason) = Availability(state, report);
        CanBackUp = canBackUp;
        BackUpDisabledReason = backUpReason;
        _stateCanRestore = canRestore;
        _stateRestoreReason = restoreReason;
        ApplyRestoreLock();
        Refresh(nowLocal, culture);
    }

    // What the state alone allows for Restore; the lock of an open interrupted restore is applied on top (R-01).
    private bool _stateCanRestore;
    private string? _stateRestoreReason;

    private void ApplyRestoreLock()
    {
        CanRestore = _stateCanRestore && !RestoreLocked;
        RestoreDisabledReason = RestoreLocked ? Strings.Reason_RestoreOpen : _stateRestoreReason;
    }

    /// <summary>
    /// Locks or unlocks Restore for this game because an interrupted restore of it is still open. Back up is not touched: a backup
    /// changes no saves, and a player who keeps playing must be able to protect them (R-01, owner, 2026-12-17).
    /// </summary>
    internal void SetRestoreLocked(bool locked)
    {
        RestoreLocked = locked;
        if (Report is not null)
        {
            ApplyRestoreLock();
        }
    }

    /// <summary>Remembers the restore of this session; it words the status line and the backup list until the process ends.</summary>
    internal void SetRestored(RestoreSession? session) => Restored = session;

    /// <summary>Takes the folders a restore left behind; an empty list clears the warning.</summary>
    internal void SetLeftovers(IReadOnlyList<LeftoverNotice> leftovers)
    {
        ArgumentNullException.ThrowIfNull(leftovers);
        Leftovers = leftovers;
    }

    /// <summary>Takes the last status back, so the row says Checking… and has no buttons until its next check; it keeps its group.</summary>
    internal void ForgetStatus(DateTime nowLocal, CultureInfo culture)
    {
        Report = null;
        State = GameState.Checking;
        CanBackUp = CanRestore = false;
        BackUpDisabledReason = RestoreDisabledReason = Strings.Reason_Checking;
        _stateCanRestore = false;
        _stateRestoreReason = Strings.Reason_Checking;
        Refresh(nowLocal, culture);
    }

    /// <summary>Sets what the row shows over its state; <paramref name="percent"/> is only read for <see cref="RowActivity.Running"/>.</summary>
    internal void SetActivity(RowActivity activity, int? percent, DateTime nowLocal, CultureInfo culture)
    {
        Activity = activity;
        Percent = activity == RowActivity.Running ? percent : null;
        Refresh(nowLocal, culture);
    }

    /// <summary>Words the row again for <paramref name="nowLocal"/>, so a relative time moves on without a new check.</summary>
    internal void Refresh(DateTime nowLocal, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(culture);
        switch (Activity)
        {
            case RowActivity.Waiting:
                (ListText, IconName, Tone) = (Strings.Row_Waiting, "Clock24", GameStateTone.Mute);
                break;
            case RowActivity.Running when Percent is { } percent:
                (ListText, IconName, Tone) = (
                    string.Format(culture, CompositeFormat.Parse(Strings.Row_Percent), percent),
                    string.Empty,
                    GameStateTone.Accent);
                break;
            case RowActivity.Restoring:
                (ListText, IconName, Tone) = (Strings.Row_Restoring, "ArrowCounterclockwise24", GameStateTone.Accent);
                break;
            case RowActivity.NoChanges:
                (ListText, IconName, Tone) = (Strings.Row_NoChanges, string.Empty, GameStateTone.Secondary);
                break;
            default:
                (ListText, IconName, Tone) = (GameStateText.List(State, nowLocal, culture), GameStateText.IconName(State), State.Tone);
                break;
        }
    }

    /// <summary>What a screen reader is told of the row: the name and the state as the list shows them (BHV-UI-317).</summary>
    public override string ToString() => ListText.Length == 0 ? Name : Name + ", " + ListText;

    /// <summary>Ticks or unticks the row.</summary>
    internal void SetChecked(bool isChecked) => IsChecked = isChecked;

    /// <summary>Sets whether the row's group is folded; the list view model calls it whenever its groups change.</summary>
    internal void SetCollapsed(bool collapsed) => IsCollapsed = collapsed;

    // Section 12.2: what each state allows. A missing backup folder on a connected drive still allows Back up (PA-14),
    // because the first backup creates it; everything that cannot be judged allows nothing.
    private static (bool CanBackUp, string? BackUpReason, bool CanRestore, string? RestoreReason) Availability(GameState state, StatusReport report)
    {
        bool hasArchive = report.Newest is not null;
        string? noBackup = hasArchive ? null : Strings.Reason_NoBackup;
        switch (state.Kind)
        {
            case GameStateKind.Current:
            case GameStateKind.Changed:
            case GameStateKind.Partial:
            case GameStateKind.NotFullyChecked:
                return (true, null, hasArchive, noBackup);
            case GameStateKind.Never:
                return (true, null, hasArchive, noBackup);
            case GameStateKind.NoSaves:
                return (false, Strings.Reason_NoSaves, hasArchive, noBackup);
            case GameStateKind.Attention:
                return (false, Strings.Reason_Blocked, false, Strings.Reason_Blocked);
            case GameStateKind.Unknown when state.Reason == GameStateReason.RootOffline:
                return (false, Strings.Reason_DriveOffline, false, Strings.Reason_DriveOffline);
            case GameStateKind.Unknown when state.Reason == GameStateReason.RootMissing:
                bool saves = report.Save.State == SaveFolderState.Found || report.Save.Unreadable.Count > 0;
                return (saves, saves ? null : Strings.Reason_NoSaves, false, Strings.Reason_NoBackup);
            case GameStateKind.Unknown:
                return (false, Strings.Reason_CantCheck, false, Strings.Reason_CantCheck);
            default:
                return (false, Strings.Reason_Checking, false, Strings.Reason_Checking);
        }
    }

    // First letters of the first two words ("IM" for "Iron Meridian: Siege Edition"); one word gives its first two
    // letters; a name with no letter or digit gives "?".
    internal static string MonogramOf(string name)
    {
        List<string>[] words =
        [
            .. name.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
                .Select(LettersOf)
                .Where(letters => letters.Count > 0),
        ];

        return words.Length switch
        {
            0 => "?",
            1 => words[0].Count > 1 ? words[0][0] + words[0][1] : words[0][0],
            _ => words[0][0] + words[1][0],
        };
    }

    private static List<string> LettersOf(string word) =>
        [.. word.EnumerateRunes().Where(Rune.IsLetterOrDigit).Select(rune => Rune.ToUpperInvariant(rune).ToString())];

    // FNV-1a over the UTF-16 code units: the same value on every run and every machine, unlike string.GetHashCode.
    internal static int HueOf(string name)
    {
        uint hash = 2166136261;
        foreach (char unit in name)
        {
            hash = unchecked((hash ^ unit) * 16777619);
        }

        return (int)(hash % Hues);
    }
}
