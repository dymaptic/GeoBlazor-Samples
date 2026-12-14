using dymaptic.GeoBlazor.Settings;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace dymaptic.GeoBlazor.Sample.Shared.Shared;

/// <summary>
///     Base class for a page that renders a GeoBlazor map or scene. It performs the GeoBlazor JavaScript handshake,
///     which is what keeps the core module out of pages that show no map.
/// </summary>
/// <remarks>
///     A derived page that overrides <see cref="ComponentBase.OnAfterRenderAsync" /> must call the base implementation,
///     otherwise the handshake never completes.
/// </remarks>
public abstract class GeoBlazorMapPage : ComponentBase
{
    [Inject]
    public required JsModuleManager JsModuleManager { get; set; }

    /// <summary>
    ///     The per-circuit layout state. It carries the theme this page hands to its map view, so a page that shows a
    ///     map can pass <c>Theme="@LayoutService.Theme"</c> whether or not it is listed in the nav menu.
    /// </summary>
    [Inject]
    public required LayoutService LayoutService { get; set; }

    /// <remarks>
    ///     Named distinctly from the <c>JsRuntime</c> property many pages inject for their own interop, so neither
    ///     hides the other.
    /// </remarks>
    [Inject]
    public required IJSRuntime JavaScriptRuntime { get; set; }

    /// <summary>
    ///     Starts the handshake once the circuit is interactive, before this page's subtree renders. Interop is not
    ///     available while prerendering, where <see cref="RendererInfo" />.<see cref="RendererInfo.IsInteractive" />
    ///     is false.
    /// </summary>
    /// <remarks>
    ///     The handshake does not have to be awaited before rendering to land ahead of the map's first layer request:
    ///     a view builds in a later <see cref="ComponentBase.OnAfterRenderAsync" /> pass than this page's own, and it
    ///     waits on the same cached core module, whose import this method starts first. Awaiting it here instead would
    ///     hold the whole page render until the module arrives, and blocks the map element from appearing at all when
    ///     that import is slow.
    /// </remarks>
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
