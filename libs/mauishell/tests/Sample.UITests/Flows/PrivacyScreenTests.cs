using Sample.UITests.DevFlow;
using Sample.UITests.Pages;

namespace Sample.UITests.Flows;

/// <summary>
/// IPrivacyScreen on a real device. Android is checked from outside the app - what Overview shows
/// and the window flags the system reports. iOS cannot open the app switcher without input to the
/// Simulator window, so the Sample sends itself the UIKit notifications instead and reports the
/// overlay it finds on its windows.
/// </summary>
public sealed class PrivacyScreenTests(AppFixture app) : UiTest(app)
{
    const string Page = "PrivacyDemoPage";

    // Where Overview draws the app's card, in fractions of the screen - below its header (which
    // Android paints in the theme colour even for a blank snapshot) and inside its edges.
    const double CardLeft = 0.2, CardTop = 0.2, CardRight = 0.8, CardBottom = 0.78;

    Adb Android => this.App.Device as Adb ?? throw new InvalidOperationException("Android only");


    async Task Open()
    {
        await new HomeList(this.Ui).Open("Privacy Screen");
        await this.Ui.WaitForPage(Page);
    }

    async Task Toggle(string automationId, bool on)
    {
        var toggle = (await this.Ui.Query(automationId: automationId)).Single();
        await this.Ui.SetProperty(toggle.Id, "IsToggled", on ? "true" : "false");
    }

    /// <summary>Leaves the app, reads the colours of its Overview card, and comes back.</summary>
    async Task<int> OverviewCardColours()
    {
        await this.Android.PressHome();
        await this.Android.OpenOverview();
        var screen = await this.Android.CaptureRaw();
        await this.Android.BringToFront();
        await this.Ui.WaitForPage(Page);
        return screen.DistinctColours(CardLeft, CardTop, CardRight, CardBottom);
    }


    [Fact]
    public async Task Android_overview_card_is_blank_while_enabled_and_shows_the_page_when_not()
    {
        Assert.SkipUnless(TestConfig.Platform == TestPlatform.Android, "Android only");
        await this.Open();
        try
        {
            await this.Toggle("PrivacySwitch", true);
            var hidden = await this.OverviewCardColours();

            await this.Toggle("PrivacySwitch", false);
            var shown = await this.OverviewCardColours();

            hidden.ShouldBeLessThanOrEqualTo(3, "the card should be blank with the privacy screen on");
            shown.ShouldBeGreaterThan(10, "the card should show the page with the privacy screen off");
        }
        finally
        {
            await this.Toggle("PrivacySwitch", true);
        }
    }


    [Fact]
    public async Task Android_block_screenshots_sets_flag_secure_only_while_enabled()
    {
        Assert.SkipUnless(TestConfig.Platform == TestPlatform.Android, "Android only");
        await this.Open();
        try
        {
            (await this.Android.AppWindowFlags()).ShouldNotContain("SECURE");

            await this.Toggle("BlockScreenshotsSwitch", true);
            await WaitForFlags(x => x.Contains("SECURE"), "FLAG_SECURE set");

            // the privacy screen off takes screenshot blocking with it
            await this.Toggle("PrivacySwitch", false);
            await WaitForFlags(x => !x.Contains("SECURE"), "FLAG_SECURE cleared with the privacy screen off");

            await this.Toggle("PrivacySwitch", true);
            await WaitForFlags(x => x.Contains("SECURE"), "FLAG_SECURE back with the privacy screen on");

            await this.Toggle("BlockScreenshotsSwitch", false);
            await WaitForFlags(x => !x.Contains("SECURE"), "FLAG_SECURE cleared");
        }
        finally
        {
            await this.Toggle("BlockScreenshotsSwitch", false);
            await this.Toggle("PrivacySwitch", true);
        }

        async Task WaitForFlags(Func<string, bool> condition, string description)
            => await this.Ui.WaitUntil(async () => condition(await this.Android.AppWindowFlags()), description, TimeSpan.FromSeconds(10));
    }


    [Fact]
    public async Task iOS_overlay_covers_the_window_on_resign_active_and_comes_off_on_active()
    {
        Assert.SkipUnless(TestConfig.Platform == TestPlatform.iOS, "iOS only");
        await this.Open();

        await this.Ui.TapButton("Run self-test");
        var result = await this.Ui.WaitForLabelStartingWith(Page, "resigned:");

        // every window covered (the app's, and any other the scene has), then none
        var match = System.Text.RegularExpressions.Regex.Match(result, @"^resigned: (\d+)/(\d+) covered, showing True; active: 0/(\d+) covered, showing False$");
        match.Success.ShouldBeTrue(result);
        match.Groups[1].Value.ShouldBe(match.Groups[2].Value, result);
        Int32.Parse(match.Groups[1].Value).ShouldBeGreaterThan(0, result);
    }


    [Fact]
    public async Task iOS_overlay_stays_off_while_disabled()
    {
        Assert.SkipUnless(TestConfig.Platform == TestPlatform.iOS, "iOS only");
        await this.Open();
        try
        {
            await this.Toggle("PrivacySwitch", false);
            await this.Ui.TapButton("Run self-test");
            var result = await this.Ui.WaitForLabelStartingWith(Page, "resigned:");
            result.ShouldMatch(@"^resigned: 0/\d+ covered, showing False; active: 0/\d+ covered, showing False$");
        }
        finally
        {
            await this.Toggle("PrivacySwitch", true);
        }
    }
}
