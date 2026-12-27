#if ANDROID
using Android.App;
using Android.Views;
using Android.Widget;
using Microsoft.Maui.LifecycleEvents;
using Microsoft.Maui.Platform;
using AView = Android.Views.View;

namespace Shiny.Infrastructure;

public partial class PrivacyScreen
{
    public bool IsSupported => true;

    // Android 13 can drop the Recents screenshot outright, which beats any overlay - there is no
    // window between "paused" and "captured" for the overlay to lose.
    static bool CanDisableRecentsScreenshot => OperatingSystem.IsAndroidVersionAtLeast(33);


    /// <summary>Hooks the activity lifecycle - the only place an Android privacy screen can act.</summary>
    public static void Register(MauiAppBuilder builder)
        => builder.ConfigureLifecycleEvents(events => events.AddAndroid(android =>
        {
            android.OnCreate((activity, _) => Get()?.Apply(activity));
            android.OnResume(activity =>
            {
                var screen = Get();
                if (screen == null)
                    return;

                screen.Apply(activity);
                screen.Hide(PrivacyScope.All);
            });
            android.OnPause(_ =>
            {
                if (!CanDisableRecentsScreenshot)
                    Get()?.Show(PrivacyScope.All);
            });
        }));


    static PrivacyScreen? Get()
        => IPlatformApplication.Current?.Services.GetService<IPrivacyScreen>() as PrivacyScreen;


    partial void ApplyPlatformState()
    {
        var activity = Platform.CurrentActivity;
        if (activity != null)
            this.Apply(activity);
    }


    /// <summary>Puts the activity's window flags in line with the current state.</summary>
    void Apply(Activity activity)
    {
        // the check inline, where the platform analyzer can see it guards the API 33 call
        if (OperatingSystem.IsAndroidVersionAtLeast(33))
            activity.SetRecentsScreenshotEnabled(!this.IsEnabled);

        if (this.IsEnabled && this.BlockScreenshots)
            activity.Window?.SetFlags(WindowManagerFlags.Secure, WindowManagerFlags.Secure);
        else
            activity.Window?.ClearFlags(WindowManagerFlags.Secure);
    }


    private partial IPrivacyOverlayHost CreateHost() => new AndroidHost(this);


    /// <summary>The current activity is the one surface; the overlay is a view on its decor view.</summary>
    sealed class AndroidHost(PrivacyScreen screen) : IPrivacyOverlayHost
    {
        // Weak on the activity so an overlay never keeps a destroyed activity alive.
        readonly System.Runtime.CompilerServices.ConditionalWeakTable<Activity, AView> overlays = new();

        public IReadOnlyList<PrivacySurface> GetSurfaces()
            => Platform.CurrentActivity is { } activity
                ? [new PrivacySurface(activity, null, true)]
                : [];

        public bool HasOverlay(PrivacySurface surface)
            => this.overlays.TryGetValue((Activity)surface.Handle, out _);

        public void AddOverlay(PrivacySurface surface, object? customContent)
        {
            var activity = (Activity)surface.Handle;
            if (activity.Window?.DecorView is not ViewGroup decor)
                return;

            var frame = screen.CreateOverlay(activity, customContent as AView);
            decor.AddView(frame);
            this.overlays.AddOrUpdate(activity, frame);
        }

        public void RemoveOverlay(PrivacySurface surface)
        {
            var activity = (Activity)surface.Handle;
            if (!this.overlays.TryGetValue(activity, out var frame))
                return;

            if (frame.Parent is ViewGroup parent)
                parent.RemoveView(frame);

            this.overlays.Remove(activity);
        }
    }


    FrameLayout CreateOverlay(Activity activity, AView? custom)
    {
        var frame = new FrameLayout(activity)
        {
            LayoutParameters = new ViewGroup.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.MatchParent),
            Clickable = true // swallow touches while it is up
        };
        frame.SetBackgroundColor(this.GetBackgroundColor(activity));

        if (custom != null)
        {
            frame.AddView(custom, new FrameLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.MatchParent));
            return frame;
        }

        var name = GetNativeImageName(this.Options.Image);
        var id = name == null ? 0 : activity.Resources?.GetIdentifier(name, "drawable", activity.PackageName) ?? 0;
        if (id != 0)
        {
            var image = new ImageView(activity);
            image.SetImageResource(id);
            image.SetScaleType(ImageView.ScaleType.CenterInside);
            frame.AddView(image, new FrameLayout.LayoutParams(
                ViewGroup.LayoutParams.WrapContent,
                ViewGroup.LayoutParams.WrapContent,
                GravityFlags.Center
            ));
        }
        return frame;
    }


    Android.Graphics.Color GetBackgroundColor(Activity activity)
    {
        if (this.Options.BackgroundColor != null)
            return this.Options.BackgroundColor.ToPlatform();

        // The theme's window background colour, which follows dark mode.
        var value = new Android.Util.TypedValue();
        var resolved = activity.Theme?.ResolveAttribute(Android.Resource.Attribute.ColorBackground, value, true) ?? false;
        return resolved && value.Type >= Android.Util.DataType.FirstColorInt && value.Type <= Android.Util.DataType.LastColorInt
            ? new Android.Graphics.Color(value.Data)
            : Android.Graphics.Color.White;
    }
}
#endif
