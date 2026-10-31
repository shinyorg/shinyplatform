using Microsoft.Extensions.DependencyInjection;

namespace Shiny.Maui.Shell.MauiDevFlow;

/// <summary>
/// An interceptor that only records. It runs first, so it sees every navigation that reaches Shiny's
/// interceptor chain (including tab, flyout and back button navigation the app's code did not start) and,
/// because a redirect reruns the chain, every redirect. It always lets the navigation continue.
/// </summary>
sealed class DevFlowNavigationInterceptor(ShellDevFlowRecorder recorder, IServiceProvider services) : INavigationInterceptor
{
    public int Order => int.MinValue;

    public Task<NavigationInterceptorResult> InterceptNavigationAsync(string uri, object? viewModel, CancellationToken cancellationToken)
    {
        NavigationContext? context = null;
        try
        {
            context = services.GetService<INavigationContextAccessor>()?.Current;
        }
        catch (Exception)
        {
            // The context only adds detail; the navigation is recorded without it.
        }

        recorder.Intercepting(uri, viewModel, context);
        return Task.FromResult(NavigationInterceptorResult.Continue);
    }
}
