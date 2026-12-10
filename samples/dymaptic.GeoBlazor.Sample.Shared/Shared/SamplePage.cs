using Microsoft.AspNetCore.Components;

namespace dymaptic.GeoBlazor.Sample.Shared.Shared;

/// <summary>
///     Base class for the page of a sample that is listed in the nav menu. It registers the page with the layout and
///     inherits the GeoBlazor JavaScript handshake from <see cref="GeoBlazorMapPage" />.
/// </summary>
/// <remarks>
///     A derived page that overrides <see cref="ComponentBase.OnAfterRenderAsync" /> must call the base implementation,
///     otherwise the handshake in <see cref="GeoBlazorMapPage" /> never completes.
/// </remarks>
public abstract class SamplePage : GeoBlazorMapPage
{
    [Inject]
    public required LayoutService LayoutService { get; set; }

    [Inject]
    public required NavigationManager NavigationManager { get; set; }

    public abstract List<NavMenu.PageLink> PageLinks { get; }

    /// <summary>
    /// A detailed, plain-text description of what this sample demonstrates.
    /// Surfaced both in the rendered page (for users with JavaScript disabled and
    /// for screen readers) and in the page's schema.org JSON-LD metadata so AI
    /// agents and search crawlers can understand the sample without executing JS.
    /// Override on each sample page; default is empty (no description rendered).
    /// </summary>
    public virtual string Description => string.Empty;

    protected override void OnInitialized()
    {
        base.OnInitialized();
        LayoutService.SetCurrentPage(this, NavigationManager.Uri);
    }
}
