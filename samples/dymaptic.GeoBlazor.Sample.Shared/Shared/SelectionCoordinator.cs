using dymaptic.GeoBlazor.Components;

namespace dymaptic.GeoBlazor.Sample.Shared.Shared;

/// <summary>
///     Keeps a sample page's single-feature selection consistent when asynchronous work overlaps.
/// </summary>
/// <remarks>
///     Selection costs several round trips (hit test, query, highlight), which run slower in V5 than in V4. A
///     second click can therefore start before the first selection finishes. <see cref="QueueLatestAsync" /> runs
///     one request at a time and keeps only the newest request that arrived during the run, so the page ends on the
///     feature the user clicked last. The highlight methods serialize the handle swap: ArcGIS reference-counts
///     highlights, so the new handle is recorded before the old one is removed and no handle is orphaned.
/// </remarks>
public sealed class SelectionCoordinator
{
    private readonly SemaphoreSlim _highlightLock = new(1, 1);
    private Func<Task>? _pending;
    private ResourceHandle? _highlightHandle;
    private bool _queueRunning;

    /// <summary>
    ///     Runs <paramref name="work" /> one request at a time. A request that arrives while another is running
    ///     replaces any earlier waiting request, so only the newest one runs next.
    /// </summary>
    public async Task QueueLatestAsync(Func<Task> work)
    {
        _pending = work;

        if (_queueRunning)
        {
            return;
        }

        _queueRunning = true;

        try
        {
            while (_pending is not null)
            {
                Func<Task> next = _pending;
                _pending = null;
                await next();
            }
        }
        finally
        {
            _queueRunning = false;
        }
    }

    /// <summary>
    ///     Creates the next highlight and replaces the current one, serializing the swap so overlapping selections
    ///     cannot both see no current handle and each leave a stray highlight behind.
    /// </summary>
    public async Task ReplaceHighlightAsync(Func<Task<ResourceHandle?>> createHighlight)
    {
        await _highlightLock.WaitAsync();

        try
        {
            ResourceHandle? newHandle = await createHighlight();
            ResourceHandle? oldHandle = _highlightHandle;
            _highlightHandle = newHandle;

            if (oldHandle is not null)
            {
                await oldHandle.Remove();
            }
        }
        finally
        {
            _highlightLock.Release();
        }
    }

    /// <summary>
    ///     Removes the current highlight, if any.
    /// </summary>
    public async Task ClearHighlightAsync()
    {
        await _highlightLock.WaitAsync();

        try
        {
            ResourceHandle? handle = _highlightHandle;
            _highlightHandle = null;

            if (handle is not null)
            {
                await handle.Remove();
            }
        }
        finally
        {
            _highlightLock.Release();
        }
    }
}
