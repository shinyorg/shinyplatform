using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Text.RegularExpressions;

namespace Shiny.Maui.Shell.SourceGenerators;


/// <summary>
/// Build-time checks on navigation calls - the mistakes the string-based Shell API lets through:
/// a route spelled as a literal when a typed method exists (SHINY013), a literal that names no
/// route at all (SHINY014), and a typed navigation that never sets a required [ShellProperty]
/// (SHINY015).
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ShinyNavigationAnalyzer : DiagnosticAnalyzer
{
    internal static readonly DiagnosticDescriptor UseGeneratedMethod = new(
        "SHINY013",
        "Use the generated navigation method",
        "Route '{0}' has a generated method - use {1}() instead of a string so the route and its parameters are checked at compile time",
        "ShinyMauiShell",
        DiagnosticSeverity.Info,
        isEnabledByDefault: true
    );

    internal static readonly DiagnosticDescriptor UnknownRoute = new(
        "SHINY014",
        "Unknown route",
        "'{0}' is not a known route - it is not on any [ShellMap], not mapped with Add<TPage, TViewModel>(), not registered with Routing.RegisterRoute and not declared in Shell XAML",
        "ShinyMauiShell",
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        customTags: WellKnownDiagnosticTags.CompilationEnd
    );

    internal static readonly DiagnosticDescriptor RequiredPropertyNotSet = new(
        "SHINY015",
        "Required route property not set",
        "Navigating to '{0}' never sets required [ShellProperty] {1}{2}",
        "ShinyMauiShell",
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true
    );

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics
        => ImmutableArray.Create(UseGeneratedMethod, UnknownRoute, RequiredPropertyNotSet);


    // Shell XAML: <ShellContent Route="home" />, <Tab Route="..."/>, <ShellItem Route="..."/> and friends.
    // Route="x", Route='x' and Routing.Route="x". A value starting with '{' is a markup extension
    // whose route cannot be known here.
    static readonly Regex XamlRoute = new("\\bRoute\\s*=\\s*(?:\"([^\"]*)\"|'([^']*)')", RegexOptions.Compiled);


    public override void Initialize(AnalysisContext context)
    {
        // The generator's own output calls NavigateTo<T>(x => ...) with every value assigned - and
        // anything else generated is not the user's to fix.
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(Start);
    }


    static void Start(CompilationStartAnalysisContext context)
    {
        var compilation = context.Compilation;
        var navigator = compilation.GetTypeByMetadataName("Shiny.INavigator");
        if (navigator == null)
            return;

        var builder = compilation.GetTypeByMetadataName("Shiny.INavigationBuilder");
        var appBuilder = compilation.GetTypeByMetadataName("Shiny.ShinyAppBuilder");
        var routing = compilation.GetTypeByMetadataName("Microsoft.Maui.Controls.Routing");
        var queryAttributable = compilation.GetTypeByMetadataName("Microsoft.Maui.Controls.IQueryAttributable");

        context.Options.AnalyzerConfigOptionsProvider.GlobalOptions.TryGetValue("build_property.ShinyMauiShell_GenerateNavExtensions", out var navValue);
        var generated = !string.Equals(navValue, "false", StringComparison.OrdinalIgnoreCase);

        var maps = FindShellMaps(compilation.Assembly.GlobalNamespace);

        // A referenced project that uses Shiny MAUI Shell (a feature module) contributes routes the
        // analyzer cannot see - it may register them in code - so the unknown-route check stands down.
        var hasModules = compilation.SourceModule.ReferencedAssemblySymbols
            .Where(x => !x.Name.StartsWith("Shiny.Maui.Shell", StringComparison.Ordinal))
            .Any(x => x.Modules.SelectMany(m => m.ReferencedAssemblies).Any(r => r.Name == "Shiny.Maui.Shell"));
        var openWorld = hasModules ? 1 : 0;
        var byRoute = new Dictionary<string, MapInfo>(StringComparer.Ordinal);
        foreach (var map in maps.Where(x => !byRoute.ContainsKey(x.Route)))
            byRoute[map.Route] = map;

        var byViewModel = new Dictionary<ISymbol, MapInfo>(SymbolEqualityComparer.Default);
        foreach (var map in maps.Where(x => !byViewModel.ContainsKey(x.ViewModel)))
            byViewModel[map.ViewModel] = map;

        // Routes registered by hand are only known once every invocation has been seen, so the
        // unknown-route check waits for the end of the compilation; the other two report live.
        var handRoutes = new ConcurrentDictionary<string, byte>(StringComparer.Ordinal);
        var literals = new ConcurrentBag<(string Route, Location Location)>();

        void KnowRoute(IOperation? value)
        {
            if (value?.ConstantValue is { HasValue: true, Value: string route })
                handRoutes.TryAdd(route, 0);
            else
                Interlocked.Exchange(ref openWorld, 1); // computed at runtime - any route could exist
        }

        // ShellContent { Route = "x" } / item.Route = "x" in C#.
        var shellItem = compilation.GetTypeByMetadataName("Microsoft.Maui.Controls.BaseShellItem");
        context.RegisterOperationAction(ctx =>
        {
            var assignment = (ISimpleAssignmentOperation)ctx.Operation;
            if (assignment.Target is IPropertyReferenceOperation { Property.Name: "Route" } property &&
                shellItem != null &&
                InheritsFrom(property.Property.ContainingType, shellItem))
            {
                KnowRoute(assignment.Value);
            }
        }, OperationKind.SimpleAssignment);

        context.RegisterOperationAction(ctx =>
        {
            var invocation = (IInvocationOperation)ctx.Operation;
            var method = invocation.TargetMethod;
            var container = method.ContainingType?.OriginalDefinition;

            if (container == null)
                return;

            if (SymbolEqualityComparer.Default.Equals(container, appBuilder) && method.Name == "Add" && method.TypeArguments.Length == 2)
            {
                var routeArgument = FindArgument(invocation, "route");
                if (routeArgument == null || routeArgument.ArgumentKind == ArgumentKind.DefaultValue || routeArgument.Value.ConstantValue is { HasValue: true, Value: null })
                    handRoutes.TryAdd(method.TypeArguments[0].Name, 0);
                else
                    KnowRoute(routeArgument.Value);
                return;
            }

            if (SymbolEqualityComparer.Default.Equals(container, routing) && method.Name is "RegisterRoute" or "SetRoute")
            {
                KnowRoute(FindArgument(invocation, method.Name == "SetRoute" ? "value" : "route")?.Value);
                return;
            }

            var isNavigator = SymbolEqualityComparer.Default.Equals(container, navigator) || ImplementsInterface(container, navigator);
            var isBuilder = builder != null && (SymbolEqualityComparer.Default.Equals(container, builder) || ImplementsInterface(container, builder));
            if (!isNavigator && !isBuilder)
                return;

            // String routes: NavigateTo("x") and builder.Add("x").
            var stringRouteMethod = (isNavigator && method.Name == "NavigateTo") || (isBuilder && method.Name == "Add");
            if (stringRouteMethod && !method.IsGenericMethod)
            {
                var argument = FindArgument(invocation, method.Parameters.FirstOrDefault()?.Name);
                if (argument?.Value.ConstantValue is { HasValue: true, Value: string literal })
                {
                    var location = argument.Syntax.GetLocation();
                    literals.Add((literal, location));

                    if (generated && TryGetSingleRoute(literal, out var single, out var absolute) && byRoute.TryGetValue(single, out var map))
                    {
                        var suggestion = isNavigator
                            ? $"NavigateTo{map.GeneratedName}" + (absolute ? " (with relativeNavigation: false)" : "")
                            : $"Add{map.GeneratedName}";

                        ctx.ReportDiagnostic(Diagnostic.Create(UseGeneratedMethod, location, single, suggestion));
                    }
                }
                return;
            }

            // Typed navigation: NavigateTo<T>, NavigateForResult<T, R>, ShowDialog<T, R>, builder.Add<T>.
            var typedMethod = isNavigator
                ? method.Name is "NavigateTo" or "NavigateForResult" or "ShowDialog"
                : method.Name == "Add";
            if (!typedMethod || !method.IsGenericMethod || method.TypeArguments.Length == 0)
                return;

            var viewModel = method.TypeArguments[0].OriginalDefinition;
            if (!byViewModel.TryGetValue(viewModel, out var target) || target.Required.Length == 0)
                return;

            // Shell hands navigation args to an IQueryAttributable ViewModel, which can fill the
            // property itself - there is no telling from here which keys it reads.
            if (HasArgs(invocation) && ImplementsInterface((INamedTypeSymbol)viewModel, queryAttributable))
                return;

            var configure = FindArgument(invocation, "configure");
            var assigned = GetAssignedProperties(configure);
            if (assigned == null)
                return; // a method group or variable - whatever it sets is not visible from here

            var missing = target.Required.Where(x => !assigned.Contains(x)).ToList();
            if (missing.Count == 0)
                return;

            var hint = generated
                ? isNavigator
                    ? method.Name switch
                    {
                        "ShowDialog" => $" - use Show{target.GeneratedName}Dialog(...), which takes them as parameters",
                        "NavigateForResult" => $" - use NavigateTo{target.GeneratedName}ForResult(...), which takes them as parameters",
                        _ => $" - use NavigateTo{target.GeneratedName}(...), which takes them as parameters"
                    }
                    : $" - use Add{target.GeneratedName}(...), which takes them as parameters"
                : " - set them in the configure callback";

            ctx.ReportDiagnostic(Diagnostic.Create(
                RequiredPropertyNotSet,
                invocation.Syntax.GetLocation(),
                target.Route,
                string.Join(", ", missing),
                hint
            ));
        }, OperationKind.Invocation);

        context.RegisterCompilationEndAction(ctx =>
        {
            // Without the Shell XAML a route declared there looks unknown - say nothing rather than
            // flag every //route in an app whose XAML the analyzer cannot read.
            var xamlFiles = ctx.Options.AdditionalFiles.Where(x => x.Path.EndsWith(".xaml", StringComparison.OrdinalIgnoreCase)).ToList();
            if (xamlFiles.Count == 0)
                return;

            // Somewhere a route is decided at runtime or in code this compilation cannot see - any
            // literal could be valid, and a false warning breaks a TreatWarningsAsErrors build.
            if (Volatile.Read(ref openWorld) == 1)
                return;

            var known = new HashSet<string>(StringComparer.Ordinal);
            foreach (var route in byRoute.Keys)
                known.Add(route);
            foreach (var route in handRoutes.Keys)
                known.Add(route);

            var texts = xamlFiles
                .Select(x => x.GetText(ctx.CancellationToken)?.ToString())
                .Where(x => x != null);

            var xamlRoutes = texts
                .SelectMany(x => XamlRoute.Matches(x!).Cast<Match>())
                .Select(x => (x.Groups[1].Success ? x.Groups[1].Value : x.Groups[2].Value).Trim())
                .ToList();

            if (xamlRoutes.Any(x => x.StartsWith("{", StringComparison.Ordinal)))
                return; // Route="{Binding ...}" / "{x:Static ...}"

            foreach (var route in xamlRoutes)
                known.Add(route);

            foreach (var (literal, location) in literals)
            {
                var unknown = GetRouteSegments(literal).FirstOrDefault(x => !known.Contains(x));
                if (unknown != null)
                    ctx.ReportDiagnostic(Diagnostic.Create(UnknownRoute, location, unknown));
            }
        });
    }


    /// <summary>
    /// A literal that is exactly one route - "detail" or "//detail" - with no query string and no
    /// pops. Anything more involved has no single generated equivalent.
    /// </summary>
    static bool TryGetSingleRoute(string literal, out string route, out bool absolute)
    {
        absolute = literal.StartsWith("//", StringComparison.Ordinal);
        route = absolute ? literal.Substring(2) : literal;

        return route.Length > 0 &&
               route.IndexOfAny(new[] { '/', '?', '#', '.' }) < 0;
    }


    /// <summary>The route names a literal walks through - pops, empty segments and the query string removed.</summary>
    static IEnumerable<string> GetRouteSegments(string literal)
    {
        var value = literal;
        var query = value.IndexOfAny(new[] { '?', '#' });
        if (query >= 0)
            value = value.Substring(0, query);

        return value
            .Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries)
            .Select(x => x.Trim())
            .Where(x => x.Length > 0 && x != ".." && x != ".");
    }


    /// <summary>
    /// The properties a configure lambda assigns on its parameter. Null when the argument is not
    /// a lambda the analyzer can see into; empty when it is absent or a null literal.
    /// </summary>
    static HashSet<string>? GetAssignedProperties(IArgumentOperation? argument)
    {
        var assigned = new HashSet<string>(StringComparer.Ordinal);
        if (argument == null || argument.ArgumentKind == ArgumentKind.DefaultValue)
            return assigned;

        var value = Unwrap(argument.Value);
        if (value.ConstantValue is { HasValue: true, Value: null })
            return assigned;

        if (value is not IAnonymousFunctionOperation lambda)
            return null;

        var parameter = lambda.Symbol.Parameters.FirstOrDefault();
        if (parameter == null)
            return assigned;

        bool IsParameter(IOperation? op)
            => op != null && Unwrap(op) is IParameterReferenceOperation reference &&
               SymbolEqualityComparer.Default.Equals(reference.Parameter, parameter);

        var operations = lambda.Body.Descendants().ToList();

        // x.Init(id), Helper(x) - the ViewModel went somewhere that can set anything. Unknowable,
        // so say nothing rather than claim a property is missing.
        var escapes = operations.Any(op => op switch
        {
            IInvocationOperation call => IsParameter(call.Instance) || call.Arguments.Any(a => IsParameter(a.Value)),
            IObjectCreationOperation creation => creation.Arguments.Any(a => IsParameter(a.Value)),
            _ => false
        });
        if (escapes)
            return null;

        var targets = operations
            .OfType<IAssignmentOperation>()
            .SelectMany(x => x is IDeconstructionAssignmentOperation { Target: ITupleOperation tuple }
                ? Flatten(tuple)
                : new[] { x.Target });

        foreach (var property in targets.OfType<IPropertyReferenceOperation>().Where(x => IsParameter(x.Instance)))
            assigned.Add(property.Property.Name);

        return assigned;
    }


    /// <summary>The elements of a deconstruction target - (x.A, (x.B, x.C)) - nested tuples included.</summary>
    static IEnumerable<IOperation> Flatten(ITupleOperation tuple)
        => tuple.Elements.SelectMany(x => x is ITupleOperation inner ? Flatten(inner) : new[] { x });


    static bool InheritsFrom(INamedTypeSymbol? type, INamedTypeSymbol baseType)
    {
        var current = type;
        while (current != null && !SymbolEqualityComparer.Default.Equals(current.OriginalDefinition, baseType))
            current = current.BaseType;

        return current != null;
    }


    static IOperation Unwrap(IOperation operation)
    {
        var current = operation;
        while (true)
        {
            switch (current)
            {
                case IConversionOperation conversion:
                    current = conversion.Operand;
                    break;
                case IDelegateCreationOperation creation:
                    current = creation.Target;
                    break;
                default:
                    return current;
            }
        }
    }


    /// <summary>Whether a <c>params</c> args argument was passed with at least one value.</summary>
    static bool HasArgs(IInvocationOperation invocation)
    {
        var args = FindArgument(invocation, "args");
        if (args == null || args.ArgumentKind == ArgumentKind.DefaultValue)
            return false;

        return Unwrap(args.Value) switch
        {
            IArrayCreationOperation array => array.Initializer?.ElementValues.Length > 0,
            // anything else (a collection expression, a variable) may hold values - assume it does
            _ => true
        };
    }


    static IArgumentOperation? FindArgument(IInvocationOperation invocation, string? parameterName)
    {
        if (parameterName == null)
            return null;

        return invocation.Arguments.FirstOrDefault(x => x.Parameter?.Name == parameterName);
    }


    static string? GetStringArgument(IInvocationOperation invocation, string parameterName)
    {
        var argument = FindArgument(invocation, parameterName);
        if (argument == null || argument.ArgumentKind == ArgumentKind.DefaultValue)
            return null;

        return argument.Value.ConstantValue is { HasValue: true, Value: string s } ? s : null;
    }


    static bool ImplementsInterface(INamedTypeSymbol type, INamedTypeSymbol? iface)
        => iface != null && type.AllInterfaces.Any(x => SymbolEqualityComparer.Default.Equals(x.OriginalDefinition, iface));


    static List<MapInfo> FindShellMaps(INamespaceSymbol root)
    {
        var result = new List<MapInfo>();
        var stack = new Stack<INamespaceOrTypeSymbol>();
        stack.Push(root);

        while (stack.Count > 0)
        {
            var current = stack.Pop();
            foreach (var member in current.GetMembers())
            {
                if (member is INamespaceSymbol ns)
                {
                    stack.Push(ns);
                }
                else if (member is INamedTypeSymbol type)
                {
                    stack.Push(type);

                    var map = ToMapInfo(type);
                    if (map != null)
                        result.Add(map);
                }
            }
        }
        return result;
    }


    static MapInfo? ToMapInfo(INamedTypeSymbol type)
    {
        var attr = type.GetAttributes().FirstOrDefault(x =>
            x.AttributeClass is { Name: "ShellMapAttribute", IsGenericType: true } &&
            x.AttributeClass.ContainingNamespace?.ToDisplayString() == "Shiny"
        );
        if (attr == null)
            return null;

        var page = attr.AttributeClass!.TypeArguments[0];
        var route = attr.ConstructorArguments.Length > 0 && attr.ConstructorArguments[0].Value is string r ? r : null;
        var generatedName = route ?? page.Name.Replace("Page", "");

        // Mirrors the generator: only publicly settable properties are route parameters.
        var required = type
            .GetMembers()
            .OfType<IPropertySymbol>()
            .Where(x =>
                x.GetMethod?.DeclaredAccessibility == Accessibility.Public &&
                x.SetMethod?.DeclaredAccessibility == Accessibility.Public
            )
            .Select(x => (Property: x, Attribute: x.GetAttributes().FirstOrDefault(a => a.AttributeClass?.Name == "ShellPropertyAttribute")))
            .Where(x => x.Attribute != null && IsRequired(x.Attribute))
            .Select(x => x.Property.Name)
            .ToList();

        return new MapInfo(type, route ?? page.Name, generatedName, required.ToImmutableArray());
    }


    static bool IsRequired(AttributeData shellProperty)
        => shellProperty.ConstructorArguments.Length > 1 && shellProperty.ConstructorArguments[1].Value is bool b
            ? b
            : shellProperty.NamedArguments.FirstOrDefault(x => x.Key == "required").Value.Value as bool? ?? true;


    sealed record MapInfo(INamedTypeSymbol ViewModel, string Route, string GeneratedName, ImmutableArray<string> Required);
}
