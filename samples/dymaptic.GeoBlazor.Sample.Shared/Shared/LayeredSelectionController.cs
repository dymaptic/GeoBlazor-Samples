using dymaptic.GeoBlazor.Components;

namespace dymaptic.GeoBlazor.Sample.Shared.Shared;

/// <summary>
///     Tracks which layer owns the current GeoJSON selection and invalidates it when that layer is hidden.
/// </summary>
internal sealed class LayeredSelectionController
{
    internal LayeredSelectionController(SelectionCoordinator coordinator, Func<Task> closePopup)
    {
        _coordinator = coordinator;
        _closePopup = closePopup;
    }

    internal object? ActiveLayer => _activeLayer;

    internal int BeginSelection(object layer)
    {
        _activeLayer = layer;
        return _generation;
    }

    internal bool IsStale(int generation)
    {
        return generation != _generation;
    }

    internal async Task ReplaceHighlightAsync(object layer, Func<Task<ResourceHandle?>> createHighlight)
    {
        _activeLayer = layer;

        try
        {
            await _coordinator.ReplaceHighlightAsync(createHighlight);
        }
        catch
        {
            await ClearAsync();
            throw;
        }
    }

    internal async Task ClearAsync()
    {
        _activeLayer = null;
        await _coordinator.ClearHighlightAsync();
        await _closePopup();
    }

    internal async Task HideLayerAsync(object layer)
    {
        if (!ReferenceEquals(_activeLayer, layer))
        {
            return;
        }

        _generation++;
        await ClearAsync();
    }

    private readonly SelectionCoordinator _coordinator;
    private readonly Func<Task> _closePopup;
    private object? _activeLayer;
    private int _generation;
}
