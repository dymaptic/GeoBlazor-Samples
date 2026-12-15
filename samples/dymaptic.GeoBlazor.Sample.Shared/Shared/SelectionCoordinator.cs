using dymaptic.GeoBlazor.Components;

namespace dymaptic.GeoBlazor.Sample.Shared.Shared;

/// <summary>
///     Keeps a sample page's single-feature selection consistent when asynchronous work overlaps.
/// </summary>
/// <remarks>
///     Selection costs several round trips (hit test, query, highlight), which run slower in V5 than in V4. A
///     second click can therefore start before the first selection finishes. <see cref="QueueLatestAsync" /> runs
///     one request at a time and keeps only the newest request that arrived during the run, so the page ends on the
///     feature the user clicked last. A call that arrives while another request is running returns once its work
///     is queued; only the newest waiting request runs next. The highlight methods serialize the handle swap: ArcGIS
///     reference-counts highlights, so the new handle is recorded before the old one is removed and no handle is
///     orphaned.
/// </remarks>
internal sealed class SelectionCoordinator
{
    internal SelectionCoordinator(Func<ResourceHandle, Task>? removeHandle = null)
    {
        _removeHandle = removeHandle ?? (handle => handle.Remove());
    }

    /// <summary>
    ///     Runs <paramref name="work" /> one request at a time. A request that arrives while another is running
    ///     replaces any earlier waiting request, so only the newest one runs next. A fault is logged and does not
    ///     stop the queue, so a newer waiting request still runs.
    /// </summary>
    public async Task QueueLatestAsync(Func<Task> work)
    {
        lock (_queueGate)
        {
            _pending = work;

            if (_queueRunning)
            {
                return;
            }

            _queueRunning = true;
        }

        try
        {
            while (true)
            {
                Func<Task>? next;

                lock (_queueGate)
                {
                    next = _pending;
                    _pending = null;

                    if (next is null)
                    {
                        _queueRunning = false;
                        return;
                    }
                }

                try
                {
                    await next();
                }
                catch (Exception ex)
                {
                    Console.WriteLine(ex);
                }
            }
        }
        catch
        {
            lock (_queueGate)
            {
                _queueRunning = false;
            }

            throw;
        }
    }

    /// <summary>
    ///     Creates the next highlight and replaces the current one, serializing the swap so overlapping selections
    ///     cannot both see no current handle and each leave a stray highlight behind. A handle whose removal fails
    ///     is kept and retried on the next clear or replacement.
    /// </summary>
    public async Task ReplaceHighlightAsync(Func<Task<ResourceHandle?>> createHighlight)
    {
        await _highlightLock.WaitAsync();

        try
        {
            await RetryStaleHandlesAsync();
            ResourceHandle? newHandle = await createHighlight();
            ResourceHandle? oldHandle = _highlightHandle;
            _highlightHandle = newHandle;

            if (oldHandle is not null)
            {
                await TryRemoveAsync(oldHandle);
            }
        }
        finally
        {
            _highlightLock.Release();
        }
    }

    /// <summary>
    ///     Removes the current highlight, if any, and retries any earlier handle whose removal failed.
    /// </summary>
    public async Task ClearHighlightAsync()
    {
        await _highlightLock.WaitAsync();

        try
        {
            ResourceHandle? handle = _highlightHandle;
            _highlightHandle = null;
            await RetryStaleHandlesAsync();

            if (handle is not null)
            {
                await TryRemoveAsync(handle);
            }
        }
        finally
        {
            _highlightLock.Release();
        }
    }

    private async Task TryRemoveAsync(ResourceHandle handle)
    {
        try
        {
            await _removeHandle(handle);
        }
        catch (Exception ex)
        {
            Console.WriteLine(ex);
            _staleHandles.Add(handle);
        }
    }

    private async Task RetryStaleHandlesAsync()
    {
        if (_staleHandles.Count == 0)
        {
            return;
        }

        ResourceHandle[] stale = [.. _staleHandles];
        _staleHandles.Clear();

        foreach (ResourceHandle handle in stale)
        {
            await TryRemoveAsync(handle);
        }
    }

    private readonly object _queueGate = new();
    private readonly SemaphoreSlim _highlightLock = new(1, 1);
    private readonly Func<ResourceHandle, Task> _removeHandle;
    private readonly List<ResourceHandle> _staleHandles = [];
    private Func<Task>? _pending;
    private ResourceHandle? _highlightHandle;
    private bool _queueRunning;
}
