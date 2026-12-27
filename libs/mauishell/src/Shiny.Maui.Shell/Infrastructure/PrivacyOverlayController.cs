namespace Shiny.Infrastructure;


/// <summary>
/// Something the privacy overlay can cover: an iOS window (grouped by its scene) or the Android
/// activity. <see cref="Handle"/> is the native object; <see cref="Group"/> is what a scoped
/// show/hide matches against (the iOS <c>UIWindowScene</c>), null when there is no grouping.
/// </summary>
/// <param name="Handle">The native window / activity.</param>
/// <param name="Group">The scene it belongs to, or null.</param>
/// <param name="IsForeground">Whether the user can currently see it (its scene is in the foreground).</param>
public sealed record PrivacySurface(object Handle, object? Group, bool IsForeground);


/// <summary>
/// Which surfaces a show or hide applies to.
/// </summary>
public sealed class PrivacyScope
{
    PrivacyScope(object? group, bool foregroundOnly)
    {
        this.Group = group;
        this.ForegroundOnly = foregroundOnly;
    }

    /// <summary>Every surface.</summary>
    public static PrivacyScope All { get; } = new(null, false);

    /// <summary>Every surface the user can see - used when the app becomes active again.</summary>
    public static PrivacyScope Foreground { get; } = new(null, true);

    /// <summary>The surfaces of one group (an iOS scene). A null group means every surface.</summary>
    public static PrivacyScope Of(object? group) => group == null ? All : new(group, false);

    public object? Group { get; }
    public bool ForegroundOnly { get; }

    public bool Includes(PrivacySurface surface)
    {
        if (this.ForegroundOnly)
            return surface.IsForeground;

        return this.Group == null || Equals(this.Group, surface.Group);
    }
}


/// <summary>
/// The native half of the privacy screen: lists what can be covered and puts an overlay on, or
/// takes it off, one surface. Holds no state of its own beyond the views it added.
/// </summary>
public interface IPrivacyOverlayHost
{
    /// <summary>What can be covered right now.</summary>
    IReadOnlyList<PrivacySurface> GetSurfaces();

    /// <summary>Whether <paramref name="surface"/> currently carries the overlay.</summary>
    bool HasOverlay(PrivacySurface surface);

    /// <summary>Covers <paramref name="surface"/>; <paramref name="customContent"/> is the native custom view, or null for colour and image.</summary>
    void AddOverlay(PrivacySurface surface, object? customContent);

    /// <summary>Uncovers <paramref name="surface"/>.</summary>
    void RemoveOverlay(PrivacySurface surface);
}


/// <summary>
/// The platform-neutral rules of the privacy screen - which surfaces a show or hide touches, when it
/// counts as showing, and the lifetime of custom content - over an <see cref="IPrivacyOverlayHost"/>.
/// </summary>
/// <param name="host">The native half.</param>
/// <param name="createContent">
/// Builds custom content for a surface: the native view and the MAUI view behind it, or nulls when
/// there is no custom content (or it failed).
/// </param>
/// <param name="releaseContent">Disconnects the handlers of custom content that came down.</param>
public sealed class PrivacyOverlayController(
    IPrivacyOverlayHost host,
    Func<PrivacySurface, (object? Native, View? Root)> createContent,
    Action<View> releaseContent
)
{
    // Custom content behind each covered surface, keyed by its native handle.
    readonly Dictionary<object, View> contentRoots = new(ReferenceEqualityComparer.Instance);

    /// <summary>Whether any surface is covered.</summary>
    public bool IsShowing { get; private set; }

    /// <summary>When false, <see cref="Show"/> does nothing.</summary>
    public bool Enabled { get; set; } = true;


    /// <summary>Covers every surface in <paramref name="scope"/> that is not covered yet. True when it covered any.</summary>
    public bool Show(PrivacyScope scope)
    {
        if (!this.Enabled)
            return false;

        var targets = host
            .GetSurfaces()
            .Where(scope.Includes)
            .Where(x => !host.HasOverlay(x))
            .ToList();

        foreach (var surface in targets)
        {
            var (native, root) = createContent(surface);
            host.AddOverlay(surface, native);
            if (root != null)
                this.contentRoots[surface.Handle] = root;
        }

        if (targets.Count > 0)
            this.IsShowing = true;

        return targets.Count > 0;
    }


    /// <summary>Uncovers every surface in <paramref name="scope"/>.</summary>
    public void Hide(PrivacyScope scope)
    {
        var surfaces = host.GetSurfaces();
        var targets = surfaces
            .Where(scope.Includes)
            .Where(host.HasOverlay)
            .ToList();

        foreach (var surface in targets)
        {
            host.RemoveOverlay(surface);
            if (this.contentRoots.Remove(surface.Handle, out var root))
                releaseContent(root);
        }

        this.IsShowing = surfaces.Any(host.HasOverlay);

        // A surface that went away while covered (a closed window, a destroyed activity) is never
        // listed again - its custom content must not outlive the overlay once nothing is showing.
        if (!this.IsShowing)
            this.ReleaseAll();
    }


    void ReleaseAll()
    {
        var roots = this.contentRoots.Values.ToList();
        this.contentRoots.Clear();
        foreach (var root in roots)
            releaseContent(root);
    }
}
