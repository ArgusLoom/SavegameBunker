using System.Globalization;
using CommunityToolkit.Mvvm.Input;
using SavegameBunker.App.Formatting;
using SavegameBunker.App.Properties;
using SavegameBunker.Core.Restore;

namespace SavegameBunker.App.ViewModels;

/// <summary>A content view model of a dialog that can end the dialog with an id of its own, as a command card does.</summary>
internal interface IDialogChoiceContent
{
    /// <summary>Raised with the id of the choice the player made; the dialog closes with that id.</summary>
    event Action<string>? ChoiceMade;
}

/// <summary>One command card: a bold name and a one-line description (UI-SPEC section 9, artboard 25).</summary>
/// <param name="Id">The id the dialog answers with when the card is chosen.</param>
/// <param name="Name">The bold name.</param>
/// <param name="Description">The one-line description under it.</param>
internal sealed record RecoveryCard(string Id, string Name, string Description)
{
    /// <summary>What a screen reader is told of the item (BHV-UI-317).</summary>
    public override string ToString() => Name;
}

/// <summary>
/// The body of the recovery dialog (RST-07, RST-08): the sentence that the old saves are safe when that is proven, a card for
/// every choice the recovery table allows except Keep the folders, and Keep the folders as a link under them. No card is the
/// default: the dialog's own default is Not now, so Enter alone changes nothing.
/// </summary>
internal sealed class RecoveryDialogViewModel : IDialogChoiceContent
{
    /// <summary>The id of the card Finish restore.</summary>
    public const string FinishId = "finish";

    /// <summary>The id of the card Put old saves back.</summary>
    public const string PutBackId = "putback";

    /// <summary>The id of the link Keep the folders and stop asking.</summary>
    public const string KeepId = "keep";

    /// <summary>The id of the footer button Not now, which the dialog treats as its default and its dismissal.</summary>
    public const string NotNowId = "notnow";

    /// <summary>The id of the footer button Open folder, which leaves the dialog open.</summary>
    public const string OpenId = "open";

    /// <summary>Creates the body for <paramref name="cards"/> and, when the decision offers it, <paramref name="keep"/>.</summary>
    public RecoveryDialogViewModel(string? safeText, IReadOnlyList<RecoveryCard> cards, RecoveryCard? keep)
    {
        ArgumentNullException.ThrowIfNull(cards);
        SafeText = safeText;
        Cards = cards;
        Keep = keep;
        ChooseCommand = new RelayCommand<string>(id =>
        {
            if (!string.IsNullOrEmpty(id))
            {
                ChoiceMade?.Invoke(id);
            }
        });
    }

    /// <inheritdoc />
    public event Action<string>? ChoiceMade;

    /// <summary>The sentence that the saves from before the restore are safe, or null when it is not proven (RST-08).</summary>
    public string? SafeText { get; }

    /// <summary>The cards, in the order the table lists the choices.</summary>
    public IReadOnlyList<RecoveryCard> Cards { get; }

    /// <summary>The Keep the folders link, or null when the decision does not offer it.</summary>
    public RecoveryCard? Keep { get; }

    /// <summary>True when the link is drawn.</summary>
    public bool HasKeep => Keep is not null;

    /// <summary>Chooses the card or link whose id is the command parameter.</summary>
    public IRelayCommand<string> ChooseCommand { get; }

    /// <summary>The choice an answer id stands for, or null for Not now and any id that names no choice: nothing runs for those.</summary>
    public static RecoveryChoice? ChoiceOf(string id) => id switch
    {
        FinishId => RecoveryChoice.FinishRestore,
        PutBackId => RecoveryChoice.PutOldBack,
        KeepId => RecoveryChoice.KeepFolders,
        _ => null,
    };

    /// <summary>
    /// Builds the body for an assessment: a card for every choice but Keep the folders, which is the link. Every
    /// <see cref="RecoveryChoice"/> has a place here; a value that has none throws, so a new choice cannot go undrawn.
    /// </summary>
    public static RecoveryDialogViewModel For(RecoveryAssessment assessment, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(assessment);
        ArgumentNullException.ThrowIfNull(culture);
        List<RecoveryCard> cards = [];
        RecoveryCard? keep = null;
        foreach (RecoveryChoice choice in assessment.Decision.Choices)
        {
            switch (choice)
            {
                case RecoveryChoice.FinishRestore:
                    cards.Add(new RecoveryCard(FinishId, Strings.Recovery_Finish_Name, FinishDescription(assessment, culture)));
                    break;
                case RecoveryChoice.PutOldBack:
                    cards.Add(new RecoveryCard(PutBackId, Strings.Recovery_PutBack_Name, Strings.Recovery_PutBack_Desc));
                    break;
                case RecoveryChoice.KeepFolders:
                    keep = new RecoveryCard(KeepId, Strings.Recovery_Keep_Name, Strings.Recovery_Keep_Desc);
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(assessment), choice, "The recovery dialog has no place for this choice.");
            }
        }

        return new RecoveryDialogViewModel(assessment.Decision.PreviousSavesAreSafe ? Strings.Recovery_Safe : null, cards, keep);
    }

    // Finishing deletes the old folder only when the safety archive covers it; otherwise the old saves stay in a folder of their own.
    private static string FinishDescription(RecoveryAssessment assessment, CultureInfo culture)
    {
        string date = assessment.Entry.Plan is { } plan ? RelativeTimeFormat.Date(plan.ArchiveTakenAt, culture) : string.Empty;
        RecoveryInput facts = assessment.Facts;
        bool oldStays = (facts.Old == FolderPresence.Present || facts.Trash == FolderPresence.Present) && facts.Coverage != AsideCoverage.Covered;
        return string.Format(culture, System.Text.CompositeFormat.Parse(oldStays ? Strings.Recovery_Finish_DescKeepOld : Strings.Recovery_Finish_Desc), date);
    }
}
