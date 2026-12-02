using System.Diagnostics;
using Shiny.Maui.Controls.Toast;
using Shiny.MauiDevFlow;

namespace Shiny.Maui.Controls.MauiDevFlow;

/// <summary>
/// Wraps the app's <see cref="IToaster"/> so every toast is recorded, with when it reached the screen.
/// Everything passes straight through.
/// </summary>
/// <remarks>
/// <see cref="IToaster"/> has no optional interfaces, so the wrapper hides nothing. Toasts shown through the
/// static queue directly (not through <see cref="IToaster"/>) are not seen.
/// </remarks>
public sealed class DevFlowToaster : IToaster
{
    readonly ControlsDevFlowRecorder recorder;

    internal DevFlowToaster(IToaster inner, ControlsDevFlowRecorder recorder)
    {
        Inner = inner;
        this.recorder = recorder;
    }

    /// <summary>The app's toaster.</summary>
    public IToaster Inner { get; }

    /// <inheritdoc />
    public Task<IDisposable> ShowAsync(string text) => Toast(nameof(ShowAsync), text, () => Inner.ShowAsync(text));

    /// <inheritdoc />
    public Task<IDisposable> ShowAsync(string text, Action<ToastConfig> configure) => Toast(nameof(ShowAsync), text, () => Inner.ShowAsync(text, configure));

    /// <inheritdoc />
    public Task<IDisposable> InfoAsync(string text, Action<ToastConfig>? configure = null) => Toast(nameof(InfoAsync), text, () => Inner.InfoAsync(text, configure));

    /// <inheritdoc />
    public Task<IDisposable> SuccessAsync(string text, Action<ToastConfig>? configure = null) => Toast(nameof(SuccessAsync), text, () => Inner.SuccessAsync(text, configure));

    /// <inheritdoc />
    public Task<IDisposable> WarningAsync(string text, Action<ToastConfig>? configure = null) => Toast(nameof(WarningAsync), text, () => Inner.WarningAsync(text, configure));

    /// <inheritdoc />
    public Task<IDisposable> DangerAsync(string text, Action<ToastConfig>? configure = null) => Toast(nameof(DangerAsync), text, () => Inner.DangerAsync(text, configure));

    /// <inheritdoc />
    public Task<IDisposable> CriticalAsync(string text, Action<ToastConfig>? configure = null) => Toast(nameof(CriticalAsync), text, () => Inner.CriticalAsync(text, configure));

    async Task<IDisposable> Toast(string method, string text, Func<Task<IDisposable>> show)
    {
        var source = Started(method, text);
        var started = Stopwatch.GetTimestamp();
        try
        {
            // Completes when the toast is on screen, after any queued ahead of it.
            var handle = await show().ConfigureAwait(false);
            Closed(source, method, text, "shown", started, null, kind: "toast_shown");
            return handle;
        }
        catch (Exception ex)
        {
            Closed(source, method, text, "error", started, ex, kind: "toast_shown");
            throw;
        }
    }

    string Started(string method, string text)
    {
        var source = recorder.Source;
        recorder.Publish(new ControlsEvent("toast", source, method, recorder.Truncate(text)));
        return source;
    }

    void Closed(string source, string method, string text, string outcome, long started, Exception? error, string kind)
        => recorder.Publish(new ControlsEvent(
            kind,
            source,
            method,
            recorder.Truncate(text),
            Outcome: outcome,
            DurationMs: Describe.Milliseconds(Stopwatch.GetElapsedTime(started)),
            Error: error is OperationCanceledException ? null : Describe.Error(error)));
}
