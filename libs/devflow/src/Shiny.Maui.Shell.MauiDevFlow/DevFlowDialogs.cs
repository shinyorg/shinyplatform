using Microsoft.Maui;

namespace Shiny.Maui.Shell.MauiDevFlow;

/// <summary>
/// Wraps the app's <see cref="IDialogs"/> so the plugin lists the dialogs the app has open. With dialog
/// simulation on, nothing is shown: each call waits until the <c>answer_dialog</c> tool answers it, so an AI
/// agent can drive a flow that asks the user to confirm, type or choose.
/// </summary>
/// <remarks><see cref="IDialogs"/> has no optional interfaces in Shiny.Maui.Shell, so the wrapper hides nothing.</remarks>
public sealed class DevFlowDialogs : IDialogs
{
    readonly ShellDevFlowRecorder recorder;

    internal DevFlowDialogs(IDialogs inner, ShellDevFlowRecorder recorder)
    {
        Inner = inner;
        this.recorder = recorder;
    }

    /// <summary>The app's dialogs service.</summary>
    public IDialogs Inner { get; }

    /// <inheritdoc />
    public Task Alert(string? title, string message, string acceptText = "OK")
        => Run(
            recorder.OpenDialog(nameof(Alert), title, message, [acceptText], acceptText, null, null),
            async () =>
            {
                await Inner.Alert(title, message, acceptText).ConfigureAwait(false);
                return acceptText;
            },
            answer => answer);

    /// <inheritdoc />
    public Task<bool> Confirm(string? title, string message, string acceptText = "Yes", string cancelText = "No")
        => Run(
            recorder.OpenDialog(nameof(Confirm), title, message, [acceptText, cancelText], acceptText, cancelText, null),
            async () => await Inner.Confirm(title, message, acceptText, cancelText).ConfigureAwait(false) ? acceptText : cancelText,
            answer => answer == acceptText);

    /// <inheritdoc />
    public Task<string?> Prompt(
        string? title,
        string message,
        string acceptText = "OK",
        string cancelText = "Cancel",
        string? placeholder = null,
        string initialValue = "",
        int maxLength = -1,
        Keyboard? keyboard = null)
        => Run(
            recorder.OpenDialog(nameof(Prompt), title, message, [acceptText, cancelText], acceptText, cancelText, null),
            () => Inner.Prompt(title, message, acceptText, cancelText, placeholder, initialValue, maxLength, keyboard),
            answer => answer);

    /// <inheritdoc />
    public Task<string> ActionSheet(string? title, string? cancel, string? destruction, params string[] buttons)
    {
        var choices = new List<string>(buttons);
        if (destruction is not null)
            choices.Add(destruction);
        if (cancel is not null)
            choices.Add(cancel);

        return Run(
            recorder.OpenDialog(nameof(ActionSheet), title, string.Join(", ", buttons), choices, null, cancel, destruction),
            () => Inner.ActionSheet(title, cancel, destruction, buttons)!,
            answer => answer ?? cancel ?? string.Empty);
    }

    async Task<T> Run<T>(PendingDialog dialog, Func<Task<string?>> show, Func<string?, T> convert)
    {
        string? answer = null;
        try
        {
            answer = dialog.Simulated
                ? await dialog.Answer.ConfigureAwait(false)
                : await show().ConfigureAwait(false);
            recorder.CloseDialog(dialog, answer, null);
            return convert(answer);
        }
        catch (Exception ex)
        {
            recorder.CloseDialog(dialog, answer, ex);
            throw;
        }
    }
}
