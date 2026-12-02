using System.Collections;
using System.Globalization;
using System.Reflection;
using System.Windows.Input;
using Microsoft.Maui.Controls;
using Shiny.MauiDevFlow;
using MauiShell = Microsoft.Maui.Controls.Shell;

namespace Shiny.Maui.Shell.MauiDevFlow;

/// <summary>Reads the live Shell. Every method must run on the main thread.</summary>
static class ShellInspector
{
    public static NavigationStack Stack(MauiShell shell, ShinyAppBuilder? appBuilder, ShellDevFlowOptions options, bool properties)
    {
        var pages = new List<PageSummary>();
        var stack = shell.Navigation.NavigationStack;
        for (var i = 0; i < stack.Count; i++)
        {
            // Shell keeps a null placeholder for the root of a section's stack; the root is the content page.
            var page = stack[i] ?? (i == 0 ? RootPage(shell) : null);
            if (page is not null)
                pages.Add(Summarize(page, appBuilder, options, properties, modal: false));
        }

        foreach (var page in shell.Navigation.ModalStack)
        {
            if (page is not null)
                pages.Add(Summarize(page, appBuilder, options, properties, modal: true));
        }

        return new NavigationStack(
            Describe.TypeName(shell.GetType()),
            shell.CurrentState?.Location?.ToString(),
            pages);
    }

    public static Page? RootPage(MauiShell shell)
        => shell.CurrentItem?.CurrentItem?.CurrentItem is IShellContentController content ? content.Page : null;

    public static PageSummary Summarize(Page page, ShinyAppBuilder? appBuilder, ShellDevFlowOptions options, bool properties, bool modal)
    {
        var viewModel = page.BindingContext;
        var route = Routing.GetRoute(page);
        if (IsGenerated(route))
            route = viewModel is null ? null : appBuilder?.GetRouteForViewModel(viewModel.GetType());

        return new PageSummary(
            Describe.TypeName(page.GetType()),
            viewModel is null ? null : Describe.TypeName(viewModel.GetType()),
            route,
            string.IsNullOrEmpty(page.Title) ? null : page.Title,
            modal,
            properties && viewModel is not null && viewModel is not Page ? Properties(viewModel, options) : null);
    }

    // Shell names routes it makes up itself (IMPL_..., D_FAULT_...); they mean nothing to a caller.
    static bool IsGenerated(string? route)
        => string.IsNullOrEmpty(route) || route.StartsWith("IMPL_", StringComparison.Ordinal) || route.StartsWith("D_FAULT_", StringComparison.Ordinal);

    /// <summary>The ViewModel's public properties, read safely and cut to size.</summary>
    public static IReadOnlyDictionary<string, string?> Properties(object viewModel, ShellDevFlowOptions options)
    {
        var values = new Dictionary<string, string?>();
        foreach (var property in viewModel.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            if (values.Count >= options.MaxProperties)
            {
                values["…"] = "more properties not shown";
                break;
            }
            if (!property.CanRead || property.GetIndexParameters().Length > 0 || property.GetMethod is not { IsPublic: true })
                continue;
            if (typeof(ICommand).IsAssignableFrom(property.PropertyType) || typeof(Delegate).IsAssignableFrom(property.PropertyType))
                continue;

            try
            {
                values[property.Name] = ValueText.Of(property.GetValue(viewModel), options.MaxValueLength);
            }
            catch (Exception ex)
            {
                values[property.Name] = $"<{(ex is TargetInvocationException { InnerException: { } inner } ? inner : ex).GetType().Name}>";
            }
        }
        return values;
    }

    /// <summary>The routes Shell shows: every item, section and content declared in AppShell.</summary>
    public static IReadOnlyList<ShellRoute> ShellRoutes(MauiShell shell)
    {
        var routes = new List<ShellRoute>();
        foreach (var item in shell.Items)
        {
            foreach (var section in item.Items)
            {
                foreach (var content in section.Items)
                {
                    var path = string.Join("/", new[] { item.Route, section.Route, content.Route }.Where(r => !IsGenerated(r)));
                    routes.Add(new ShellRoute(
                        IsGenerated(content.Route) ? null : content.Route,
                        "//" + path,
                        content.Title ?? section.Title ?? item.Title,
                        item.GetType().Name,
                        ReferenceEquals(shell.CurrentItem, item) && ReferenceEquals(item.CurrentItem, section) && ReferenceEquals(section.CurrentItem, content)));
                }
            }
        }
        return routes;
    }
}

/// <summary>Turns a value into short display text without walking into UI objects.</summary>
static class ValueText
{
    public static string? Of(object? value, int maxLength)
    {
        string? text = value switch
        {
            null => null,
            string s => s,
            Enum e => e.ToString(),
            IFormattable f when IsSimple(value.GetType()) => f.ToString(null, CultureInfo.InvariantCulture),
            bool or char => value.ToString(),
            ICollection c => $"{Describe.TypeName(value.GetType())} ({c.Count} items)",
            _ when IsOpaque(value.GetType()) => Describe.TypeName(value.GetType()),
            _ => Describe.Json(value, maxLength)
        };
        return text is null || text.Length <= maxLength ? text : text[..maxLength] + "…";
    }

    static bool IsSimple(Type type)
        => type.IsPrimitive || type == typeof(decimal) || type == typeof(DateTime) || type == typeof(DateTimeOffset)
           || type == typeof(TimeSpan) || type == typeof(Guid) || type == typeof(DateOnly) || type == typeof(TimeOnly);

    // UI objects and framework types are shown by type: serializing a Page or an ImageSource walks the
    // visual tree, and System types rarely say anything useful as JSON.
    static bool IsOpaque(Type type)
        => type.Namespace is { } ns && (ns.StartsWith("Microsoft.Maui", StringComparison.Ordinal) || ns.StartsWith("System", StringComparison.Ordinal))
           || typeof(Element).IsAssignableFrom(type)
           || typeof(IEnumerable).IsAssignableFrom(type);
}

/// <summary>Result of the <c>stack</c> tool.</summary>
/// <param name="Shell">The Shell type.</param>
/// <param name="Location">Shell's current URI.</param>
/// <param name="Pages">The navigation stack from the root, then the modal stack.</param>
public sealed record NavigationStack(string Shell, string? Location, IReadOnlyList<PageSummary> Pages);

/// <summary>A page in the navigation stack.</summary>
/// <param name="Page">The page type.</param>
/// <param name="ViewModel">The ViewModel type bound to it.</param>
/// <param name="Route">The route it was created for.</param>
/// <param name="Title">The page title.</param>
/// <param name="Modal">True when the page is on the modal stack.</param>
/// <param name="Properties">The ViewModel's public properties, when asked for.</param>
public sealed record PageSummary(string Page, string? ViewModel, string? Route, string? Title, bool Modal, IReadOnlyDictionary<string, string?>? Properties);

/// <summary>A route declared in AppShell (a tab, flyout item or content).</summary>
/// <param name="Route">The content's route.</param>
/// <param name="Uri">The absolute URI that selects it.</param>
/// <param name="Title">Its title.</param>
/// <param name="Container">The Shell item type: <c>TabBar</c>, <c>FlyoutItem</c> or <c>ShellItem</c>.</param>
/// <param name="Current">True for the content showing now.</param>
public sealed record ShellRoute(string? Route, string Uri, string? Title, string Container, bool Current);
