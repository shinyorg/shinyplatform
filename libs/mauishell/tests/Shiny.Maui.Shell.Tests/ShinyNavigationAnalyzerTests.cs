using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;
using Shiny.Maui.Shell.SourceGenerators;
using Shouldly;

namespace Shiny.Maui.Shell.Tests;


public class ShinyNavigationAnalyzerTests
{
    const string Stubs = @"
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Microsoft.Maui.Controls
{
    public class Page { }
    public interface IQueryAttributable { void ApplyQueryAttributes(IDictionary<string, object> query); }
    public class Element { }
    public static class Routing
    {
        public static void RegisterRoute(string route, Type type) { }
        public static void SetRoute(Element obj, string value) { }
    }
    public class BaseShellItem : Element { public string Route { get; set; } }
    public class ShellContent : BaseShellItem { }
}

namespace Shiny
{
    [AttributeUsage(AttributeTargets.Class)]
    public sealed class ShellMapAttribute<TPage> : Attribute
    {
        public ShellMapAttribute(string route = null, bool registerRoute = true, string description = null, string[] appLinks = null) { }
    }

    [AttributeUsage(AttributeTargets.Property)]
    public sealed class ShellPropertyAttribute : Attribute
    {
        public ShellPropertyAttribute(string description = null, bool required = true) { }
    }

    public interface IDialogAware<out T> { event EventHandler<T> Completed; event EventHandler Cancelled; }
    public readonly struct DialogResult<T> { }

    public interface INavigationBuilder
    {
        INavigationBuilder Add<TViewModel>() where TViewModel : class;
        INavigationBuilder Add<TViewModel>(Action<TViewModel> configure) where TViewModel : class;
        INavigationBuilder Add(string routeName);
        Task<bool> Navigate(bool bypassInterceptors = false, CancellationToken cancellationToken = default);
    }

    public interface INavigator
    {
        INavigationBuilder CreateBuilder(bool fromRoot = false);
        Task<bool> NavigateTo(string route, bool relativeNavigation = true, bool bypassInterceptors = false, CancellationToken cancellationToken = default, params (string Key, object Value)[] args);
        Task<bool> NavigateTo<TViewModel>(Action<TViewModel> configure = null, bool relativeNavigation = true, bool bypassInterceptors = false, CancellationToken cancellationToken = default, params (string Key, object Value)[] args);
        Task<DialogResult<T>> ShowDialog<TViewModel, T>(Action<TViewModel> configure = null, CancellationToken cancellationToken = default) where TViewModel : class, IDialogAware<T>;
        Task<DialogResult<T>> NavigateForResult<TViewModel, T>(Action<TViewModel> configure = null, bool bypassInterceptors = false, CancellationToken cancellationToken = default) where TViewModel : class, IDialogAware<T>;
    }

    public sealed class ShinyAppBuilder
    {
        public ShinyAppBuilder Add<TPage, TViewModel>(string route = null, bool registerRoute = true) => this;
    }
}

namespace TestApp
{
    using Shiny;

    public class DetailPage : Microsoft.Maui.Controls.Page { }
    public class HomePage : Microsoft.Maui.Controls.Page { }
    public class PickPage : Microsoft.Maui.Controls.Page { }
    public class ManualPage : Microsoft.Maui.Controls.Page { }

    [ShellMap<DetailPage>(""detail"")]
    public class DetailViewModel
    {
        [ShellProperty] public int Id { get; set; }
        [ShellProperty(required: false)] public string Tab { get; set; }
        [ShellProperty(""desc"", false)] public string Other { get; set; }
    }

    [ShellMap<HomePage>]
    public class HomeViewModel { }

    [ShellMap<PickPage>(""pick"")]
    public class PickViewModel : IDialogAware<string>
    {
        public event EventHandler<string> Completed;
        public event EventHandler Cancelled;
        [ShellProperty] public string Title { get; set; }
    }

    public class ManualViewModel { }

    [ShellMap<ManualPage>(""query"")]
    public class QueryViewModel : Microsoft.Maui.Controls.IQueryAttributable
    {
        [ShellProperty] public string Text { get; set; }
        public void ApplyQueryAttributes(IDictionary<string, object> query) { }
    }
}
";

    sealed class InMemoryAdditionalText(string path, string text) : AdditionalText
    {
        public override string Path => path;
        public override SourceText GetText(CancellationToken cancellationToken = default) => SourceText.From(text);
    }


    static Task<ImmutableArray<Diagnostic>> Analyze(
        string body,
        string? xaml = "<Shell><ShellContent Route=\"main\" /><ShellContent Route=\"home\" /></Shell>",
        params (string Key, string Value)[] buildProperties
    ) => Analyze(body, xaml, [], buildProperties);


    static async Task<ImmutableArray<Diagnostic>> Analyze(
        string body,
        string? xaml,
        MetadataReference[] extraReferences,
        params (string Key, string Value)[] buildProperties
    )
    {
        var source = Stubs + @"
namespace TestApp
{
    using Shiny;
    using System.Threading.Tasks;

    public class Calls
    {
        public async Task Run(INavigator navigator, ShinyAppBuilder app)
        {
" + body + @"
        }
    }
}";
        var tree = CSharpSyntaxTree.ParseText(source, new CSharpParseOptions(LanguageVersion.Latest));
        var references = AppDomain.CurrentDomain.GetAssemblies()
            .Where(a => !a.IsDynamic && !string.IsNullOrWhiteSpace(a.Location))
            .Select(a => MetadataReference.CreateFromFile(a.Location))
            .Cast<MetadataReference>()
            .Concat(extraReferences)
            .ToList();

        var compilation = CSharpCompilation.Create(
            "TestAssembly",
            [tree],
            references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary)
        );

        var errors = compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToList();
        errors.ShouldBeEmpty(string.Join("\n", errors));

        var additional = xaml == null
            ? ImmutableArray<AdditionalText>.Empty
            : ImmutableArray.Create<AdditionalText>(new InMemoryAdditionalText("/app/AppShell.xaml", xaml));

        var options = new AnalyzerOptions(
            additional,
            new MockAnalyzerConfigOptionsProvider(buildProperties.ToDictionary(x => "build_property." + x.Key, x => x.Value))
        );

        var withAnalyzers = compilation.WithAnalyzers([new ShinyNavigationAnalyzer()], options);
        return await withAnalyzers.GetAnalyzerDiagnosticsAsync();
    }


    static List<Diagnostic> Of(ImmutableArray<Diagnostic> diagnostics, string id) => diagnostics.Where(x => x.Id == id).ToList();


    [Fact]
    public async Task StringRoute_WithGeneratedMethod_SuggestsIt()
    {
        var d = await Analyze(@"await navigator.NavigateTo(""detail"");");

        var diagnostic = Of(d, "SHINY013").ShouldHaveSingleItem();
        diagnostic.GetMessage().ShouldContain("NavigateTodetail()", Case.Sensitive);
    }


    [Fact]
    public async Task AbsoluteStringRoute_SuggestsGeneratedMethodWithRelativeFalse()
    {
        var d = await Analyze(@"await navigator.NavigateTo(""//HomePage"");", "<ShellContent Route=\"x\" />");

        Of(d, "SHINY013").ShouldHaveSingleItem().GetMessage().ShouldContain("NavigateToHome (with relativeNavigation: false)", Case.Sensitive);
    }


    [Fact]
    public async Task BuilderStringRoute_SuggestsBuilderMethod()
    {
        var d = await Analyze(@"await navigator.CreateBuilder().Add(""detail"").Navigate();");

        Of(d, "SHINY013").ShouldHaveSingleItem().GetMessage().ShouldContain("Adddetail()", Case.Sensitive);
    }


    [Fact]
    public async Task StringRoute_WithQueryOrSeveralSegments_NoSuggestion()
    {
        var d = await Analyze(@"
            await navigator.NavigateTo(""detail?id=1"");
            await navigator.NavigateTo(""//main/detail"");
            await navigator.NavigateTo("".."");");

        Of(d, "SHINY013").ShouldBeEmpty();
    }


    [Fact]
    public async Task NavExtensionsDisabled_NoSuggestion()
    {
        var d = await Analyze(@"await navigator.NavigateTo(""detail"");", buildProperties: ("ShinyMauiShell_GenerateNavExtensions", "false"));

        Of(d, "SHINY013").ShouldBeEmpty();
    }


    [Fact]
    public async Task UnknownRoute_IsReported()
    {
        var d = await Analyze(@"await navigator.NavigateTo(""detial"");");

        Of(d, "SHINY014").ShouldHaveSingleItem().GetMessage().ShouldContain("'detial'");
    }


    [Fact]
    public async Task UnknownSegment_InAbsoluteRoute_IsReported()
    {
        var d = await Analyze(@"await navigator.NavigateTo(""//main/nope/detail?x=1"");");

        Of(d, "SHINY014").ShouldHaveSingleItem().GetMessage().ShouldContain("'nope'");
    }


    [Fact]
    public async Task KnownRoutes_FromEverySource_AreNotReported()
    {
        var d = await Analyze(@"
            app.Add<ManualPage, ManualViewModel>(""manual"");
            app.Add<ManualPage, ManualViewModel>();
            Microsoft.Maui.Controls.Routing.RegisterRoute(""registered"", typeof(object));
            await navigator.NavigateTo(""//main/home"");          // XAML
            await navigator.NavigateTo(""manual"");               // Add<,>(route)
            await navigator.NavigateTo(""ManualPage"");           // Add<,>() defaults to the page name
            await navigator.NavigateTo(""registered"");           // Routing.RegisterRoute
            await navigator.NavigateTo(""../detail"");            // ShellMap, after a pop
            await navigator.NavigateTo(""HomePage"");             // ShellMap without a route - the page name");

        Of(d, "SHINY014").ShouldBeEmpty();
    }


    [Fact]
    public async Task NoXamlVisible_UnknownRouteIsNotGuessed()
    {
        var d = await Analyze(@"await navigator.NavigateTo(""//somewhere"");", xaml: null);

        Of(d, "SHINY014").ShouldBeEmpty();
    }


    [Fact]
    public async Task TypedNavigation_WithoutRequiredProperty_IsReported()
    {
        var d = await Analyze(@"
            await navigator.NavigateTo<DetailViewModel>();
            await navigator.NavigateTo<DetailViewModel>(null);
            await navigator.NavigateTo<DetailViewModel>(x => x.Tab = ""a"");");

        var reported = Of(d, "SHINY015");
        reported.Count.ShouldBe(3);
        reported[0].GetMessage().ShouldContain("never sets required [ShellProperty] Id - use NavigateTodetail(...)", Case.Sensitive);
    }


    [Fact]
    public async Task TypedNavigation_SettingRequired_IsClean()
    {
        var d = await Analyze(@"
            await navigator.NavigateTo<DetailViewModel>(x => x.Id = 1);
            await navigator.NavigateTo<DetailViewModel>(x => { x.Id = 1; x.Tab = ""b""; });
            await navigator.NavigateTo<DetailViewModel>(configure: vm => vm.Id = 2, relativeNavigation: false);
            await navigator.NavigateTo<HomeViewModel>();");

        Of(d, "SHINY015").ShouldBeEmpty();
    }


    [Fact]
    public async Task QueryAttributable_WithArgs_IsNotGuessed()
    {
        var d = await Analyze(@"
            await navigator.NavigateTo<QueryViewModel>(args: (""Text"", ""hi""));
            await navigator.NavigateTo<QueryViewModel>();                       // no args - still reported
            await navigator.NavigateTo<DetailViewModel>(args: (""Id"", 1));     // not IQueryAttributable - still reported");

        var reported = Of(d, "SHINY015");
        reported.Count.ShouldBe(2);
        reported.Count(x => x.GetMessage().Contains("'query'")).ShouldBe(1);
        reported.Count(x => x.GetMessage().Contains("'detail'")).ShouldBe(1);
    }


    [Fact]
    public async Task TypedNavigation_ConfigureNotALambda_IsNotGuessed()
    {
        var d = await Analyze(@"
            System.Action<DetailViewModel> setup = x => x.Id = 1;
            await navigator.NavigateTo(setup);");

        Of(d, "SHINY015").ShouldBeEmpty();
    }


    [Fact]
    public async Task ResultAndDialogAndBuilder_AreChecked()
    {
        var d = await Analyze(@"
            await navigator.ShowDialog<PickViewModel, string>();
            await navigator.NavigateForResult<PickViewModel, string>();
            await navigator.CreateBuilder().Add<DetailViewModel>().Navigate();");

        var reported = Of(d, "SHINY015");
        reported.Count.ShouldBe(3, string.Join("\n", reported.Select(x => x.GetMessage())));
        reported.ShouldContain(x => x.GetMessage().Contains("ShowpickDialog(...)"));
        reported.ShouldContain(x => x.GetMessage().Contains("NavigateTopickForResult(...)"));
        reported.ShouldContain(x => x.GetMessage().Contains("Adddetail(...)"), string.Join("\n", reported.Select(x => x.GetMessage())));
    }


    // --- SHINY014 stands down whenever a route could exist that it cannot see ----------------------

    [Fact]
    public async Task RoutesSetInCode_AreKnown()
    {
        var d = await Analyze(@"
            var content = new Microsoft.Maui.Controls.ShellContent { Route = ""initialized"" };
            content.Route = ""assigned"";
            Microsoft.Maui.Controls.Routing.SetRoute(content, ""setroute"");
            await navigator.NavigateTo(""//initialized"");
            await navigator.NavigateTo(""//assigned"");
            await navigator.NavigateTo(""//setroute"");
            await navigator.NavigateTo(""nope"");");

        Of(d, "SHINY014").ShouldHaveSingleItem().GetMessage().ShouldContain("'nope'");
    }


    [Theory]
    [InlineData(@"var r = System.Environment.MachineName; Microsoft.Maui.Controls.Routing.RegisterRoute(r, typeof(object));")]
    [InlineData(@"var r = System.Environment.MachineName; app.Add<ManualPage, ManualViewModel>(r);")]
    [InlineData(@"var r = System.Environment.MachineName; new Microsoft.Maui.Controls.ShellContent { Route = r };")]
    [InlineData(@"var r = System.Environment.MachineName; Microsoft.Maui.Controls.Routing.SetRoute(new Microsoft.Maui.Controls.ShellContent(), r);")]
    public async Task ARouteComputedAtRuntime_SilencesTheUnknownRouteCheck(string registration)
    {
        var d = await Analyze(registration + @"
            await navigator.NavigateTo(""nope"");");

        Of(d, "SHINY014").ShouldBeEmpty();
    }


    [Fact]
    public async Task XamlMarkupExtensionRoute_SilencesTheUnknownRouteCheck()
    {
        var d = await Analyze(
            @"await navigator.NavigateTo(""nope"");",
            xaml: "<Shell><ShellContent Route=\"{x:Static local:Routes.Main}\" /></Shell>"
        );

        Of(d, "SHINY014").ShouldBeEmpty();
    }


    [Fact]
    public async Task XamlSingleQuotedAndAttachedRoutes_AreKnown()
    {
        var d = await Analyze(
            @"await navigator.NavigateTo(""//single/attached"");
              await navigator.NavigateTo(""nope"");",
            xaml: "<Shell><ShellContent Route='single' /><Tab Routing.Route=\"attached\" /></Shell>"
        );

        Of(d, "SHINY014").ShouldHaveSingleItem().GetMessage().ShouldContain("'nope'");
    }


    [Fact]
    public async Task AReferencedFeatureModule_SilencesTheUnknownRouteCheck()
    {
        // The module registers its routes in code the analyzer cannot see.
        var module = Compile(
            "Feature.Orders",
            "namespace Feature { public static class Module { public static System.Type Marker = typeof(Shiny.INavigator); } }",
            RealShell
        );

        var d = await Analyze(@"await navigator.NavigateTo(""orders"");", "<Shell />", [module]);

        Of(d, "SHINY014").ShouldBeEmpty();
    }


    [Fact]
    public async Task ShinysOwnPackages_AreNotFeatureModules()
    {
        var dialogs = Compile(
            "Shiny.Maui.Shell.FakeDialogs",
            "namespace Shiny { public static class Dialogs { public static System.Type Marker = typeof(Shiny.INavigator); } }",
            RealShell
        );

        var d = await Analyze(@"await navigator.NavigateTo(""nope"");", "<Shell />", [dialogs]);

        Of(d, "SHINY014").ShouldHaveSingleItem();
    }


    // already among the AppDomain references Analyze passes - a second "Shiny.Maui.Shell" would clash
    static readonly MetadataReference RealShell = MetadataReference.CreateFromFile(typeof(Shiny.INavigator).Assembly.Location);


    static MetadataReference Compile(string assemblyName, string source, params MetadataReference[] references)
    {
        var compilation = CSharpCompilation.Create(
            assemblyName,
            [CSharpSyntaxTree.ParseText(source)],
            references.Append(MetadataReference.CreateFromFile(typeof(object).Assembly.Location)),
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary)
        );
        using var stream = new MemoryStream();
        var emitted = compilation.Emit(stream);
        emitted.Success.ShouldBeTrue(string.Join("\n", emitted.Diagnostics));
        return MetadataReference.CreateFromImage(stream.ToArray());
    }


    // --- SHINY015 only reports what it can see ------------------------------------------------------

    [Fact]
    public async Task ConfigureHandingTheViewModelToAHelper_IsNotGuessed()
    {
        var d = await Analyze(@"
            void Fill(DetailViewModel vm) => vm.Id = 1;
            await navigator.NavigateTo<DetailViewModel>(x => Fill(x));
            await navigator.NavigateTo<DetailViewModel>(x => x.GetHashCode());");

        Of(d, "SHINY015").ShouldBeEmpty();
    }


    [Fact]
    public async Task Deconstruction_CountsAsSettingTheProperties()
    {
        var d = await Analyze(@"
            await navigator.NavigateTo<DetailViewModel>(x => (x.Id, x.Tab) = (1, ""a""));
            await navigator.NavigateTo<DetailViewModel>(x => (x.Tab, (x.Other, x.Id)) = (""a"", (""b"", 2)));");

        Of(d, "SHINY015").ShouldBeEmpty();
    }


    [Fact]
    public async Task UnrelatedCalls_InConfigure_StillReport()
    {
        // calls that never see the ViewModel cannot set its properties
        var d = await Analyze(@"
            await navigator.NavigateTo<DetailViewModel>(x => x.Tab = string.Concat(""a"", ""b""));");

        Of(d, "SHINY015").ShouldHaveSingleItem().GetMessage().ShouldContain("Id");
    }
}
