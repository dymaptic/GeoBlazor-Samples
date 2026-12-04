using Microsoft.JSInterop;

namespace dymaptic.GeoBlazor.Sample.Shared.Shared;

/// <summary>
///     JS interop calls for the samples' own page helpers (dark mode, window width, wait cursor, and so on).
///     If the browser connection is already gone, for example because the user navigated away or closed the
///     tab while a call was in flight, there is nothing left to update, so the call is skipped instead of
///     throwing. Any other JavaScript error still throws.
/// </summary>
public static class JsRuntimeExtensions
{
    public static async ValueTask InvokeVoidIfConnectedAsync(this IJSRuntime jsRuntime, string identifier,
        params object?[]? args)
    {
        try
        {
            await jsRuntime.InvokeVoidAsync(identifier, args);
        }
        catch (JSDisconnectedException)
        {
            // The circuit is gone; nothing to update.
        }
    }

    /// <returns>
    ///     The JavaScript result, or <c>default</c> when the browser connection is already gone.
    /// </returns>
    public static async ValueTask<TValue?> InvokeIfConnectedAsync<TValue>(this IJSRuntime jsRuntime,
        string identifier, params object?[]? args)
    {
        try
        {
            return await jsRuntime.InvokeAsync<TValue>(identifier, args);
        }
        catch (JSDisconnectedException)
        {
            return default;
        }
    }
}
