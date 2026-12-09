using dymaptic.GeoBlazor.Settings;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace dymaptic.GeoBlazor.Sample.Shared.Shared;

/// <summary>
///     Base class for the map samples. It registers the page with the layout and performs the GeoBlazor JavaScript
///     handshake the first time a page that renders a map needs the core module.
/// </summary>
/// <remarks>
///     A derived page that overrides <see cref="ComponentBase.OnAfterRenderAsync" /> must call the base implementation,
///     otherwise the handshake never completes.
/// </remarks>
public abstract class SamplePage: ComponentBase
{
    [Inject]
    public required LayoutService LayoutService { get; set; }

    [Inject]
    public required NavigationManager NavigationManager { get; set; }

    /// <remarks>
    ///     Named distinctly from the <c>JsRuntime</c> property many sample pages inject for their own interop, so
    ///     neither hides the other.
    /// </remarks>
    [Inject]
    public required IJSRuntime JavaScriptRuntime { get; set; }

    [Inject]
    public required JsModuleManager JsModuleManager { get; set; }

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

    /// <summary>
    ///     Gets the core module and installs the request interceptors before the page renders, so the map's first layer
    ///     request already goes through them. <see cref="RendererInfo" />.<see cref="RendererInfo.IsInteractive" /> is
    ///     false while the page is prerendering, where JavaScript interop is not available.
    /// </summary>
    protected override void OnParametersSet()
    {
        base.OnParametersSet();

        if (RendererInfo.IsInteractive)
        {
            _initialization ??= InitializeGeoBlazorJavaScript();
        }
    }

    /// <summary>
    ///     Waits out the handshake started in <see cref="OnParametersSet" />, which also surfaces its failures.
    /// </summary>
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        await base.OnAfterRenderAsync(firstRender);

        if (_initialization is { } initialization)
        {
            await initialization;
        }
    }

    /// <remarks>
    ///     The interceptors are installed before initialization because they carry the correctness requirement: the WFS
    ///     and WMS samples only reach their services through the host's /proxy endpoint.
    /// </remarks>
    private async Task InitializeGeoBlazorJavaScript()
    {
        IJSObjectReference core = await JsModuleManager.GetCoreJsModule(JavaScriptRuntime, CancellationToken.None);
        await JavaScriptRuntime.InvokeVoidIfConnectedAsync("setInterceptors", core);
        await JavaScriptRuntime.InvokeVoidIfConnectedAsync("initializeGeoBlazor", core);
    }

    private Task? _initialization;
}
