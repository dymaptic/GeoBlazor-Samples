using dymaptic.GeoBlazor.Components;
using dymaptic.GeoBlazor.Sample.Shared.Shared;

namespace dymaptic.GeoBlazor.Sample.Shared.Tests;

[TestClass]
public class SelectionCoordinatorTests
{
    [TestMethod]
    public async Task QueuedWorkRunsSeriallyAndOnlyTheNewestWaitingRequestRuns()
    {
        SelectionCoordinator coordinator = new();
        List<int> ran = [];
        TaskCompletionSource releaseFirst = new(TaskCreationOptions.RunContinuationsAsynchronously);
        int active = 0;
        int maxActive = 0;

        Task first = coordinator.QueueLatestAsync(async () =>
        {
            maxActive = Math.Max(maxActive, ++active);
            ran.Add(1);
            await releaseFirst.Task;
            active--;
        });
        Task second = coordinator.QueueLatestAsync(() =>
        {
            maxActive = Math.Max(maxActive, ++active);
            ran.Add(2);
            active--;
            return Task.CompletedTask;
        });
        Task third = coordinator.QueueLatestAsync(() =>
        {
            maxActive = Math.Max(maxActive, ++active);
            ran.Add(3);
            active--;
            return Task.CompletedTask;
        });

        Assert.HasCount(1, ran);
        releaseFirst.SetResult();
        await Task.WhenAll(first, second, third);

        CollectionAssert.AreEqual(new[] { 1, 3 }, ran);
        Assert.AreEqual(1, maxActive);
    }

    [TestMethod]
    public async Task FaultedRequestDoesNotStrandTheNewestWaitingRequest()
    {
        SelectionCoordinator coordinator = new();
        List<int> ran = [];
        TaskCompletionSource releaseFirst = new(TaskCreationOptions.RunContinuationsAsynchronously);

        Task first = coordinator.QueueLatestAsync(async () =>
        {
            ran.Add(1);
            await releaseFirst.Task;
            throw new InvalidOperationException("selection failed");
        });
        Task second = coordinator.QueueLatestAsync(() =>
        {
            ran.Add(2);
            return Task.CompletedTask;
        });
        Task third = coordinator.QueueLatestAsync(() =>
        {
            ran.Add(3);
            return Task.CompletedTask;
        });

        releaseFirst.SetResult();
        await Task.WhenAll(first, second, third);

        CollectionAssert.AreEqual(new[] { 1, 3 }, ran);
    }

    [TestMethod]
    public async Task ClearWaitingBehindSelectionRemovesTheNewHandle()
    {
        List<ResourceHandle> removed = [];
        SelectionCoordinator coordinator = new(handle =>
        {
            removed.Add(handle);
            return Task.CompletedTask;
        });
        ResourceHandle handle = new();
        TaskCompletionSource releaseCreate = new(TaskCreationOptions.RunContinuationsAsynchronously);

        Task replace = coordinator.ReplaceHighlightAsync(async () =>
        {
            await releaseCreate.Task;
            return handle;
        });
        Task clear = coordinator.ClearHighlightAsync();

        releaseCreate.SetResult();
        await Task.WhenAll(replace, clear);

        Assert.HasCount(1, removed);
        Assert.AreSame(handle, removed[0]);
    }

    [TestMethod]
    public async Task FailedRemovalIsRetriedByTheNextOperation()
    {
        ResourceHandle first = new();
        ResourceHandle second = new();
        List<ResourceHandle> removed = [];
        bool failFirstRemoval = true;
        SelectionCoordinator coordinator = new(handle =>
        {
            if (failFirstRemoval && ReferenceEquals(handle, first))
            {
                failFirstRemoval = false;
                throw new InvalidOperationException("remove failed");
            }

            removed.Add(handle);
            return Task.CompletedTask;
        });

        await coordinator.ReplaceHighlightAsync(() => Task.FromResult<ResourceHandle?>(first));
        await coordinator.ReplaceHighlightAsync(() => Task.FromResult<ResourceHandle?>(second));
        await coordinator.ClearHighlightAsync();

        CollectionAssert.AreEquivalent(new[] { first, second }, removed);
    }

    [TestMethod]
    public async Task StaleHandleIsRetriedEvenWhenNewHighlightCreationFails()
    {
        ResourceHandle first = new();
        ResourceHandle second = new();
        List<ResourceHandle> removed = [];
        bool failFirstRemoval = true;
        SelectionCoordinator coordinator = new(handle =>
        {
            if (failFirstRemoval && ReferenceEquals(handle, first))
            {
                failFirstRemoval = false;
                throw new InvalidOperationException("remove failed");
            }

            removed.Add(handle);
            return Task.CompletedTask;
        });

        await coordinator.ReplaceHighlightAsync(() => Task.FromResult<ResourceHandle?>(first));
        await coordinator.ReplaceHighlightAsync(() => Task.FromResult<ResourceHandle?>(second));

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            coordinator.ReplaceHighlightAsync(() => throw new InvalidOperationException("create failed")));
        CollectionAssert.AreEqual(new[] { first }, removed);

        await coordinator.ClearHighlightAsync();

        CollectionAssert.AreEquivalent(new[] { first, second }, removed);
    }

    [TestMethod]
    public async Task FailedHighlightCreationKeepsTheCurrentHandle()
    {
        ResourceHandle first = new();
        List<ResourceHandle> removed = [];
        SelectionCoordinator coordinator = new(handle =>
        {
            removed.Add(handle);
            return Task.CompletedTask;
        });

        await coordinator.ReplaceHighlightAsync(() => Task.FromResult<ResourceHandle?>(first));

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            coordinator.ReplaceHighlightAsync(() => throw new InvalidOperationException("create failed")));

        Assert.HasCount(0, removed);
        await coordinator.ClearHighlightAsync();
        CollectionAssert.AreEqual(new[] { first }, removed);
    }
}
