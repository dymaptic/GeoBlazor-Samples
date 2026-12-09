using dymaptic.GeoBlazor.Settings;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace dymaptic.GeoBlazor.Sample.Shared.Shared;

/// <summary>
///     Base class for a page that renders a GeoBlazor map or scene. It performs the GeoBlazor JavaScript handshake the
///     first time such a page renders, which is what keeps the core module out of pages that show no map.
/// </summary>
/// <remarks>
///     A derived page that overrides <see cref="ComponentBase.OnAfterRenderAsync" /> must call the base implementation,
///     otherwise the handshake never completes.
/// </remarks>
public abstract class GeoBlazorMapPage : ComponentBase
{
    [Inject]
    public required JsModuleManager JsModuleManager { get; set; }

    /// <remarks>
    ///     Named distinctly from the <c>JsRuntime</c> property many pages inject for their own interop, so neither
    ///     hides the other.
    /// </remarks>
    [Inject]
    public required IJSRuntime JavaScriptRuntime { get; set; }

    /// <summary>
    ///     Gets the core module and installs the request interceptors once the circuit is interactive and before this
    ///     page renders, so the map's first layer request already goes through them.
    ///     <see cref="RendererInfo" />.<see cref="RendererInfo.IsInteractive" /> is false while the page is
    ///     prerendering, where JavaScript interop is not available.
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
