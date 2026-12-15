using dymaptic.GeoBlazor.Components;
using dymaptic.GeoBlazor.Sample.Shared.Shared;

namespace dymaptic.GeoBlazor.Sample.Shared.Tests;

[TestClass]
public class LayeredSelectionControllerTests
{
    [TestMethod]
    public async Task FailedHighlightCreationClearsPreviousSelectionAndClosesPopup()
    {
        ResourceHandle handleA = new();
        List<ResourceHandle> removed = [];
        int popupCloses = 0;
        SelectionCoordinator coordinator = new(handle =>
        {
            removed.Add(handle);
            return Task.CompletedTask;
        });
        LayeredSelectionController controller = new(coordinator, () =>
        {
            popupCloses++;
            return Task.CompletedTask;
        });
        object layerA = new();
        object layerB = new();

        int generationA = await controller.ReplaceHighlightAsync(layerA,
            () => Task.FromResult<ResourceHandle?>(handleA));
        Assert.AreSame(layerA, controller.ActiveLayer);
        Assert.IsFalse(controller.IsStale(generationA));

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            controller.ReplaceHighlightAsync(layerB, () => throw new InvalidOperationException("create failed")));

        CollectionAssert.AreEqual(new[] { handleA }, removed);
        Assert.IsNull(controller.ActiveLayer);
        Assert.AreEqual(1, popupCloses);
    }

    [TestMethod]
    public async Task HighlightCreationAndCleanupFailuresAreBothPreserved()
    {
        InvalidOperationException highlightError = new("create failed");
        InvalidOperationException popupError = new("popup failed");
        SelectionCoordinator coordinator = new(_ => Task.CompletedTask);
        LayeredSelectionController controller = new(coordinator, () => throw popupError);

        AggregateException exception = await Assert.ThrowsAsync<AggregateException>(() =>
            controller.ReplaceHighlightAsync(new object(), () => throw highlightError));

        CollectionAssert.Contains(exception.InnerExceptions, highlightError);
        CollectionAssert.Contains(exception.InnerExceptions, popupError);
        Assert.IsNull(controller.ActiveLayer);
    }

    [TestMethod]
    public async Task HidingInactiveLayerPreservesActiveReplacement()
    {
        ResourceHandle handleA = new();
        ResourceHandle handleB = new();
        List<ResourceHandle> removed = [];
        int popupCloses = 0;
        SelectionCoordinator coordinator = new(handle =>
        {
            removed.Add(handle);
            return Task.CompletedTask;
        });
        LayeredSelectionController controller = new(coordinator, () =>
        {
            popupCloses++;
            return Task.CompletedTask;
        });
        object layerA = new();
        object layerB = new();
        TaskCompletionSource releaseB = new(TaskCreationOptions.RunContinuationsAsynchronously);

        await controller.ReplaceHighlightAsync(layerA, () => Task.FromResult<ResourceHandle?>(handleA));
        Task<int> replaceB = controller.ReplaceHighlightAsync(layerB, async () =>
        {
            await releaseB.Task;
            return handleB;
        });
        Task hideA = controller.HideLayerAsync(layerA);

        releaseB.SetResult();
        await Task.WhenAll(replaceB, hideA);

        Assert.AreSame(layerB, controller.ActiveLayer);
        CollectionAssert.AreEqual(new[] { handleA }, removed);
        Assert.AreEqual(0, popupCloses);
    }

    [TestMethod]
    public async Task HidingActiveLayerDuringHighlightCreationClearsNewHandleAndClosesPopup()
    {
        ResourceHandle handleA = new();
        ResourceHandle handleB = new();
        List<ResourceHandle> removed = [];
        int popupCloses = 0;
        SelectionCoordinator coordinator = new(handle =>
        {
            removed.Add(handle);
            return Task.CompletedTask;
        });
        LayeredSelectionController controller = new(coordinator, () =>
        {
            popupCloses++;
            return Task.CompletedTask;
        });
        object layerA = new();
        object layerB = new();
        TaskCompletionSource releaseB = new(TaskCreationOptions.RunContinuationsAsynchronously);

        await controller.ReplaceHighlightAsync(layerA, () => Task.FromResult<ResourceHandle?>(handleA));
        Task<int> replaceB = controller.ReplaceHighlightAsync(layerB, async () =>
        {
            await releaseB.Task;
            return handleB;
        });
        Task hideB = controller.HideLayerAsync(layerB);

        releaseB.SetResult();
        await Task.WhenAll(replaceB, hideB);

        Assert.IsTrue(controller.IsStale(await replaceB));
        Assert.IsNull(controller.ActiveLayer);
        CollectionAssert.AreEquivalent(new[] { handleA, handleB }, removed);
        Assert.AreEqual(1, popupCloses);
    }

    [TestMethod]
    public async Task HidingActiveLayerInvalidatesItsSelectionGeneration()
    {
        ResourceHandle handleA = new();
        List<ResourceHandle> removed = [];
        int popupCloses = 0;
        SelectionCoordinator coordinator = new(handle =>
        {
            removed.Add(handle);
            return Task.CompletedTask;
        });
        LayeredSelectionController controller = new(coordinator, () =>
        {
            popupCloses++;
            return Task.CompletedTask;
        });
        object layerA = new();

        int generation = await controller.ReplaceHighlightAsync(layerA,
            () => Task.FromResult<ResourceHandle?>(handleA));
        await controller.HideLayerAsync(layerA);

        Assert.IsTrue(controller.IsStale(generation));
        Assert.IsNull(controller.ActiveLayer);
        CollectionAssert.AreEqual(new[] { handleA }, removed);
        Assert.AreEqual(1, popupCloses);
    }
}
