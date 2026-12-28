using SavegameBunker.Core.Outcomes;

namespace SavegameBunker.App.ViewModels;

/// <summary>The icon of a dialog; the view turns it into a symbol and a colour role (UI-SPEC section 9).</summary>
internal enum DialogSeverity
{
    /// <summary>A question or a plain notice.</summary>
    Info,

    /// <summary>A refusal or a warning: never green.</summary>
    Warning,

    /// <summary>A failure.</summary>
    Error,

    /// <summary>A question whose answer destroys something for good: the warning sign in red.</summary>
    Danger,
}

/// <summary>How a dialog button looks beside the default one: the accent always marks <see cref="DialogButton.IsDefault"/> (UI-SPEC section 9).</summary>
internal enum DialogButtonRole
{
    /// <summary>A plain button.</summary>
    Secondary,

    /// <summary>A destructive action, shown red.</summary>
    Danger,
}

/// <summary>One button of a dialog.</summary>
/// <param name="Id">What <see cref="IShellDialogs.ShowAsync"/> returns when the button is pressed.</param>
/// <param name="Text">The label: a specific verb and noun (UI-SPEC section 9).</param>
/// <param name="Role">How the button looks.</param>
/// <param name="IsDefault">True for the button Enter presses, which wears the accent; at most one per dialog.</param>
/// <param name="Closes">False for a button that does its work and leaves the dialog open, such as opening a folder.</param>
/// <param name="IsDismiss">True for the button Esc and a cancelled token stand for; without one, the last closing button does.</param>
/// <param name="Run">What a press does before the dialog closes, or instead of closing when <paramref name="Closes"/> is false.</param>
/// <param name="State">Whether the button may be pressed, for a dialog whose content decides it; null means always.</param>
internal sealed record DialogButton(
    string Id,
    string Text,
    DialogButtonRole Role = DialogButtonRole.Secondary,
    bool IsDefault = false,
    bool Closes = true,
    bool IsDismiss = false,
    Action? Run = null,
    DialogButtonState? State = null)
{
    /// <summary>What a screen reader is told of the item (BHV-UI-317).</summary>
    public override string ToString() => Text;
}

/// <summary>
/// What one dialog shows. Every dialog of the window is one of these, rendered by the one template, so a title, a body, a list and
/// the buttons look and behave alike (UI-SPEC section 9). The request holds no wording of its own: the caller takes text from
/// <c>Strings.resx</c>.
/// </summary>
/// <param name="Title">The title; it wraps to two lines and the full text is its tooltip.</param>
/// <param name="Severity">The icon.</param>
/// <param name="Body">The paragraphs under the title.</param>
/// <param name="Buttons">The buttons in the order they are shown.</param>
/// <param name="Entries">A list the dialog shows in a scrolling box of about six rows, or null.</param>
/// <param name="Content">A view model the dialog template shows under the body (an add-game form, say), or null.</param>
/// <param name="Note">A muted sentence under the list and the content, or null (the closing line of the damaged-entries report).</param>
/// <param name="NoteBelowBody">True when the note belongs to the last sentence of the body and follows it closely; the dialog then has no list and no content.</param>
internal sealed record DialogRequest(
    string Title,
    DialogSeverity Severity,
    IReadOnlyList<string> Body,
    IReadOnlyList<DialogButton> Buttons,
    IReadOnlyList<string>? Entries = null,
    object? Content = null,
    string? Note = null,
    bool NoteBelowBody = false)
{
    /// <summary>The id Esc and a cancelled token give: the flagged button, else the last button that closes, else the last button.</summary>
    public string DismissId =>
        (Buttons.FirstOrDefault(button => button.IsDismiss)
            ?? Buttons.LastOrDefault(button => button.Closes)
            ?? (Buttons.Count > 0 ? Buttons[^1] : null))?.Id
        ?? string.Empty;

    /// <summary>The id Enter gives, or null when no button is the default.</summary>
    public string? DefaultId => Buttons.FirstOrDefault(button => button.IsDefault)?.Id;

    /// <summary>
    /// The "Failure with a fix" dialog of UI-SPEC section 9: <paramref name="title"/> names the act and the game, the body is what
    /// failed in plain words from <see cref="Messages.Describe"/>, and the one button that fixes it comes first and is the default,
    /// then Close. The fix button's <paramref name="fix"/> runs and closes the dialog.
    /// </summary>
    public static DialogRequest Failure(string title, OperationError error, string fixText, string closeText, Action? fix = null)
    {
        ArgumentNullException.ThrowIfNull(error);
        return new DialogRequest(
            title,
            DialogSeverity.Error,
            [Messages.Describe(error)],
            [
                new DialogButton("fix", fixText, IsDefault: true, Run: fix),
                new DialogButton("close", closeText, IsDismiss: true),
            ]);
    }
}

/// <summary>
/// The one way a flow asks the player a question. It is callable from any thread and answers with the id of the pressed button;
/// two requests at once are shown one after the other, in the order they came (APP-12).
/// </summary>
internal interface IShellDialogs
{
    /// <summary>
    /// Shows <paramref name="request"/> and returns the id of the button that ended it. A cancelled <paramref name="cancellationToken"/>
    /// closes the dialog and returns <see cref="DialogRequest.DismissId"/>; a request whose turn comes after the token was cancelled
    /// is not shown at all.
    /// </summary>
    Task<string> ShowAsync(DialogRequest request, CancellationToken cancellationToken = default);
}
