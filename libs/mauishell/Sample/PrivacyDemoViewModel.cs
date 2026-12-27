using Shiny;
#if IOS
using Foundation;
using UIKit;
#endif

namespace Sample;

[ShellMap<PrivacyDemoPage>]
public partial class PrivacyDemoViewModel(IPrivacyScreen privacy) : ObservableObject
{
    public bool IsNotSupported => !privacy.IsSupported;

    public bool IsEnabled
    {
        get => privacy.IsEnabled;
        set
        {
            if (privacy.IsEnabled == value)
                return;

            privacy.IsEnabled = value;
            this.OnPropertyChanged();
        }
    }

    public bool BlockScreenshots
    {
        get => privacy.BlockScreenshots;
        set
        {
            if (privacy.BlockScreenshots == value)
                return;

            privacy.BlockScreenshots = value;
            this.OnPropertyChanged();
        }
    }

    [ObservableProperty] string selfTestResult = "";


    /// <summary>
    /// Sends the app the notifications UIKit sends on the way to the app switcher and back, and
    /// reports how many windows carried the overlay at each step - the UI tests read the result.
    /// </summary>
    [RelayCommand]
    void SelfTest()
    {
#if IOS
        var center = NSNotificationCenter.DefaultCenter;
        var app = UIApplication.SharedApplication;

        center.PostNotificationName(UIApplication.WillResignActiveNotification, app);
        var resigned = CountCovered();
        var showing = privacy.IsShowing;

        center.PostNotificationName(UIApplication.DidBecomeActiveNotification, app);
        var active = CountCovered();

        // every window of the scene, not only the app's: another (eg. a debugging overlay) can show content too
        var all = Windows().Count();
        this.SelfTestResult = $"resigned: {resigned}/{all} covered, showing {showing}; active: {active}/{all} covered, showing {privacy.IsShowing}";
#else
        this.SelfTestResult = "iOS only";
#endif
    }


#if IOS
    static IEnumerable<UIWindow> Windows()
        => UIApplication
            .SharedApplication
            .ConnectedScenes
            .OfType<UIWindowScene>()
            .SelectMany(x => x.Windows);

    static int CountCovered()
        => Windows().Count(x => x.ViewWithTag(Shiny.Infrastructure.PrivacyScreen.OverlayTag) != null);
#endif
}
