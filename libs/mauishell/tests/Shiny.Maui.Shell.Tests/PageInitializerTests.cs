using System.Runtime.CompilerServices;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Shiny.Infrastructure;
using Shouldly;

namespace Shiny.Maui.Shell.Tests;


/// <summary>
/// <see cref="IPageInitialize"/> bookkeeping. The navigator only forwards PageAppearing and
/// DescendantRemoved to <see cref="PageInitializer"/>, so the rules - once per instance, cancelled
/// when the page leaves, failures contained - are all tested here without a Shell.
/// </summary>
public class PageInitializerTests
{
    class LoadingViewModel : IPageInitialize
    {
        public int Calls { get; private set; }
        public CancellationToken Token { get; private set; }
        public TaskCompletionSource Gate { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public async Task OnInitialize(CancellationToken cancellationToken)
        {
            this.Calls++;
            this.Token = cancellationToken;
            await this.Gate.Task.WaitAsync(cancellationToken);
        }
    }

    class ThrowingViewModel : IPageInitialize
    {
        public Task OnInitialize(CancellationToken cancellationToken) => throw new InvalidOperationException("boom");
    }

    class AsyncThrowingViewModel : IPageInitialize
    {
        public async Task OnInitialize(CancellationToken cancellationToken)
        {
            await Task.Yield();
            throw new InvalidOperationException("boom");
        }
    }

    /// <summary>Ignores its token - finishes only when the gate opens, cancelled or not.</summary>
    class StubbornViewModel : IPageInitialize
    {
        public int Calls { get; private set; }
        public List<CancellationToken> Tokens { get; } = new();
        public List<TaskCompletionSource> Gates { get; } = new();

        public Task OnInitialize(CancellationToken cancellationToken)
        {
            this.Calls++;
            this.Tokens.Add(cancellationToken);
            var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            this.Gates.Add(gate);
            return gate.Task;
        }
    }

    class SyncViewModel : IPageInitialize
    {
        public int Calls { get; private set; }
        public Task OnInitialize(CancellationToken cancellationToken)
        {
            this.Calls++;
            return Task.CompletedTask;
        }
    }

    class NullTaskViewModel : IPageInitialize
    {
        public Task OnInitialize(CancellationToken cancellationToken) => null!;
    }

    /// <summary>Throws OperationCanceledException of its own - eg. an HttpClient timeout - while its token is fine.</summary>
    class TimeoutViewModel : IPageInitialize
    {
        public int Calls { get; private set; }
        public Task OnInitialize(CancellationToken cancellationToken)
        {
            this.Calls++;
            throw new TaskCanceledException("timeout");
        }
    }

    class RecordingLogger : ILogger<PageInitializer>
    {
        public List<(LogLevel Level, Exception? Exception)> Entries { get; } = new();
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            lock (this.Entries)
                this.Entries.Add((logLevel, exception));
        }
    }

    static PageInitializer Create() => new(NullLogger<PageInitializer>.Instance);


    [Fact]
    public async Task RunsOnce_PerViewModelInstance()
    {
        var initializer = Create();
        var vm = new LoadingViewModel();

        var first = initializer.TryStart(vm);
        Assert.NotNull(first);

        // reappearing - back from a pushed page, back to a tab - must not reload
        initializer.TryStart(vm).ShouldBeNull();
        initializer.TryStart(vm).ShouldBeNull();

        vm.Gate.SetResult();
        await first;
        vm.Calls.ShouldBe(1);

        // still once, even after the first run has finished
        initializer.TryStart(vm).ShouldBeNull();
        vm.Calls.ShouldBe(1);
    }


    [Fact]
    public async Task SeparateInstances_EachInitialize()
    {
        var initializer = Create();
        var a = new LoadingViewModel();
        var b = new LoadingViewModel();

        var ta = initializer.TryStart(a);
        var tb = initializer.TryStart(b);
        a.Gate.SetResult();
        b.Gate.SetResult();
        await Task.WhenAll(ta!, tb!);

        a.Calls.ShouldBe(1);
        b.Calls.ShouldBe(1);
    }


    [Fact]
    public void NotInitializable_StartsNothing()
    {
        var initializer = Create();

        initializer.TryStart(new object()).ShouldBeNull();
        initializer.TryStart(null).ShouldBeNull();
    }


    [Fact]
    public async Task Cancel_CancelsTheToken_AndIsNotAFailure()
    {
        var initializer = Create();
        var vm = new LoadingViewModel();

        var running = initializer.TryStart(vm)!;
        vm.Token.IsCancellationRequested.ShouldBeFalse();

        initializer.Cancel(vm);

        vm.Token.IsCancellationRequested.ShouldBeTrue();
        await running; // completes without throwing
        running.IsCompletedSuccessfully.ShouldBeTrue();
    }


    [Fact]
    public async Task Cancel_AfterCompletion_IsHarmless()
    {
        var initializer = Create();
        var vm = new LoadingViewModel();

        var running = initializer.TryStart(vm)!;
        vm.Gate.SetResult();
        await running;

        Should.NotThrow(() => initializer.Cancel(vm));
        Should.NotThrow(() => initializer.Cancel(new object()));
        Should.NotThrow(() => initializer.Cancel(null));
    }


    [Fact]
    public async Task Failures_AreContained()
    {
        var initializer = Create();

        var sync = initializer.TryStart(new ThrowingViewModel())!;
        var async = initializer.TryStart(new AsyncThrowingViewModel())!;

        await sync;
        await async;
        sync.IsCompletedSuccessfully.ShouldBeTrue();
        async.IsCompletedSuccessfully.ShouldBeTrue();
    }


    // --- re-use: a ViewModel instance shown again ---------------------------------------------------

    [Fact]
    public async Task CancelledWhileRunning_RunsAgain_WhenShownAgain()
    {
        // A singleton, or a pinned instance, whose page was popped before its load finished. The
        // next page showing it must load it - otherwise it stays empty for the life of the app.
        var initializer = Create();
        var vm = new LoadingViewModel();

        var first = initializer.TryStart(vm)!;
        var firstToken = vm.Token;
        initializer.Cancel(vm);
        await first;
        initializer.HasStarted(vm).ShouldBeFalse();

        var second = initializer.TryStart(vm);
        Assert.NotNull(second);
        vm.Calls.ShouldBe(2);
        firstToken.IsCancellationRequested.ShouldBeTrue();
        vm.Token.IsCancellationRequested.ShouldBeFalse("the second run gets a fresh token");

        vm.Gate.SetResult();
        await second;
        initializer.TryStart(vm).ShouldBeNull();
        vm.Calls.ShouldBe(2);
    }


    [Fact]
    public async Task CancelledAfterCompleting_NeverRunsAgain()
    {
        var initializer = Create();
        var vm = new LoadingViewModel();

        var run = initializer.TryStart(vm)!;
        vm.Gate.SetResult();
        await run;

        initializer.Cancel(vm);
        vm.Token.IsCancellationRequested.ShouldBeFalse("nothing was running to cancel");
        initializer.HasStarted(vm).ShouldBeTrue();
        initializer.TryStart(vm).ShouldBeNull();
        vm.Calls.ShouldBe(1);
    }


    [Fact]
    public async Task SynchronousCompletion_IsDone_AndCancelDoesNotReset()
    {
        var initializer = Create();
        var vm = new SyncViewModel();

        await initializer.TryStart(vm)!;
        initializer.Cancel(vm);

        initializer.TryStart(vm).ShouldBeNull();
        vm.Calls.ShouldBe(1);
    }


    [Fact]
    public async Task Failure_IsDone_AndIsNotRetried()
    {
        var initializer = Create();
        var vm = new AsyncThrowingViewModel();

        await initializer.TryStart(vm)!;
        initializer.Cancel(vm);

        initializer.TryStart(vm).ShouldBeNull("a failed load is not retried behind the ViewModel's back");
    }


    [Fact]
    public async Task ItsOwnOperationCanceled_IsAFailure_NotACancellation()
    {
        var logger = new RecordingLogger();
        var initializer = new PageInitializer(logger);
        var vm = new TimeoutViewModel();

        await initializer.TryStart(vm)!;

        logger.Entries.ShouldContain(x => x.Level == LogLevel.Error && x.Exception is TaskCanceledException);
        initializer.Cancel(vm);
        initializer.TryStart(vm).ShouldBeNull();
        vm.Calls.ShouldBe(1);
    }


    [Fact]
    public async Task AStaleRunFinishing_DoesNotTouchTheNewRun()
    {
        // run 1 ignores its token and finishes late - after run 2 has started. It must neither mark
        // run 2 finished (so run 2 could no longer be cancelled) nor remove run 2's entry.
        var initializer = Create();
        var vm = new StubbornViewModel();

        var run1 = initializer.TryStart(vm)!;
        initializer.Cancel(vm);
        var run2 = initializer.TryStart(vm)!;
        vm.Calls.ShouldBe(2);

        vm.Gates[0].SetResult();
        await run1;

        initializer.HasStarted(vm).ShouldBeTrue();
        initializer.TryStart(vm).ShouldBeNull("run 2 is still going");

        initializer.Cancel(vm);
        vm.Tokens[1].IsCancellationRequested.ShouldBeTrue("run 2 is still cancellable");
        vm.Gates[1].SetResult();
        await run2;
    }


    [Fact]
    public async Task CancelTwice_IsHarmless_AndForgetsOnce()
    {
        var initializer = Create();
        var vm = new LoadingViewModel();

        var run = initializer.TryStart(vm)!;
        initializer.Cancel(vm);
        initializer.Cancel(vm);
        await run;

        initializer.HasStarted(vm).ShouldBeFalse();
    }


    [Fact]
    public void ATokenCallback_ThatAsksToStartAgain_DuringCancel_IsIgnored()
    {
        // Cancel runs the ViewModel's token callbacks inline. One that re-enters the initializer sees
        // the cancelled run still registered, and the run is forgotten once Cancel returns.
        var initializer = Create();
        var vm = new LoadingViewModel();
        Task? reentrant = Task.CompletedTask;

        _ = initializer.TryStart(vm);
        vm.Token.Register(() => reentrant = initializer.TryStart(vm));
        initializer.Cancel(vm);

        reentrant.ShouldBeNull();
        initializer.HasStarted(vm).ShouldBeFalse();
    }


    [Fact]
    public void NullTask_IsContained()
    {
        var initializer = Create();
        var run = initializer.TryStart(new NullTaskViewModel())!;
        run.IsCompletedSuccessfully.ShouldBeTrue();
    }


    // --- threads, memory, logging ---------------------------------------------------------------------

    [Fact]
    public async Task ConcurrentStarts_RunExactlyOnce()
    {
        var initializer = Create();
        var vm = new LoadingViewModel();
        using var go = new ManualResetEventSlim();

        var starts = Enumerable.Range(0, 16)
            .Select(_ => Task.Run(() =>
            {
                go.Wait();
                // boxed - Task.Run would otherwise unwrap the returned Task
                return new[] { initializer.TryStart(vm) };
            }))
            .ToArray();
        go.Set();
        var results = (await Task.WhenAll(starts)).Select(x => x[0]).ToArray();

        results.Count(x => x != null).ShouldBe(1);
        vm.Calls.ShouldBe(1);
        vm.Gate.SetResult();
        await results.Single(x => x != null)!;
    }


    [Fact]
    public async Task ConcurrentCancels_WhileRunning_CancelOnce()
    {
        var initializer = Create();
        var vm = new LoadingViewModel();
        var run = initializer.TryStart(vm)!;
        using var go = new ManualResetEventSlim();

        var cancels = Enumerable.Range(0, 16)
            .Select(_ => Task.Run(() =>
            {
                go.Wait();
                initializer.Cancel(vm);
                return true;
            }))
            .ToArray();
        go.Set();
        await Task.WhenAll(cancels);
        await run;

        vm.Token.IsCancellationRequested.ShouldBeTrue();
        initializer.HasStarted(vm).ShouldBeFalse();
    }


    [Fact]
    public async Task ViewModels_AreNotKeptAlive()
    {
        // The table is keyed weakly, and a run's token source can hold callbacks that capture the
        // ViewModel - neither may keep a popped ViewModel in memory.
        var initializer = Create();
        var (finished, cancelled, running) = await StartAndRelease(initializer);

        for (var i = 0; i < 5 && (finished.IsAlive || cancelled.IsAlive || running.IsAlive); i++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
            await Task.Delay(10);
        }

        finished.IsAlive.ShouldBeFalse("a finished ViewModel");
        cancelled.IsAlive.ShouldBeFalse("a cancelled ViewModel");
        running.IsAlive.ShouldBeFalse("a ViewModel whose load never ended");
    }


    [MethodImpl(MethodImplOptions.NoInlining)]
    static async Task<(WeakReference Finished, WeakReference Cancelled, WeakReference Running)> StartAndRelease(PageInitializer initializer)
    {
        var finished = new LoadingViewModel();
        var cancelled = new LoadingViewModel();
        var running = new LoadingViewModel();

        var a = initializer.TryStart(finished)!;
        finished.Token.Register(() => GC.KeepAlive(finished));
        finished.Gate.SetResult();
        await a;

        var b = initializer.TryStart(cancelled)!;
        cancelled.Token.Register(() => GC.KeepAlive(cancelled));
        initializer.Cancel(cancelled);
        await b;

        _ = initializer.TryStart(running);
        running.Token.Register(() => GC.KeepAlive(running));

        return (new WeakReference(finished), new WeakReference(cancelled), new WeakReference(running));
    }


    [Fact]
    public async Task Cancellation_IsNotLoggedAsAnError_ButAFailureIs()
    {
        var logger = new RecordingLogger();
        var initializer = new PageInitializer(logger);

        var vm = new LoadingViewModel();
        var run = initializer.TryStart(vm)!;
        initializer.Cancel(vm);
        await run;
        logger.Entries.ShouldNotContain(x => x.Level >= LogLevel.Warning);

        await initializer.TryStart(new AsyncThrowingViewModel())!;
        logger.Entries.ShouldContain(x => x.Level == LogLevel.Error && x.Exception is InvalidOperationException);
    }
}
