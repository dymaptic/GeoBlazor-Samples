using dymaptic.GeoBlazor.Enums;


namespace dymaptic.GeoBlazor.Sample.Shared.Shared;

/// <summary>
///     Per-circuit state the samples' layout shares with the pages it wraps. Every host registers it as scoped, so one
///     visitor's page and theme can never reach another's.
/// </summary>
public class LayoutService
{
    /// <summary>
    ///     Raised when <see cref="CurrentPage" /> changes, so the layout can re-render its page-specific chrome.
    /// </summary>
    public event Action? OnPageChanged;

    /// <summary>
    ///     Raised when <see cref="Theme" /> changes, after the layout resolves the browser's dark-mode setting. A map
    ///     view rendered before that answer arrived is showing the previous theme, so the page that owns it needs to
    ///     hear about the change.
    /// </summary>
    public event Action? ThemeChanged;

    /// <summary>
    ///     The light or dark mode the page asks its map views to use, resolved from the browser's own setting. It is
    ///     held here rather than written to <c>IConfiguration</c> because that object is process-wide on a server host,
    ///     where one visitor's dark mode would otherwise choose the theme for every other circuit.
    /// </summary>
    public ArcGISTheme? Theme
    {
        get => _theme;
        set
        {
            if (_theme == value) return;

            _theme = value;
            ThemeChanged?.Invoke();
        }
    }

    /// <summary>
    ///     The page the layout is rendering for, or <see langword="null" /> when the current route is not a sample page.
    /// </summary>
    public SamplePage? CurrentPage { get; private set; }

    /// <summary>
    ///     The URI <see cref="CurrentPage" /> was registered for. Consumers should only treat <see cref="CurrentPage" />
    ///     as live when this matches the layout's current URI — that way stale references from a previously rendered
    ///     sample page are silently ignored after navigation, with no race against component initialization order.
    /// </summary>
    public string? PageUri { get; private set; }

    /// <summary>
    ///     Records the page now being shown.
    /// </summary>
    public void SetCurrentPage(SamplePage page, string uri)
    {
        CurrentPage = page;
        PageUri = uri;
        OnPageChanged?.Invoke();
    }

    private ArcGISTheme? _theme;
}
