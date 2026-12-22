namespace ClassBanner.Core;

/// <summary>A window above the banner in the z-order, as far as deciding whether to raise the banner goes.</summary>
public readonly record struct WindowAbove(ScreenRect Rect, string ClassName, bool PopupWithoutCaption);

/// <summary>
/// Menus, tooltips and other short-lived pop-ups the user opened. The banner must not climb back over them, or a menu
/// that opens over the banner (the taskbar's right-click menu sits right above the bottom banner) disappears behind it.
/// </summary>
public static class TransientUi
{
    private static readonly HashSet<string> Classes = new(StringComparer.OrdinalIgnoreCase)
    {
        "#32768",                              // classic pop-up menu (Windows 10 taskbar menu, right-click menus)
        "tooltips_class32",
        "Xaml_WindowedPopupClass",             // Windows 11 taskbar and shell menus
        "TopLevelWindowForOverflowXamlIsland", // Windows 11 hidden tray icons
        "NotifyIconOverflowWindow",            // Windows 10 hidden tray icons
        "Windows.UI.Core.CoreWindow",          // Start, search, notifications, quick settings
    };

    /// <summary>
    /// True when one of <paramref name="above"/> (the windows in front of the banner) overlaps the banner and is a
    /// menu or pop-up: a known shell class, or a captionless pop-up smaller than half the monitor. A captionless window
    /// covering most of the monitor is a full-screen app, not a menu, and doesn't count.
    /// </summary>
    public static bool IsOver(ScreenRect banner, ScreenRect monitor, IEnumerable<WindowAbove> above)
    {
        foreach (var window in above)
        {
            if (!window.Rect.IntersectsWith(banner)) continue;
            if (Classes.Contains(window.ClassName)) return true;
            if (window.PopupWithoutCaption && window.Rect.Intersect(monitor).Area * 2 < monitor.Area) return true;
        }
        return false;
    }
}
