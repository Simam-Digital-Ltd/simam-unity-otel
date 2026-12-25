using Simam.Otel;

namespace Simam.UnityOtel.Core.Tests;

public class BatchQueueTests
{
    [Fact]
    public void Takes_items_in_order_up_to_the_batch_size()
    {
        var queue = Filled(capacity: 10, count: 5);

        queue.Take(3).ShouldBe([1, 2, 3]);
        queue.Take(3).ShouldBe([4, 5]);
        queue.Take(3).ShouldBeEmpty();
    }

    [Fact]
    public void Drops_the_oldest_when_full_and_counts_the_drops()
    {
        var queue = Filled(capacity: 3, count: 5);

        queue.Count.ShouldBe(3);
        queue.DroppedCount.ShouldBe(2);
        queue.Take(10).ShouldBe([3, 4, 5]);
    }

    [Fact]
    public void Keeps_order_when_adding_and_taking_are_mixed()
    {
        var queue = Filled(capacity: 3, count: 3);
        queue.Take(2);
        queue.Add(4);
        queue.Add(5);

        queue.Take(10).ShouldBe([3, 4, 5]);
        queue.DroppedCount.ShouldBe(0);
    }

    [Fact]
    public void A_taken_batch_is_not_changed_by_later_adds()
    {
        // A batch waits for its web request (and retries) while new spans keep arriving.
        var queue = Filled(capacity: 2, count: 2);
        var batch = queue.Take(2);
        queue.Add(3);
        queue.Add(4);

        batch.ShouldBe([1, 2]);
    }

    [Fact]
    public void Items_put_back_go_to_the_front()
    {
        var queue = Filled(capacity: 5, count: 4);
        var batch = queue.Take(2);
        queue.Add(5);
        queue.PutBack(batch);

        queue.Take(10).ShouldBe([1, 2, 3, 4, 5]);
        queue.DroppedCount.ShouldBe(0);
    }

    [Fact]
    public void Putting_back_more_than_fits_drops_the_oldest()
    {
        var queue = Filled(capacity: 3, count: 3);
        var batch = queue.Take(3);
        queue.Add(4);
        queue.Add(5);
        queue.PutBack(batch);

        queue.DroppedCount.ShouldBe(2);
        queue.Take(10).ShouldBe([3, 4, 5]);
    }

    [Fact]
    public void Capacity_must_be_positive() =>
        Should.Throw<ArgumentOutOfRangeException>(() => new BatchQueue<int>(0));

    private static BatchQueue<int> Filled(int capacity, int count)
    {
        var queue = new BatchQueue<int>(capacity);
        for (var i = 1; i <= count; i++) queue.Add(i);
        return queue;
    }
}
