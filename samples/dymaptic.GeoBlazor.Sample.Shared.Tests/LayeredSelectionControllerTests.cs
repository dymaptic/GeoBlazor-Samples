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

        await controller.ReplaceHighlightAsync(layerA, () => Task.FromResult<ResourceHandle?>(handleA));
        Assert.AreSame(layerA, controller.ActiveLayer);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            controller.ReplaceHighlightAsync(layerB, () => throw new InvalidOperationException("create failed")));

        CollectionAssert.AreEqual(new[] { handleA }, removed);
        Assert.IsNull(controller.ActiveLayer);
        Assert.AreEqual(1, popupCloses);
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
        Task replaceB = controller.ReplaceHighlightAsync(layerB, async () =>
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
        Task replaceB = controller.ReplaceHighlightAsync(layerB, async () =>
        {
            await releaseB.Task;
            return handleB;
        });
        Task hideB = controller.HideLayerAsync(layerB);

        releaseB.SetResult();
        await Task.WhenAll(replaceB, hideB);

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

        await controller.ReplaceHighlightAsync(layerA, () => Task.FromResult<ResourceHandle?>(handleA));
        int generation = controller.BeginSelection(layerA);
        await controller.HideLayerAsync(layerA);

        Assert.IsTrue(controller.IsStale(generation));
        Assert.IsNull(controller.ActiveLayer);
        CollectionAssert.AreEqual(new[] { handleA }, removed);
        Assert.AreEqual(1, popupCloses);
    }
}
