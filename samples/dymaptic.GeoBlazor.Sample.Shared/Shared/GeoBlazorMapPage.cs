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
///     so the handshake started in <see cref="OnParametersSet" /> is awaited and its failures surface. The handshake
///     itself still runs without that call; what a skipped base call loses is the wait and the error it reports.
/// </remarks>
public abstract class GeoBlazorMapPage : ComponentBase, IDisposable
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

    /// <inheritdoc />
    protected override void OnInitialized()
    {
        base.OnInitialized();

        // The layout resolves the browser's theme after this page first renders, so the map view it renders starts on
        // the config fallback. Re-render this page when the answer arrives; that hands the new value to the view, which
        // is what applies it.
        LayoutService.ThemeChanged += OnThemeChanged;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    /// <summary>
    ///     Releases the layout subscription. A derived page that overrides this must call the base implementation.
    /// </summary>
    protected virtual void Dispose(bool disposing)
    {
        if (!disposing) return;

        LayoutService.ThemeChanged -= OnThemeChanged;
    }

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
    ///     and WMS samples only reach their services through the host's /samples/proxy endpoint.
    /// </remarks>
    private async Task InitializeGeoBlazorJavaScript()
    {
        IJSObjectReference core = await JsModuleManager.GetCoreJsModule(JavaScriptRuntime, CancellationToken.None);
        await JavaScriptRuntime.InvokeVoidIfConnectedAsync("setInterceptors", core);
        await JavaScriptRuntime.InvokeVoidIfConnectedAsync("initializeGeoBlazor", core);
    }

    private void OnThemeChanged()
    {
        _ = ApplyThemeChange();
    }

    private async Task ApplyThemeChange()
    {
        try
        {
            await InvokeAsync(StateHasChanged);
        }
        catch (ObjectDisposedException)
        {
            // The page was disposed between the theme change and this call, which is the one case with nothing to do.
        }
    }

    private Task? _initialization;
}
