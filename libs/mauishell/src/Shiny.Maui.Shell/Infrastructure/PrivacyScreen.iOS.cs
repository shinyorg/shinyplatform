#if IOS
using Foundation;
using Microsoft.Maui.Platform;
using UIKit;

namespace Shiny.Infrastructure;

public partial class PrivacyScreen
{
    /// <summary>Tags the overlay so it can be found again on every window it was added to - "SHIN".</summary>
    public const nint OverlayTag = 0x5348494E;

    readonly List<NSObject> observers = new();

    public bool IsSupported => true;


    public static void Register(MauiAppBuilder builder) { }


    partial void PlatformInitialize()
    {
        // Scene notifications act on their own scene only: on an iPad with two windows side by
        // side, sending one to the background must not cover the one still in use - nothing would
        // ever uncover it. The app-level ones cover apps without scenes, and the whole app going
        // inactive. Showing is idempotent per window, so receiving both is harmless.
        var center = NSNotificationCenter.DefaultCenter;
        this.observers.Add(center.AddObserver(UIApplication.WillResignActiveNotification, _ => this.Show(PrivacyScope.All)));
        this.observers.Add(center.AddObserver(UIApplication.DidBecomeActiveNotification, _ => this.Hide(PrivacyScope.Foreground)));
        this.observers.Add(center.AddObserver(UIScene.WillDeactivateNotification, x => this.Show(PrivacyScope.Of(x.Object as UIWindowScene))));
        this.observers.Add(center.AddObserver(UIScene.DidActivateNotification, x => this.Hide(PrivacyScope.Of(x.Object as UIWindowScene))));
    }


    private partial IPrivacyOverlayHost CreateHost() => new IosHost(this);


    /// <summary>Every window of every connected scene; "foreground" keyed off the scene being in the foreground.</summary>
    sealed class IosHost(PrivacyScreen screen) : IPrivacyOverlayHost
    {
        public IReadOnlyList<PrivacySurface> GetSurfaces()
            => UIApplication
                .SharedApplication
                .ConnectedScenes
                .OfType<UIWindowScene>()
                .SelectMany(scene => scene.Windows.Select(window => new PrivacySurface(
                    window,
                    scene,
                    // "in the foreground" rather than "active", so an overlay can never outlive the
                    // app coming back whatever order UIKit updates scene states in
                    scene.ActivationState is UISceneActivationState.ForegroundActive or UISceneActivationState.ForegroundInactive
                )))
                .ToList();

        public bool HasOverlay(PrivacySurface surface) => ((UIWindow)surface.Handle).ViewWithTag(OverlayTag) != null;

        public void AddOverlay(PrivacySurface surface, object? customContent)
        {
            var window = (UIWindow)surface.Handle;
            var overlay = screen.CreateOverlay(window.Bounds, customContent as UIView);
            window.AddSubview(overlay);
            window.BringSubviewToFront(overlay);
        }

        public void RemoveOverlay(PrivacySurface surface)
            => ((UIWindow)surface.Handle).ViewWithTag(OverlayTag)?.RemoveFromSuperview();
    }


    UIView CreateOverlay(CoreGraphics.CGRect bounds, UIView? custom)
    {
        var overlay = this.Options.Style == PrivacyScreenStyle.Blur
            ? new UIVisualEffectView(UIBlurEffect.FromStyle(UIBlurEffectStyle.SystemMaterial))
            : new UIView { BackgroundColor = this.Options.BackgroundColor?.ToPlatform() ?? UIColor.SystemBackground };

        overlay.Frame = bounds;
        overlay.Tag = OverlayTag;
        overlay.AutoresizingMask = UIViewAutoresizing.FlexibleWidth | UIViewAutoresizing.FlexibleHeight;

        // Content goes in the effect view's content view; a plain view takes it directly.
        var host = overlay is UIVisualEffectView effect ? effect.ContentView : overlay;

        if (custom != null)
        {
            custom.Frame = host.Bounds;
            custom.AutoresizingMask = UIViewAutoresizing.FlexibleWidth | UIViewAutoresizing.FlexibleHeight;
            host.AddSubview(custom);
            return overlay;
        }

        var name = GetNativeImageName(this.Options.Image);
        var image = name == null ? null : UIImage.FromBundle(name);
        if (image != null)
        {
            var imageView = new UIImageView(image)
            {
                ContentMode = UIViewContentMode.ScaleAspectFit,
                TranslatesAutoresizingMaskIntoConstraints = false
            };
            host.AddSubview(imageView);
            NSLayoutConstraint.ActivateConstraints([
                imageView.CenterXAnchor.ConstraintEqualTo(host.CenterXAnchor),
                imageView.CenterYAnchor.ConstraintEqualTo(host.CenterYAnchor),
                imageView.WidthAnchor.ConstraintLessThanOrEqualTo(host.WidthAnchor, 0.6f),
                imageView.HeightAnchor.ConstraintLessThanOrEqualTo(host.HeightAnchor, 0.4f)
            ]);
        }
        return overlay;
    }
}
#endif
