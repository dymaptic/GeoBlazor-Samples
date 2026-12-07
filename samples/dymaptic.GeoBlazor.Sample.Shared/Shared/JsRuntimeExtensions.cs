using Microsoft.JSInterop;

namespace dymaptic.GeoBlazor.Sample.Shared.Shared;

/// <summary>
///     JS interop calls for the samples' own page helpers (dark mode, window width, wait cursor, and so on).
///     Handles <see cref="JSDisconnectedException"/> when Blazor reports that the circuit has disconnected.
///     Other interop errors propagate to the caller.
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
    ///     The JavaScript result, or <c>default</c> when Blazor throws <see cref="JSDisconnectedException"/>.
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
