using System.Globalization;
using System.Text;
using SavegameBunker.App.Properties;
using SavegameBunker.Core.Layout;
using SavegameBunker.Core.Outcomes;

namespace SavegameBunker.App.ViewModels;

/// <summary>
/// The one notice of a game that needs the player's hand (UI-SPEC section 6): an overlap of its save folder with the backup folder
/// (G2, APP-07), a save folder path that does not work on this PC (G7), or an overlap check that could not finish (G8). It reads the
/// one <see cref="GameState"/>, so the order path error, overlap, can't check is the state's and does not depend on which result
/// arrived first.
/// </summary>
internal static class BlockedNotice
{
    /// <summary>The notice for <paramref name="state"/>, or null when the game needs none.</summary>
    /// <param name="state">The one state of the game.</param>
    /// <param name="gameName">The game's display name.</param>
    internal static DetailNotice? For(GameState state, string gameName)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(gameName);
        switch (state.Kind, state.Reason)
        {
            case (GameStateKind.Attention, GameStateReason.PathError):
                return new DetailNotice(NoticeSeverity.Error, Strings.Notice_PathError, Strings.Menu_ChangeSaveFolder, Action: NoticeAction.ChangeSaveFolder);
            case (GameStateKind.Attention, GameStateReason.Overlap):
                string template = state.Relation == OverlapRelation.SaveFolderContainsBackup ? Strings.Notice_Overlap_Contains : Strings.Notice_Overlap_Inside;
                return new DetailNotice(
                    NoticeSeverity.Error,
                    Format(template, gameName, state.SaveFolder ?? string.Empty, state.BackupFolder ?? string.Empty),
                    Strings.Menu_ChangeSaveFolder,
                    Action: NoticeAction.ChangeSaveFolder,
                    LinkText: Strings.Notice_ChooseOtherBackupFolder);
            case (GameStateKind.Unknown, GameStateReason.Layout):
                return new DetailNotice(
                    NoticeSeverity.Warning,
                    Messages.Describe(OperationError.Of(ErrorCode.LayoutUnknown, state.LayoutPath ?? string.Empty)),
                    Strings.Band_CheckAgain,
                    Action: NoticeAction.CheckAgain);
            default:
                return null;
        }
    }

    private static string Format(string template, params object[] arguments) =>
        string.Format(CultureInfo.CurrentCulture, CompositeFormat.Parse(template), arguments);
}
