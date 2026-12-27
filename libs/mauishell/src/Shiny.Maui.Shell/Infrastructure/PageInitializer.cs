using System.Runtime.CompilerServices;
using Microsoft.Extensions.Logging;

namespace Shiny.Infrastructure;


/// <summary>
/// Runs <see cref="IPageInitialize.OnInitialize"/> once per ViewModel instance and cancels it when
/// the page leaves. Pure bookkeeping over ViewModel instances - kept apart from the navigator so it
/// can be tested without a Shell.
/// </summary>
/// <remarks>
/// The rules, per ViewModel instance:
/// <list type="bullet">
/// <item>The first <see cref="TryStart"/> runs it; every later one is ignored while it runs and after it has finished - completed or failed.</item>
/// <item><see cref="Cancel"/> cancels a run that is still going and forgets it, so a ViewModel that is shown
/// again (a singleton, or a pinned instance re-used for another page) loads again rather than staying empty.</item>
/// <item><see cref="Cancel"/> after the run finished changes nothing - the ViewModel keeps its data and never reloads.</item>
/// </list>
/// </remarks>
public class PageInitializer(ILogger<PageInitializer> logger)
{
    // Weak on the ViewModel: an entry must never be the thing keeping a popped ViewModel alive. A
    // finished entry stays after the page leaves, which is what stops a ViewModel that is shown again
    // from initializing twice.
    readonly ConditionalWeakTable<object, Run> runs = new();


    /// <summary>
    /// Starts initialization if <paramref name="viewModel"/> wants it and has not had it yet.
    /// </summary>
    /// <returns>The running initialization, or null when nothing was started.</returns>
    public Task? TryStart(object? viewModel)
    {
        if (viewModel is not IPageInitialize init)
            return null;

        var run = new Run();
        if (!this.runs.TryAdd(viewModel, run))
            return null;

        logger.LogDebug("[OnInitialize] ViewModel '{type}'", viewModel.GetType());
        return this.Execute(init, run);
    }


    /// <summary>
    /// True once <paramref name="viewModel"/> has been started and not forgotten by a <see cref="Cancel"/>.
    /// </summary>
    public bool HasStarted(object? viewModel) => viewModel != null && this.runs.TryGetValue(viewModel, out _);


    /// <summary>
    /// Cancels a running initialization - the page left the navigation stack, or the dialog closed.
    /// A run that was still going is forgotten so the ViewModel initializes again if it is shown again.
    /// </summary>
    public void Cancel(object? viewModel)
    {
        if (viewModel == null || !this.runs.TryGetValue(viewModel, out var run))
            return;

        if (run.TryCancel())
        {
            // Only remove the entry this call cancelled - a new run started in between must survive.
            this.runs.TryGetValue(viewModel, out var current);
            if (ReferenceEquals(current, run))
                this.runs.Remove(viewModel);
        }
    }


    async Task Execute(IPageInitialize init, Run run)
    {
        try
        {
            await init.OnInitialize(run.Token).ConfigureAwait(true);
        }
        catch (OperationCanceledException) when (run.Token.IsCancellationRequested)
        {
            // The user left before the load finished - that is what the token is for, not a failure.
            logger.LogDebug("[OnInitialize] '{type}' was cancelled", init.GetType());
        }
        catch (Exception ex)
        {
            // Nobody awaits this - the page is already up - so an unlogged throw would vanish, and
            // an unobserved one must not take the app down from a background load.
            logger.LogError(ex, "[OnInitialize] '{type}' failed", init.GetType());
        }
        finally
        {
            run.Finish();
        }
    }


    sealed class Run
    {
        readonly CancellationTokenSource cts = new();
        readonly object sync = new();
        bool finished;

        public CancellationToken Token => this.cts.Token;

        /// <summary>Cancels the run if it is still going. True when it was.</summary>
        public bool TryCancel()
        {
            lock (this.sync)
            {
                if (this.finished)
                    return false;

                this.finished = true;
            }

            // outside the lock - Cancel runs the ViewModel's token callbacks inline
            this.cts.Cancel();
            return true;
        }

        public void Finish()
        {
            lock (this.sync)
                this.finished = true;
        }
    }
}
