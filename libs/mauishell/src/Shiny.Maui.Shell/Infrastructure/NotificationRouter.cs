using Microsoft.Extensions.Logging;

namespace Shiny.Infrastructure;


/// <summary>
/// <see cref="INotificationNavigator"/>: turns a tapped notification's payload into navigation.
/// Links are handed to the app link matcher; routes are bound with the generated route binders.
/// </summary>
public class NotificationRouter(
    ILogger<NotificationRouter> logger,
    NotificationNavigationOptions options,
    AppLinkOptions appLinkOptions,
    ShinyAppBuilder navBuilder,
    ShinyShellNavigator navigator,
    IServiceProvider services
) : INotificationNavigator, IMauiInitializeService, IDisposable
{
    // Path-only links are given a custom scheme so the app link matcher reads the first segment
    // the same way it reads "myapp://product/42".
    const string RelativeLinkScheme = "shiny-notification";

    Application? application;
    // Handle may be called off the main thread (push delegates often are) while the first page
    // appears on it - without the lock a tap queued in between would never be flushed.
    readonly object coldStartLock = new();
    IReadOnlyDictionary<string, string>? pending;
    bool flushed;
    readonly ActivationDeduplicator dedupe = new();


    public void Initialize(IServiceProvider serviceProvider)
    {
        if (serviceProvider.GetService<IApplication>() is not Application app)
            return;

        this.application = app;
        app.PageAppearing += this.OnPageAppearing;
    }


    public void Dispose()
    {
        if (this.application != null)
            this.application.PageAppearing -= this.OnPageAppearing;
    }


    void OnPageAppearing(object? sender, Page page)
    {
        IReadOnlyDictionary<string, string>? data;
        lock (this.coldStartLock)
        {
            if (this.flushed)
                return;

            this.flushed = true;
            data = this.pending;
            this.pending = null;
        }

        if (this.application != null)
            this.application.PageAppearing -= this.OnPageAppearing;

        if (data == null)
            return;

        logger.LogDebug("[Notification] Flushing cold-start notification");
        _ = this.Navigate(data, coldStart: true);
    }


    public bool CanHandle(IEnumerable<KeyValuePair<string, string>> data)
    {
        var values = ToDictionary(data);

        if (this.TryGetLink(values, out var uri))
            return services.GetService<IAppLinks>()?.TryResolve(uri, out _) ?? false;

        return this.TryGetRoute(values, out var route) && navBuilder.GetRouteInfo(route) != null;
    }


    public Task<AppLinkResult> Handle(IEnumerable<KeyValuePair<string, string>> data)
    {
        ArgumentNullException.ThrowIfNull(data);

        var values = ToDictionary(data);
        if (!this.TryGetLink(values, out _) && !this.TryGetRoute(values, out _))
        {
            // Plenty of notifications are not navigation at all - not worth a warning.
            logger.LogDebug("[Notification] Payload has no '{link}' or '{route}' key - nothing to navigate to", options.LinkKey, options.RouteKey);
            return Task.FromResult(AppLinkResult.Unhandled);
        }

        if (this.dedupe.IsDuplicate(DedupeKey(values)))
        {
            logger.LogDebug("[Notification] Ignoring duplicate activation");
            return Task.FromResult(AppLinkResult.Navigated);
        }

        lock (this.coldStartLock)
        {
            if (!this.flushed && Shell.Current == null)
            {
                // Cold start from the tap - hold it until the first page appears. One is enough: a
                // second tap before the app is up replaces the first rather than stacking pages.
                logger.LogDebug("[Notification] Shell not ready, queueing notification");
                this.pending = values;
                return Task.FromResult(AppLinkResult.Navigated);
            }
        }

        return this.Navigate(values, coldStart: false);
    }


    async Task<AppLinkResult> Navigate(IReadOnlyDictionary<string, string> values, bool coldStart)
    {
        try
        {
            if (this.TryGetLink(values, out var uri))
            {
                var router = services.GetService<AppLinkRouter>();
                if (router == null)
                {
                    logger.LogWarning("[Notification] '{uri}' is a link, but no app link templates are declared - add appLinks to [ShellMap] or send a '{route}' key instead", uri, options.RouteKey);
                    return AppLinkResult.Unhandled;
                }
                return await router.Navigate(uri, coldStart, NavigationSource.Notification).ConfigureAwait(false);
            }

            if (this.TryGetRoute(values, out var route))
                return await this.NavigateToRoute(route, values, coldStart).ConfigureAwait(false);

            return AppLinkResult.Unhandled;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "[Notification] Failed to navigate");
            return AppLinkResult.Unhandled;
        }
    }


    async Task<AppLinkResult> NavigateToRoute(string route, IReadOnlyDictionary<string, string> values, bool coldStart)
    {
        var info = navBuilder.GetRouteInfo(route);
        if (info == null)
        {
            logger.LogWarning("[Notification] Route '{route}' is not mapped", route);
            return AppLinkResult.Unhandled;
        }

        var vm = services.GetService(info.Value.ViewModelType);
        if (vm == null)
        {
            logger.LogWarning("[Notification] '{vm}' is not registered", info.Value.ViewModelType);
            return AppLinkResult.Unhandled;
        }

        var parameters = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var pair in values.Where(x => !this.IsNavigationKey(x.Key)))
            parameters[pair.Key] = pair.Value;

        var binder = navBuilder.GetRouteBinder(info.Value.ViewModelType);
        if (binder != null && !binder(vm, parameters))
        {
            logger.LogWarning("[Notification] Route '{route}' is missing a required value, or one could not be converted", route);
            return AppLinkResult.Unhandled;
        }

        if (binder == null && parameters.Count > 0)
            logger.LogDebug("[Notification] Route '{route}' has no binder - payload values were not applied", route);

        var path = AppLinkRoutes.Build(route, info.Value.RegisterRoute, coldStart, appLinkOptions.DefaultRoot);
        logger.LogInformation("[Notification] '{route}' -> '{path}'", route, path);

        var navigated = await navigator
            .NavigateToAppLink(info.Value.ViewModelType, vm, path, NavigationSource.Notification)
            .ConfigureAwait(false);

        if (navigated)
            return AppLinkResult.Navigated;

        logger.LogInformation("[Notification] '{route}' was blocked by an interceptor", route);
        return AppLinkResult.Blocked;
    }


    bool TryGetLink(IReadOnlyDictionary<string, string> values, out Uri uri)
    {
        uri = null!;
        if (!values.TryGetValue(options.LinkKey, out var link) || String.IsNullOrWhiteSpace(link))
            return false;

        return TryParseLink(link, out uri);
    }


    bool TryGetRoute(IReadOnlyDictionary<string, string> values, out string route)
    {
        route = null!;
        if (!values.TryGetValue(options.RouteKey, out var value) || String.IsNullOrWhiteSpace(value))
            return false;

        // "//main/home", "/home" and "home" all mean the route "home" here - push vs reset comes
        // from the route's declaration, not from how the sender spelled it.
        route = TargetRoute(value);
        return route.Length > 0;
    }


    /// <summary>The last segment of a route as a sender may spell it, without a query string.</summary>
    public static string TargetRoute(string value)
    {
        var route = value.Trim();
        var query = route.IndexOfAny(['?', '#']);
        if (query >= 0)
            route = route[..query];

        route = route.Trim('/');
        var slash = route.LastIndexOf('/');
        return slash < 0 ? route : route[(slash + 1)..];
    }


    bool IsNavigationKey(string key)
        => String.Equals(key, options.LinkKey, StringComparison.OrdinalIgnoreCase) ||
           String.Equals(key, options.RouteKey, StringComparison.OrdinalIgnoreCase);


    /// <summary>
    /// An absolute link is used as is; a path (<c>product/42?tab=reviews</c>) is given a scheme so it
    /// matches templates exactly as <c>myapp://product/42?tab=reviews</c> would.
    /// </summary>
    public static bool TryParseLink(string link, out Uri uri)
    {
        var value = link.Trim();
        if (value.Contains("://", StringComparison.Ordinal))
            return Uri.TryCreate(value, UriKind.Absolute, out uri!);

        return Uri.TryCreate(RelativeLinkScheme + "://" + value.TrimStart('/'), UriKind.Absolute, out uri!);
    }


    static Dictionary<string, string> ToDictionary(IEnumerable<KeyValuePair<string, string>> data)
    {
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var pair in data.Where(x => x.Key != null))
            values[pair.Key] = pair.Value;

        return values;
    }


    static string DedupeKey(IReadOnlyDictionary<string, string> values)
        => String.Join("&", values.OrderBy(x => x.Key, StringComparer.OrdinalIgnoreCase).Select(x => x.Key + "=" + x.Value));
}
