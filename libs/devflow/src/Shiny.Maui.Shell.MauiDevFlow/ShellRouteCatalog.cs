using Microsoft.Extensions.DependencyInjection;
using Microsoft.Maui.Controls;
using Shiny.Infrastructure;
using Shiny.MauiDevFlow;
using MauiShell = Microsoft.Maui.Controls.Shell;

namespace Shiny.Maui.Shell.MauiDevFlow;

/// <summary>
/// Lists the routes an app can navigate to, from what Shiny.Maui.Shell makes public. Shiny keeps its
/// route map private, so the catalog asks <see cref="ShinyAppBuilder"/> about each type the map registered
/// in the app's services.
/// </summary>
public sealed class ShellRouteCatalog
{
    readonly IServiceCollection registrations;
    readonly ShellDevFlowOptions options;
    readonly IServiceProvider services;

    internal ShellRouteCatalog(IServiceCollection registrations, ShellDevFlowOptions options, IServiceProvider services)
    {
        this.registrations = registrations;
        this.options = options;
        this.services = services;
    }

    /// <summary>Every route the plugin can find. Must run on the main thread when <paramref name="shell"/> is given.</summary>
    internal RouteCatalog GetRoutes(MauiShell? shell)
    {
        var generated = Generated();
        var registered = Registered()
            .Select(r => generated.TryGetValue(r.Route, out var info)
                ? r with { Description = Empty(info.Description), Parameters = Parameters(info) }
                : r)
            .ToList();

        // Generated routes the plugin could not match to a registration (a ShellContent declared in XAML).
        foreach (var info in generated.Values.Where(g => registered.All(r => r.Route != g.Route)))
            registered.Add(new RegisteredRoute(info.Route, null, null, false, Empty(info.Description), Parameters(info)));

        return new RouteCatalog(
            registered.OrderBy(r => r.Route, StringComparer.Ordinal).ToList(),
            shell is null ? [] : ShellInspector.ShellRoutes(shell),
            Get<AppLinkRegistry>()?.Links.Select(l => new AppLinkRoute(l.Template, l.Route)).ToList() ?? [],
            Get<AppShortcutRegistry>()?.Shortcuts.Select(s => new ShortcutRoute(s.Id, s.Route, s.Title)).ToList() ?? [],
            options.RouteInfo is not null,
            shell is null ? "There is no active Shell, so the routes declared in AppShell are not listed." : null);
    }

    /// <summary>A route's parameters from the generated route info, by name ignoring case.</summary>
    internal IReadOnlyDictionary<string, RouteParameter> Parameters(string route)
        => Generated().TryGetValue(route, out var info)
            ? Parameters(info).ToDictionary(p => p.Name, StringComparer.OrdinalIgnoreCase)
            : new Dictionary<string, RouteParameter>();

    /// <summary>
    /// <see cref="ShinyAppBuilder.Add{TPage, TViewModel}"/> registers each page and ViewModel as transient
    /// services, so the builder can be asked about every transient type in the app's services.
    /// </summary>
    IEnumerable<RegisteredRoute> Registered()
    {
        if (Get<ShinyAppBuilder>() is not { } builder)
            yield break;

        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var descriptor in registrations.ToList())
        {
            if (descriptor.IsKeyedService || descriptor.Lifetime != ServiceLifetime.Transient)
                continue;
            if (descriptor.ImplementationType is not { } type || type != descriptor.ServiceType || typeof(Page).IsAssignableFrom(type))
                continue;
            if (builder.GetRouteForViewModel(type) is not { } route || !seen.Add(route))
                continue;
            if (builder.GetRouteInfo(route) is not { } info)
                continue;

            yield return new RegisteredRoute(
                route,
                Describe.TypeName(info.PageType),
                Describe.TypeName(info.ViewModelType),
                info.RegisterRoute,
                null,
                null);
        }
    }

    Dictionary<string, GeneratedRouteInfo> Generated()
    {
        if (options.RouteInfo is not { } routeInfo || Get<INavigator>() is not { } navigator)
            return new Dictionary<string, GeneratedRouteInfo>();

        try
        {
            return routeInfo(navigator)
                .GroupBy(r => r.Route, StringComparer.Ordinal)
                .ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);
        }
        catch (Exception)
        {
            return new Dictionary<string, GeneratedRouteInfo>();
        }
    }

    static IReadOnlyList<RouteParameter> Parameters(GeneratedRouteInfo info)
        => info.Parameters.Select(p => new RouteParameter(p.ParameterName, p.TypeName, p.IsRequired, Empty(p.Description))).ToList();

    static string? Empty(string? value) => string.IsNullOrWhiteSpace(value) ? null : value;

    T? Get<T>() where T : class
    {
        try
        {
            return services.GetService<T>();
        }
        catch (Exception)
        {
            return null;
        }
    }
}

/// <summary>Result of the <c>routes</c> tool.</summary>
/// <param name="Registered">Routes mapped with Shiny (<c>[ShellMap]</c> or <c>ShinyAppBuilder.Add</c>).</param>
/// <param name="Shell">Tabs, flyout items and content declared in AppShell, with the absolute URI for each.</param>
/// <param name="AppLinks">App link templates and the route each opens.</param>
/// <param name="Shortcuts">Home screen shortcuts and the route each opens.</param>
/// <param name="HasDescriptions">True when the app passed its generated route info, so descriptions and parameters are included.</param>
/// <param name="Note">What could not be listed.</param>
public sealed record RouteCatalog(
    IReadOnlyList<RegisteredRoute> Registered,
    IReadOnlyList<ShellRoute> Shell,
    IReadOnlyList<AppLinkRoute> AppLinks,
    IReadOnlyList<ShortcutRoute> Shortcuts,
    bool HasDescriptions,
    string? Note);

/// <summary>A route mapped with Shiny.</summary>
/// <param name="Route">The route to pass to <c>navigate</c>.</param>
/// <param name="Page">The page type.</param>
/// <param name="ViewModel">The ViewModel type.</param>
/// <param name="RegisteredWithShell">False when the route is a ShellContent declared in AppShell rather than a pushed page.</param>
/// <param name="Description">From <c>[ShellMap]</c>, with generated route info.</param>
/// <param name="Parameters">The ViewModel's <c>[ShellProperty]</c> parameters, with generated route info.</param>
public sealed record RegisteredRoute(string Route, string? Page, string? ViewModel, bool RegisteredWithShell, string? Description, IReadOnlyList<RouteParameter>? Parameters);

/// <summary>A navigation parameter a route accepts.</summary>
public sealed record RouteParameter(string Name, string Type, bool Required, string? Description);

/// <summary>An app link template.</summary>
public sealed record AppLinkRoute(string Template, string Route);

/// <summary>A home screen shortcut.</summary>
public sealed record ShortcutRoute(string Id, string Route, string Title);
