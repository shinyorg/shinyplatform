namespace Shiny;

/// <summary>
/// Hides the app's content when it leaves the foreground, so the app switcher (and anyone glancing
/// at it) does not show the last screen - the way banking apps behave. Turn it on with
/// <see cref="ShinyAppBuilder.UsePrivacyScreen"/>; inject this to switch it on and off while the
/// app runs, eg. only once the user has signed in.
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item><description>
/// <b>iOS</b> - an overlay (<see cref="PrivacyScreenOptions"/>) covers every window as soon as the
/// app stops being active: the app switcher, Control Center, Notification Center, an incoming call.
/// It is removed when the app becomes active again.
/// </description></item>
/// <item><description>
/// <b>Android 13+</b> - the app's Recents screenshot is turned off, so the system shows a blank card.
/// No overlay is needed, and the app is never covered while it is still visible (a permission
/// prompt, multi-window).
/// </description></item>
/// <item><description>
/// <b>Android 12 and earlier</b> - an overlay is added when the activity pauses and removed when it
/// resumes. This is best effort: some launchers capture the screenshot first. Set
/// <see cref="PrivacyScreenOptions.BlockScreenshots"/> for a guarantee.
/// </description></item>
/// <item><description>
/// <b>Mac Catalyst, macOS and Windows</b> - not supported; <see cref="IsSupported"/> is false. A
/// desktop app "resigns active" every time another window takes focus, which is not when content
/// needs hiding.
/// </description></item>
/// </list>
/// </remarks>
public interface IPrivacyScreen
{
    /// <summary>Whether this platform has a privacy screen.</summary>
    bool IsSupported { get; }

    /// <summary>
    /// Whether the app's content is hidden when it leaves the foreground. Starts at
    /// <see cref="PrivacyScreenOptions.Enabled"/>; change it at any time.
    /// </summary>
    bool IsEnabled { get; set; }

    /// <summary>
    /// Android only: blocks screenshots, screen recording and the app's content in the app switcher
    /// (<c>FLAG_SECURE</c>) while <see cref="IsEnabled"/> is also true. Starts at
    /// <see cref="PrivacyScreenOptions.BlockScreenshots"/>; change it at any time - eg. only while a
    /// page with card details is showing. Ignored on other platforms.
    /// </summary>
    bool BlockScreenshots { get; set; }

    /// <summary>Whether the overlay is up right now.</summary>
    bool IsShowing { get; }
}


/// <summary>
/// What the privacy screen shows. Every property is optional.
/// </summary>
public class PrivacyScreenOptions
{
    /// <summary>Whether the privacy screen starts enabled. Default true; see <see cref="IPrivacyScreen.IsEnabled"/>.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>Solid colour (default) or a blur of the screen underneath. Blur is iOS only - Android falls back to solid.</summary>
    public PrivacyScreenStyle Style { get; set; } = PrivacyScreenStyle.Solid;

    /// <summary>The overlay colour. Defaults to the system background colour (white or black, following the theme).</summary>
    public Color? BackgroundColor { get; set; }

    /// <summary>
    /// An image centred on the overlay, eg. your logo - the file name of a <c>MauiImage</c>
    /// (<c>"logo.png"</c>; an <c>.svg</c> source is referenced as <c>.png</c>, as in XAML).
    /// </summary>
    public string? Image { get; set; }

    /// <summary>
    /// Builds a fully custom overlay instead of colour and image. Called each time the overlay is
    /// shown, so return a new view every time. Keep it light - it is built while the app is leaving
    /// the foreground.
    /// </summary>
    public Func<View>? Content { get; set; }

    /// <summary>
    /// Android only: also block screenshots and screen recording (<c>FLAG_SECURE</c>) while the
    /// privacy screen is enabled. This also guarantees a blank Recents card on every Android version.
    /// iOS offers no way to block screenshots.
    /// </summary>
    public bool BlockScreenshots { get; set; }
}


/// <summary>How the privacy screen overlay looks.</summary>
public enum PrivacyScreenStyle
{
    /// <summary><see cref="PrivacyScreenOptions.BackgroundColor"/>, with the optional image on top.</summary>
    Solid,

    /// <summary>A system blur of the screen underneath, with the optional image on top. iOS only.</summary>
    Blur
}
