using SavegameBunker.Core.Backup;
using SavegameBunker.Core.Layout;

namespace SavegameBunker.App.ViewModels;

/// <summary>The closed set of states a game can be in (UI-SPEC section 3). Nothing else is ever shown for a game.</summary>
internal enum GameStateKind
{
    /// <summary>No status has arrived yet; the row keeps its last known group.</summary>
    Checking,

    /// <summary>Backed up; the only state that counts as backed up.</summary>
    Current,

    /// <summary>The saves hold changes the newest backup does not.</summary>
    Changed,

    /// <summary>The newest backup is missing files (BAK-04).</summary>
    Partial,

    /// <summary>The save folder could not be read completely, so "backed up" cannot be said (G6, BAK-09).</summary>
    NotFullyChecked,

    /// <summary>The game has save data and no backup.</summary>
    Never,

    /// <summary>There is nothing to back up yet.</summary>
    NoSaves,

    /// <summary>The state cannot be checked right now (G8, PA-14).</summary>
    Unknown,

    /// <summary>The game needs the player to change something (G7, APP-07).</summary>
    Attention,
}

/// <summary>Why a state is what it is, for the states that have more than one cause.</summary>
internal enum GameStateReason
{
    /// <summary>The state has one cause, or the cause is the verdict itself.</summary>
    None,

    /// <summary>The save folder template does not expand on this PC (G7).</summary>
    PathError,

    /// <summary>The save folder and a backup-side folder overlap (APP-07).</summary>
    Overlap,

    /// <summary>The overlap check could not finish (G8).</summary>
    Layout,

    /// <summary>The backup folder's drive or share is not there (PA-14).</summary>
    RootOffline,

    /// <summary>The backup folder is not there on a connected drive (PA-14).</summary>
    RootMissing,

    /// <summary>The backup folder is there but this game's archive folder could not be read.</summary>
    BackupFolder,
}

/// <summary>The list's groups in the order the window shows them (UI-SPEC section 1).</summary>
internal enum GameGroup
{
    /// <summary>"Needs you": attention, incomplete, changed, not fully checked, never.</summary>
    NeedsYou,

    /// <summary>"Can't check right now".</summary>
    CantCheck,

    /// <summary>"Backed up".</summary>
    BackedUp,

    /// <summary>"No save data yet".</summary>
    NoSaveData,
}

/// <summary>The colour role of a state's text and icon (UI-SPEC section 3, list column).</summary>
internal enum GameStateTone
{
    /// <summary>Secondary text (t2).</summary>
    Secondary,

    /// <summary>The running tint (accent).</summary>
    Accent,

    /// <summary>Changed, never, incomplete, not fully checked (warn).</summary>
    Warn,

    /// <summary>No saves, can't check (mute).</summary>
    Mute,

    /// <summary>Attention (bad).</summary>
    Bad,
}

/// <summary>
/// The one state of a game. <see cref="From"/> is the only place that turns engine facts into a state, so the list,
/// the detail pane, the verdict band and the counts cannot tell different stories (UI-SPEC section 3, T-07-15).
/// </summary>
/// <remarks>
/// The facts are decided in a fixed order: a save folder path that does not work (G7), an overlap (APP-07), a backup
/// drive that is offline (PA-14; no path on it resolves, so its layout is unknown too), a layout that could not be checked
/// (G8), a backup folder that is missing (PA-14), a backup folder that is not chosen yet (PA-16), and only then the status verdict. A state that overstates safety is the failure this order
/// prevents: a path error or a game that was not fully read never reads as fine.
/// </remarks>
internal sealed record GameState
{
    /// <summary>The state of a game whose status has not arrived yet. It has no group of its own (the row keeps its last one).</summary>
    internal static GameState Checking { get; } = new(GameStateKind.Checking);

    private GameState(GameStateKind kind) => Kind = kind;

    /// <summary>Which state.</summary>
    internal GameStateKind Kind { get; private init; }

    /// <summary>Why, for the states that have more than one cause.</summary>
    internal GameStateReason Reason { get; private init; }

    /// <summary>When the newest backup was taken (local wall clock), or the last one seen in this session when the backup folder is out of reach; null when none is known.</summary>
    internal DateTime? LastBackupAt { get; private init; }

    /// <summary>For <see cref="GameStateKind.Current"/> after a restore: when the backup that the saves equal was taken (D-04).</summary>
    internal DateTime? RestoredBackupAt { get; private init; }

    /// <summary>For <see cref="GameStateKind.Partial"/>: how many paths the backup missed; null when the archive does not say (G16).</summary>
    internal int? SkippedCount { get; private init; }

    /// <summary>For an overlap: which folder contains which.</summary>
    internal OverlapRelation? Relation { get; private init; }

    /// <summary>For an overlap: the save folder, as the catalog spells it.</summary>
    internal string? SaveFolder { get; private init; }

    /// <summary>For an overlap: the backup-side folder it overlaps.</summary>
    internal string? BackupFolder { get; private init; }

    /// <summary>For an unchecked layout: the path that could not be resolved.</summary>
    internal string? LayoutPath { get; private init; }

    /// <summary>
    /// The list group, or null for <see cref="GameStateKind.Checking"/>. A game that cannot be checked sits in its own
    /// group, not in "Needs you" (UI-SPEC section 3).
    /// </summary>
    internal GameGroup? Group => Kind switch
    {
        GameStateKind.Checking => null,
        GameStateKind.Current => GameGroup.BackedUp,
        GameStateKind.Changed or GameStateKind.Partial or GameStateKind.NotFullyChecked or GameStateKind.Never or GameStateKind.Attention => GameGroup.NeedsYou,
        GameStateKind.NoSaves => GameGroup.NoSaveData,
        GameStateKind.Unknown => GameGroup.CantCheck,
        _ => throw new InvalidOperationException("A state without a group."),
    };

    /// <summary>
    /// The sort rank inside "Needs you", lowest first: attention, can't check, incomplete, changed together with not fully
    /// checked, never (UI-SPEC section 3 and the Phase 7 draft of section 16). Every other state sorts A to Z, so it takes
    /// the rank after these.
    /// </summary>
    internal int Urgency => Kind switch
    {
        GameStateKind.Attention => 0,
        GameStateKind.Unknown => 1,
        GameStateKind.Partial => 2,
        GameStateKind.Changed or GameStateKind.NotFullyChecked => 3,
        GameStateKind.Never => 4,
        GameStateKind.Current or GameStateKind.NoSaves => 5,
        GameStateKind.Checking => 6,
        _ => throw new InvalidOperationException("A state without an urgency."),
    };

    /// <summary>True only for <see cref="GameStateKind.Current"/>: Unknown and Attention are counted in words, never in the backed-up number.</summary>
    internal bool CountsAsBackedUp => Kind == GameStateKind.Current;

    /// <summary>The colour role of the state's text and icon.</summary>
    internal GameStateTone Tone => Kind switch
    {
        GameStateKind.Current => GameStateTone.Secondary,
        GameStateKind.Checking => GameStateTone.Accent,
        GameStateKind.Changed or GameStateKind.Partial or GameStateKind.NotFullyChecked or GameStateKind.Never => GameStateTone.Warn,
        GameStateKind.NoSaves or GameStateKind.Unknown => GameStateTone.Mute,
        GameStateKind.Attention => GameStateTone.Bad,
        _ => throw new InvalidOperationException("A state without a tone."),
    };

    /// <summary>
    /// The state of one game. Total over every <see cref="StatusVerdictKind"/>, <see cref="BackupRootPresence"/> and
    /// <see cref="SaveFolderState"/>: a value Core adds later throws here and fails the theory over all of them.
    /// </summary>
    /// <param name="report">The status check's report.</param>
    /// <param name="layout">The layout verdict, or null when none has been checked yet (read as disjoint).</param>
    /// <param name="root">What the backup root is like, from <c>ArchiveStore.ProbeRoot</c>.</param>
    /// <param name="lastKnownBackup">The newest backup time seen for this game in this session, kept for a root that is out of reach.</param>
    internal static GameState From(StatusReport report, LayoutVerdict? layout, BackupRootPresence root, DateTime? lastKnownBackup = null)
    {
        ArgumentNullException.ThrowIfNull(report);
        StatusVerdict verdict = report.Verdict;

        // G7 first: the verdict is "no save data" for a path that does not expand too, and that must never read as "No saves yet".
        if (report.Save.State == SaveFolderState.PathError)
            return new GameState(GameStateKind.Attention) { Reason = GameStateReason.PathError };

        GameState? fromLayout = layout?.Match<GameState?>(
            _ => null,
            overlap => new GameState(GameStateKind.Attention)
            {
                Reason = GameStateReason.Overlap,
                Relation = overlap.Relation,
                SaveFolder = overlap.SaveFolder,
                BackupFolder = overlap.BackupFolder,
            },
            unknown => root == BackupRootPresence.VolumeOffline
                ? null
                : new GameState(GameStateKind.Unknown) { Reason = GameStateReason.Layout, LayoutPath = unknown.Path, LastBackupAt = lastKnownBackup ?? verdict.NewestTakenAt });
        if (fromLayout is not null)
            return fromLayout;

        DateTime? lastBackup = lastKnownBackup ?? verdict.NewestTakenAt;
        switch (root)
        {
            case BackupRootPresence.VolumeOffline:
                return new GameState(GameStateKind.Unknown) { Reason = GameStateReason.RootOffline, LastBackupAt = lastBackup };
            case BackupRootPresence.FolderMissing:
                return new GameState(GameStateKind.Unknown) { Reason = GameStateReason.RootMissing, LastBackupAt = lastBackup };
            case BackupRootPresence.NotConfigured:
                // PA-16: no backup folder is chosen, so a game with save data has never been backed up.
                // A folder that could not be read is not "no saves": it reads as it does under a chosen backup folder.
                return report.Save.State switch
                {
                    SaveFolderState.Found => new GameState(GameStateKind.Never),
                    SaveFolderState.NoSaves when report.Save.Unreadable.Count > 0 => new GameState(GameStateKind.Never),
                    SaveFolderState.NoSaves => new GameState(GameStateKind.NoSaves),
                    _ => throw new ArgumentOutOfRangeException(nameof(report), report.Save.State, "A save folder state without a state."),
                };
            case BackupRootPresence.Available:
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(root), root, "A root presence without a state.");
        }

        return verdict.Kind switch
        {
            StatusVerdictKind.UpToDate => new GameState(GameStateKind.Current) { LastBackupAt = verdict.NewestTakenAt, RestoredBackupAt = verdict.MatchedArchive?.TakenAt },
            StatusVerdictKind.Changed => new GameState(GameStateKind.Changed) { LastBackupAt = verdict.NewestTakenAt },
            StatusVerdictKind.NotFullyChecked => new GameState(GameStateKind.NotFullyChecked) { LastBackupAt = verdict.NewestTakenAt },
            StatusVerdictKind.LastBackupPartial => new GameState(GameStateKind.Partial) { LastBackupAt = verdict.NewestTakenAt, SkippedCount = verdict.SkippedCount },
            StatusVerdictKind.NeverBackedUp => new GameState(GameStateKind.Never),
            StatusVerdictKind.NoSaveData => new GameState(GameStateKind.NoSaves),
            StatusVerdictKind.BackupFolderNotAvailable => new GameState(GameStateKind.Unknown) { Reason = GameStateReason.BackupFolder, LastBackupAt = lastBackup },
            _ => throw new ArgumentOutOfRangeException(nameof(report), verdict.Kind, "A verdict without a state."),
        };
    }
}
