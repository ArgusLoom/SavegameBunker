using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using SavegameBunker.App.Formatting;
using SavegameBunker.App.Properties;
using SavegameBunker.Core.Domain;

namespace SavegameBunker.App.ViewModels;

/// <summary>
/// One game as the list shows it. Its state is written only by <see cref="RowListViewModel"/>, which the
/// queue bridge drives, and nothing a view binds to has a public setter (APP-01).
/// </summary>
internal sealed partial class RowViewModel : ObservableObject
{
    /// <summary>Creates a row for <paramref name="id"/>; the last backup starts as "never" until <see cref="SetLastBackup"/> says otherwise.</summary>
    public RowViewModel(GameId id, string name)
    {
        ArgumentNullException.ThrowIfNull(id);
        ArgumentNullException.ThrowIfNull(name);
        Id = id;
        Name = name;
        LastBackupText = Strings.Row_NeverBackedUp;
    }

    /// <summary>The game's id; the selection and every later lookup go by it, never by the row instance.</summary>
    public GameId Id { get; }

    /// <summary>The name the user gave the game.</summary>
    public string Name { get; }

    /// <summary>When the newest backup was taken (local wall clock), or null when there is none.</summary>
    [ObservableProperty]
    public partial DateTime? NewestBackupAt { get; private set; }

    /// <summary>The wording of <see cref="NewestBackupAt"/>: "Never backed up" or the relative time (UI-SPEC section 3).</summary>
    [ObservableProperty]
    public partial string LastBackupText { get; private set; }

    /// <summary>Sets the newest backup and words it relative to <paramref name="nowLocal"/>; null means there is none.</summary>
    internal void SetLastBackup(DateTime? takenAt, DateTime nowLocal)
    {
        NewestBackupAt = takenAt;
        LastBackupText = takenAt is { } at ? RelativeTimeFormat.Describe(at, nowLocal, CultureInfo.CurrentCulture) : Strings.Row_NeverBackedUp;
    }
}
