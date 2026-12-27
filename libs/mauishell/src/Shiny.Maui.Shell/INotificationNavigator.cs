namespace Shiny;

/// <summary>
/// Navigates when the user taps a push or local notification, from values in its payload. Library
/// neutral: call it from whichever notification library owns the tap - Shiny.Push, Shiny.Notifications,
/// Firebase, or your own platform code.
/// </summary>
/// <remarks>
/// The payload is read in this order:
/// <list type="number">
/// <item>
/// <description>
/// <b><see cref="NotificationNavigationOptions.LinkKey"/></b> (default <c>link</c>) - an app link, matched
/// against the <c>appLinks</c> templates on <c>[ShellMap]</c>. Either absolute
/// (<c>myapp://product/42</c>, <c>https://example.com/product/42</c>) or just the path
/// (<c>product/42?tab=reviews</c>).
/// </description>
/// </item>
/// <item>
/// <description>
/// <b><see cref="NotificationNavigationOptions.RouteKey"/></b> (default <c>route</c>) - a route name.
/// Every other payload entry is a candidate <c>[ShellProperty]</c> value, matched by property name
/// case-insensitively and converted with the binder the source generator emits for the route.
/// </description>
/// </item>
/// </list>
/// A payload with neither key is not a navigation and is reported as
/// <see cref="AppLinkResult.Unhandled"/> without logging a warning.
///
/// <para>
/// Taps that arrive while the app is still starting (a cold start from the notification) are held
/// until the first page appears, then navigated - pushed on top of
/// <see cref="AppLinkOptions.DefaultRoot"/> when it is set. Navigation goes through the registered
/// <see cref="INavigationInterceptor"/>s and is reported to <see cref="INavigationObserver"/>s as
/// <see cref="NavigationSource.Notification"/>. Push vs. reset follows the route's
/// <c>registerRoute</c> declaration, exactly as for app links.
/// </para>
/// <code>
/// // Shiny.Push
/// public class MyPushDelegate(INotificationNavigator navigator) : IPushDelegate
/// {
///     public Task OnEntry(PushNotification notification) => navigator.Handle(notification.Data);
/// }
/// </code>
/// </remarks>
public interface INotificationNavigator
{
    /// <summary>
    /// Navigates to the destination the payload describes.
    /// </summary>
    /// <param name="data">The notification payload - any <c>IDictionary&lt;string, string&gt;</c> works.</param>
    /// <returns>What became of the tap - see <see cref="AppLinkResult"/>.</returns>
    Task<AppLinkResult> Handle(IEnumerable<KeyValuePair<string, string>> data);

    /// <summary>
    /// Whether the payload names a destination this app can navigate to, without navigating.
    /// </summary>
    bool CanHandle(IEnumerable<KeyValuePair<string, string>> data);
}


/// <summary>
/// Which notification payload keys <see cref="INotificationNavigator"/> reads.
/// </summary>
public class NotificationNavigationOptions
{
    /// <summary>Payload key holding an app link (absolute, or a path like <c>product/42</c>). Default <c>link</c>.</summary>
    public string LinkKey { get; set; } = "link";

    /// <summary>Payload key holding a route name; the other entries become its values. Default <c>route</c>.</summary>
    public string RouteKey { get; set; } = "route";
}
