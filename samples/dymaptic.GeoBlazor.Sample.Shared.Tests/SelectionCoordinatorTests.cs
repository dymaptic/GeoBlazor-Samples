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
}
