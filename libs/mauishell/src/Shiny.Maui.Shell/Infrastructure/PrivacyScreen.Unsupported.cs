#if !ANDROID && !IOS
namespace Shiny.Infrastructure;

public partial class PrivacyScreen
{
    // Mac Catalyst, macOS, Windows and net11.0: a desktop window "resigns active" whenever another
    // window takes focus, which is not when content needs hiding - so there is nothing to do.
    public bool IsSupported => false;

    public static void Register(MauiAppBuilder builder) { }

    private partial IPrivacyOverlayHost CreateHost() => new NoHost();


    sealed class NoHost : IPrivacyOverlayHost
    {
        public IReadOnlyList<PrivacySurface> GetSurfaces() => [];
        public bool HasOverlay(PrivacySurface surface) => false;
        public void AddOverlay(PrivacySurface surface, object? customContent) { }
        public void RemoveOverlay(PrivacySurface surface) { }
    }
}
#endif
