using System.Globalization;
using System.IO;
using SavegameBunker.App.Formatting;
using SavegameBunker.App.Properties;
using SavegameBunker.Core.Layout;
using SavegameBunker.Core.Outcomes;

namespace SavegameBunker.App.ViewModels;

/// <summary>
/// What the engine found about a save folder, as the line under the folder field. Add a game and Change save folder share it, so one
/// folder is judged and worded alike in both (APP-07, APP-13, CAT-03).
/// </summary>
internal static class SaveFolderCheck
{
    /// <summary>
    /// Words <paramref name="probe"/>. The resolved folder is returned only for a usable one: it is what may be stored.
    /// </summary>
    public static (FolderCheck Check, string? Resolved) Describe(SaveFolderProbe probe)
    {
        ArgumentNullException.ThrowIfNull(probe);
        if (probe.Resolved is not { } resolved)
        {
            return (new FolderCheck(FolderCheckKind.Invalid, NoFolder(probe.UnknownVariable)), null);
        }

        if (probe.Overlap is { } overlap)
        {
            ErrorCode code = overlap.Relation == OverlapRelation.SaveFolderContainsBackup
                ? ErrorCode.LayoutSaveFolderContainsBackup
                : ErrorCode.LayoutSaveFolderInsideBackup;
            return (new FolderCheck(FolderCheckKind.Overlap, Messages.Describe(OperationError.Of(code, probe.BackupFolder ?? string.Empty))), null);
        }

        if (probe.CannotCheck)
        {
            return (new FolderCheck(FolderCheckKind.CannotCheck, Strings.FolderChoice_CannotCheck), null);
        }

        return probe.Kind switch
        {
            SaveFolderKind.Missing => (new FolderCheck(FolderCheckKind.Invalid, Strings.SaveFolder_Missing), null),
            SaveFolderKind.File => (new FolderCheck(FolderCheckKind.Invalid, Strings.SaveFolder_IsFile), null),
            SaveFolderKind.Unreadable => (new FolderCheck(FolderCheckKind.CannotCheck, Strings.SaveFolder_Unreadable), null),
            _ => (Usable(probe, Found(probe)), resolved),
        };
    }

    /// <summary>
    /// The answer for a folder that can be used, <paramref name="text"/> with what the player should know added: another game uses the
    /// folder, it is the top of a drive, where a restore has no place to prepare, or it is a whole folder of Windows, which a restore would
    /// replace. None of them refuses the folder.
    /// </summary>
    public static FolderCheck Usable(SaveFolderProbe probe, string text)
    {
        ArgumentNullException.ThrowIfNull(probe);
        List<string> lines = [text];
        if (probe.SharedWith is { } other)
        {
            lines.Add(ShellViewModel.Format(Strings.SaveFolder_Shared, other));
        }

        if (probe.Resolved is { } resolved && Path.GetDirectoryName(resolved) is null)
        {
            lines.Add(Strings.SaveFolder_DriveRoot);
        }
        else if (probe.IsWholeFolder)
        {
            lines.Add(Strings.SaveFolder_WholeFolder);
        }

        return new FolderCheck(lines.Count == 1 ? FolderCheckKind.Usable : FolderCheckKind.UsableWithWarning, string.Join(Environment.NewLine, lines));
    }

    /// <summary>The line for a text that is no folder path, with the <c>%name%</c> that is to blame when there is one.</summary>
    public static string NoFolder(string? unknownVariable) =>
        unknownVariable is null ? Strings.FolderChoice_Invalid : ShellViewModel.Format(Strings.FolderChoice_Variable, unknownVariable);

    private static string Found(SaveFolderProbe probe)
    {
        CultureInfo culture = CultureInfo.CurrentCulture;
        string size = SizeFormat.Describe(probe.TotalBytes, culture);
        return probe.FileCount switch
        {
            0 => Strings.SaveFolder_FoundEmpty,
            1 => ShellViewModel.Format(Strings.SaveFolder_FoundOne, size),
            _ => ShellViewModel.Format(Strings.SaveFolder_FoundMany, SizeFormat.Count(probe.FileCount, culture), size),
        };
    }
}
