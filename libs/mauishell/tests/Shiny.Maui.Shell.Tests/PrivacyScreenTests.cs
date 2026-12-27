using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Shiny.Infrastructure;
using Shouldly;

namespace Shiny.Maui.Shell.Tests;


/// <summary>
/// The platform-neutral half of <see cref="PrivacyScreen"/>. The overlays themselves are native
/// (UIKit / Android views) and are exercised in the Sample on a device.
/// </summary>
public class PrivacyScreenTests
{
    [Theory]
    [InlineData("logo.png", "logo")]
    [InlineData("logo.svg", "logo")]
    [InlineData("logo", "logo")]
    [InlineData(" brand_mark.png ", "brand_mark")]
    [InlineData(null, null)]
    [InlineData("", null)]
    public void NativeImageName_DropsTheExtension(string? image, string? expected)
        => PrivacyScreen.GetNativeImageName(image).ShouldBe(expected);


    [Fact]
    public void UsePrivacyScreen_RegistersOnce_AndLastOptionsWin()
    {
        var builder = MauiApp.CreateBuilder(false);
        var app = new ShinyAppBuilder(builder);
        app.UsePrivacyScreen(x => x.Image = "first.png");
        app.UsePrivacyScreen(x => x.Image = "second.png");
        builder.Services.AddLogging();

        var sp = builder.Services.BuildServiceProvider();
        sp.GetServices<IPrivacyScreen>().ShouldHaveSingleItem().ShouldBeSameAs(sp.GetRequiredService<PrivacyScreen>());
        sp.GetRequiredService<PrivacyScreenOptions>().Image.ShouldBe("second.png");
    }


    [Fact]
    public void Enabled_StartsFromOptions_AndToggles()
    {
        var screen = new PrivacyScreen(NullLogger<PrivacyScreen>.Instance, new PrivacyScreenOptions { Enabled = false });

        screen.IsEnabled.ShouldBeFalse();
        screen.IsEnabled = true;
        screen.IsEnabled.ShouldBeTrue();
        screen.IsShowing.ShouldBeFalse();
    }


    [Fact]
    public void NotSupported_OnPlainDotNet()
        => new PrivacyScreen(NullLogger<PrivacyScreen>.Instance, new PrivacyScreenOptions()).IsSupported.ShouldBeFalse();


    // --- the overlay rules, over a fake native host --------------------------------------------------

    /// <summary>Windows grouped by scene, each covered or not - what UIKit / the activity would hold.</summary>
    sealed class FakeHost : IPrivacyOverlayHost
    {
        public List<PrivacySurface> Surfaces { get; } = new();
        public HashSet<object> Covered { get; } = new();
        public Dictionary<object, object?> ContentOn { get; } = new();
        public int Adds { get; private set; }

        public PrivacySurface Add(string window, string? scene = null, bool foreground = true)
        {
            var surface = new PrivacySurface(window, scene, foreground);
            this.Surfaces.Add(surface);
            return surface;
        }

        public void SetForeground(string scene, bool foreground)
        {
            for (var i = 0; i < this.Surfaces.Count; i++)
            {
                if (Equals(this.Surfaces[i].Group, scene))
                    this.Surfaces[i] = this.Surfaces[i] with { IsForeground = foreground };
            }
        }

        public IReadOnlyList<PrivacySurface> GetSurfaces() => this.Surfaces.ToList();
        public bool HasOverlay(PrivacySurface surface) => this.Covered.Contains(surface.Handle);

        public void AddOverlay(PrivacySurface surface, object? customContent)
        {
            this.Adds++;
            this.Covered.Add(surface.Handle);
            this.ContentOn[surface.Handle] = customContent;
        }

        public void RemoveOverlay(PrivacySurface surface)
        {
            this.Covered.Remove(surface.Handle);
            this.ContentOn.Remove(surface.Handle);
        }
    }


    sealed class ContentLog
    {
        public List<View> Created { get; } = new();
        public List<View> Released { get; } = new();
    }


    static (PrivacyOverlayController Controller, ContentLog Content) Controller(FakeHost host, bool customContent = false)
    {
        var log = new ContentLog();
        var controller = new PrivacyOverlayController(
            host,
            surface =>
            {
                if (!customContent)
                    return (null, null);

                var root = new Grid();
                log.Created.Add(root);
                return ($"native-{surface.Handle}", root);
            },
            root => log.Released.Add(root)
        );
        return (controller, log);
    }


    [Fact]
    public void ShowAll_CoversEverySurface_AndIsShowing()
    {
        var host = new FakeHost();
        host.Add("w1", "s1");
        host.Add("w2", "s2");
        var (overlay, _) = Controller(host);

        overlay.Show(PrivacyScope.All).ShouldBeTrue();

        host.Covered.ShouldBe(["w1", "w2"], ignoreOrder: true);
        overlay.IsShowing.ShouldBeTrue();
    }


    [Fact]
    public void Show_IsIdempotent_PerSurface()
    {
        // app-level and scene-level notifications both arrive on iOS - each window gets one overlay
        var host = new FakeHost();
        host.Add("w1", "s1");
        var (overlay, _) = Controller(host);

        overlay.Show(PrivacyScope.All).ShouldBeTrue();
        overlay.Show(PrivacyScope.Of("s1")).ShouldBeFalse();
        overlay.Show(PrivacyScope.All).ShouldBeFalse();

        host.Adds.ShouldBe(1);
    }


    [Fact]
    public void ShowScene_CoversOnlyThatScenesWindows()
    {
        var host = new FakeHost();
        host.Add("a1", "A");
        host.Add("a2", "A");
        host.Add("b1", "B");
        var (overlay, _) = Controller(host);

        overlay.Show(PrivacyScope.Of("A"));

        host.Covered.ShouldBe(["a1", "a2"], ignoreOrder: true);
    }


    [Fact]
    public void HideScene_UncoversOnlyThatScene_AndStillShowingWhileAnotherIsCovered()
    {
        var host = new FakeHost();
        host.Add("a1", "A");
        host.Add("b1", "B");
        var (overlay, _) = Controller(host);
        overlay.Show(PrivacyScope.All);

        overlay.Hide(PrivacyScope.Of("A"));

        host.Covered.ShouldBe(["b1"]);
        overlay.IsShowing.ShouldBeTrue();

        overlay.Hide(PrivacyScope.Of("B"));
        overlay.IsShowing.ShouldBeFalse();
    }


    [Fact]
    public void iPadTwoWindows_BackgroundingOne_NeverCoversTheOther()
    {
        // Window A goes to the background while B stays in use. Only A is covered, and when the
        // app-level "became active" arrives, the scene still in the background keeps its cover.
        var host = new FakeHost();
        host.Add("a", "A");
        host.Add("b", "B");
        var (overlay, _) = Controller(host);

        host.SetForeground("A", false);
        overlay.Show(PrivacyScope.Of("A"));            // UIScene.WillDeactivate (A)
        host.Covered.ShouldBe(["a"]);

        overlay.Hide(PrivacyScope.Foreground);          // UIApplication.DidBecomeActive
        host.Covered.ShouldBe(["a"], "A is still in the background");

        host.SetForeground("A", true);
        overlay.Hide(PrivacyScope.Of("A"));             // UIScene.DidActivate (A)
        host.Covered.ShouldBeEmpty();
        overlay.IsShowing.ShouldBeFalse();
    }


    [Fact]
    public void WholeAppBack_UncoversEveryForegroundScene_WhateverOrderUIKitUpdatesStates()
    {
        // App became active while one scene still reports ForegroundInactive - it is visible, so
        // it is uncovered; an overlay must never outlive the app coming back.
        var host = new FakeHost();
        host.Add("a", "A");
        host.Add("b", "B");
        var (overlay, _) = Controller(host);
        overlay.Show(PrivacyScope.All);                 // UIApplication.WillResignActive

        overlay.Hide(PrivacyScope.Foreground);

        host.Covered.ShouldBeEmpty();
        overlay.IsShowing.ShouldBeFalse();
    }


    [Fact]
    public void NullScene_MeansEverySurface()
    {
        // a scene notification without a UIWindowScene object
        var host = new FakeHost();
        host.Add("a", "A");
        host.Add("b", "B");
        var (overlay, _) = Controller(host);

        overlay.Show(PrivacyScope.Of(null));

        host.Covered.Count.ShouldBe(2);
    }


    [Fact]
    public void Disabled_ShowsNothing_ButStillHides()
    {
        var host = new FakeHost();
        host.Add("w");
        var (overlay, _) = Controller(host);
        overlay.Show(PrivacyScope.All);

        overlay.Enabled = false;
        overlay.Show(PrivacyScope.All).ShouldBeFalse();
        overlay.Hide(PrivacyScope.All);
        host.Covered.ShouldBeEmpty();

        overlay.Show(PrivacyScope.All).ShouldBeFalse();
        host.Covered.ShouldBeEmpty();
    }


    [Fact]
    public void NoSurfaces_IsNotShowing()
    {
        // no activity yet, no connected scene
        var (overlay, _) = Controller(new FakeHost());

        overlay.Show(PrivacyScope.All).ShouldBeFalse();
        overlay.IsShowing.ShouldBeFalse();
    }


    [Fact]
    public void CustomContent_IsBuiltPerSurface_AndReleasedWhenThatSurfaceIsUncovered()
    {
        var host = new FakeHost();
        host.Add("a", "A");
        host.Add("b", "B");
        var (overlay, content) = Controller(host, customContent: true);

        overlay.Show(PrivacyScope.All);
        content.Created.Count.ShouldBe(2);
        host.ContentOn["a"].ShouldBe("native-a");

        overlay.Hide(PrivacyScope.Of("A"));
        content.Released.ShouldHaveSingleItem().ShouldBeSameAs(content.Created[0]);

        overlay.Hide(PrivacyScope.All);
        content.Released.Count.ShouldBe(2);
    }


    [Fact]
    public void CustomContent_EveryTripToTheBackground_IsReleased()
    {
        // the leak: a new native view graph per background cycle, never disconnected
        var host = new FakeHost();
        host.Add("w");
        var (overlay, content) = Controller(host, customContent: true);

        for (var i = 0; i < 5; i++)
        {
            overlay.Show(PrivacyScope.All);
            overlay.Hide(PrivacyScope.All);
        }

        content.Created.Count.ShouldBe(5);
        content.Released.ShouldBe(content.Created);
    }


    [Fact]
    public void CustomContent_OfASurfaceThatWentAway_IsReleasedOnceNothingIsShowing()
    {
        // a window closed (or activity destroyed) while covered is never listed again
        var host = new FakeHost();
        var gone = host.Add("gone", "G");
        host.Add("stays", "S");
        var (overlay, content) = Controller(host, customContent: true);
        overlay.Show(PrivacyScope.All);

        host.Surfaces.Remove(gone);
        host.Covered.Remove("gone");
        overlay.Hide(PrivacyScope.All);

        overlay.IsShowing.ShouldBeFalse();
        content.Released.Count.ShouldBe(2);
    }


    [Fact]
    public void NoCustomContent_ReleasesNothing()
    {
        var host = new FakeHost();
        host.Add("w");
        var (overlay, content) = Controller(host);

        overlay.Show(PrivacyScope.All);
        overlay.Hide(PrivacyScope.All);

        content.Released.ShouldBeEmpty();
        host.Adds.ShouldBe(1);
    }


    // --- PrivacyScreen over the fake host ------------------------------------------------------------

    [Fact]
    public void TurningItOff_LiftsTheOverlayThatIsUp()
    {
        var host = new FakeHost();
        host.Add("w");
        var screen = new PrivacyScreen(NullLogger<PrivacyScreen>.Instance, new PrivacyScreenOptions(), host);
        screen.Overlay.Show(PrivacyScope.All);
        screen.IsShowing.ShouldBeTrue();

        screen.IsEnabled = false;   // the main thread runs inline in tests

        host.Covered.ShouldBeEmpty();
        screen.IsShowing.ShouldBeFalse();
    }


    [Fact]
    public void StartingDisabled_NeverShows_UntilTurnedOn()
    {
        var host = new FakeHost();
        host.Add("w");
        var screen = new PrivacyScreen(NullLogger<PrivacyScreen>.Instance, new PrivacyScreenOptions { Enabled = false }, host);

        screen.Overlay.Show(PrivacyScope.All).ShouldBeFalse();

        screen.IsEnabled = true;
        screen.Overlay.Show(PrivacyScope.All).ShouldBeTrue();
    }


    [Fact]
    public void BlockScreenshots_StartsFromOptions_AndToggles()
    {
        var screen = new PrivacyScreen(NullLogger<PrivacyScreen>.Instance, new PrivacyScreenOptions { BlockScreenshots = true }, new FakeHost());

        screen.BlockScreenshots.ShouldBeTrue();
        screen.BlockScreenshots = false;
        screen.BlockScreenshots.ShouldBeFalse();
    }


    [Fact]
    public void CustomContent_WithoutAWindow_FallsBackToColourAndImage()
    {
        // no MAUI window to build the view against (not initialized) - the overlay still goes up
        var host = new FakeHost();
        host.Add("w");
        var built = 0;
        var screen = new PrivacyScreen(
            NullLogger<PrivacyScreen>.Instance,
            new PrivacyScreenOptions { Content = () => { built++; return new Label(); } },
            host
        );

        screen.Overlay.Show(PrivacyScope.All).ShouldBeTrue();

        host.ContentOn["w"].ShouldBeNull();
        built.ShouldBe(0);
    }
}
