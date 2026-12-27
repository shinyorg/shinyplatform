using Microsoft.Extensions.Logging;
#if IOS || ANDROID
using Microsoft.Maui.Platform;
#endif

namespace Shiny.Infrastructure;


/// <summary>
/// <see cref="IPrivacyScreen"/>. The platform halves (<c>PrivacyScreen.iOS.cs</c>,
/// <c>PrivacyScreen.Android.cs</c>) decide when to cover the app and how.
/// </summary>
public partial class PrivacyScreen : IPrivacyScreen, IMauiInitializeService
{
    readonly ILogger<PrivacyScreen> logger;
    readonly PrivacyScreenOptions options;
    readonly PrivacyOverlayController overlay;
    bool blockScreenshots;
    IServiceProvider? services;


    public PrivacyScreen(ILogger<PrivacyScreen> logger, PrivacyScreenOptions options)
        : this(logger, options, null) { }


    /// <summary>With a host of your own instead of the platform's - for tests.</summary>
    public PrivacyScreen(ILogger<PrivacyScreen> logger, PrivacyScreenOptions options, IPrivacyOverlayHost? host)
    {
        this.logger = logger;
        this.options = options;
        this.blockScreenshots = options.BlockScreenshots;
        this.overlay = new PrivacyOverlayController(
            host ?? this.CreateHost(),
            x => (this.CreateCustomContent(x.Handle, out var root), root),
            this.ReleaseCustomContent
        )
        {
            Enabled = options.Enabled
        };
    }


    public PrivacyScreenOptions Options => this.options;

    /// <summary>The platform-neutral overlay state - which surfaces are covered.</summary>
    public PrivacyOverlayController Overlay => this.overlay;

    public bool IsShowing => this.overlay.IsShowing;

    public bool IsEnabled
    {
        get => this.overlay.Enabled;
        set
        {
            if (this.overlay.Enabled == value)
                return;

            this.overlay.Enabled = value;
            this.logger.LogDebug("[PrivacyScreen] {state}", value ? "Enabled" : "Disabled");

            // Turning it off must also lift an overlay that is up right now, and Android applies
            // its window flags to the current activity immediately rather than at the next resume.
            MainThread.BeginInvokeOnMainThread(() =>
            {
                if (!value)
                    this.Hide(PrivacyScope.All);

                this.ApplyPlatformState();
            });
        }
    }

    public bool BlockScreenshots
    {
        get => this.blockScreenshots;
        set
        {
            if (this.blockScreenshots == value)
                return;

            this.blockScreenshots = value;
            this.logger.LogDebug("[PrivacyScreen] Block screenshots {state}", value);
            MainThread.BeginInvokeOnMainThread(() => this.ApplyPlatformState());
        }
    }


    public void Initialize(IServiceProvider serviceProvider)
    {
        this.services = serviceProvider;
        this.PlatformInitialize();
    }


    /// <summary>
    /// The MAUI context of the window whose native window is <paramref name="platformWindow"/>, or of
    /// the first window - needed to turn <see cref="PrivacyScreenOptions.Content"/> into a native view.
    /// </summary>
    IMauiContext? GetMauiContext(object? platformWindow)
    {
        if (this.services?.GetService<IApplication>() is not Application app)
            return null;

        var windows = app.Windows.Where(x => x.Handler?.MauiContext != null).ToList();
        var match = windows.FirstOrDefault(x => ReferenceEquals(x.Handler?.PlatformView, platformWindow));
        return (match ?? windows.FirstOrDefault())?.Handler?.MauiContext;
    }


    /// <summary>
    /// Builds the custom overlay content as a native view for <paramref name="platformWindow"/>, or
    /// null when there is none (or it failed). <paramref name="root"/> is the MAUI view behind it -
    /// hand it to <see cref="ReleaseCustomContent"/> when the overlay comes down, or its handlers and
    /// native views leak with every trip to the background.
    /// </summary>
    object? CreateCustomContent(object? platformWindow, out View? root)
    {
        root = null;
        if (this.options.Content == null)
            return null;

        var context = this.GetMauiContext(platformWindow);
        if (context == null)
        {
            this.logger.LogWarning("[PrivacyScreen] No window to build custom content against - falling back to colour and image");
            return null;
        }

        try
        {
            var view = this.options.Content();
            // A lone control has nothing to fill the overlay with - a layout stretches to it.
            var layout = view as Layout ?? new Grid { Children = { view } };
#if IOS || ANDROID
            var native = layout.ToPlatform(context);
            root = layout;
            return native;
#else
            return null;
#endif
        }
        catch (Exception ex)
        {
            this.logger.LogError(ex, "[PrivacyScreen] Custom content failed - falling back to colour and image");
            return null;
        }
    }


    /// <summary>Disconnects the handlers of custom content that is no longer shown.</summary>
    void ReleaseCustomContent(View? root)
    {
        if (root == null)
            return;

        try
        {
            root.DisconnectHandlers();
        }
        catch (Exception ex)
        {
            this.logger.LogDebug(ex, "[PrivacyScreen] Disconnecting custom content failed");
        }
    }


    /// <summary>
    /// The image name the native image APIs expect: no extension (they resolve scale variants
    /// themselves), and an svg source is packaged as png.
    /// </summary>
    public static string? GetNativeImageName(string? image)
    {
        if (String.IsNullOrWhiteSpace(image))
            return null;

        var name = image.Trim();
        var dot = name.LastIndexOf('.');
        return dot > 0 ? name.Substring(0, dot) : name;
    }


    /// <summary>Covers what <paramref name="scope"/> names. Idempotent.</summary>
    void Show(PrivacyScope scope)
    {
        if (this.overlay.Show(scope))
            this.logger.LogDebug("[PrivacyScreen] Shown");
    }


    /// <summary>Uncovers what <paramref name="scope"/> names.</summary>
    void Hide(PrivacyScope scope)
    {
        if (!this.overlay.IsShowing)
            return;

        this.overlay.Hide(scope);
        if (!this.overlay.IsShowing)
            this.logger.LogDebug("[PrivacyScreen] Hidden");
    }


    partial void PlatformInitialize();
    partial void ApplyPlatformState();
    private partial IPrivacyOverlayHost CreateHost();
}
