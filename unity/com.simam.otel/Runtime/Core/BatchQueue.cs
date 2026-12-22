using System;
using System.Collections.Generic;

namespace Simam.Otel
{
    /// <summary>
    /// Holds finished items until the next export. Its size is fixed, so telemetry can't eat the game's memory while the
    /// collector is away: when full, the oldest item goes. Not thread-safe; use it from Unity's main thread.
    /// </summary>
    public sealed class BatchQueue<T>
    {
        private readonly Queue<T> items = new Queue<T>();
        private readonly int capacity;

        public BatchQueue(int capacity)
        {
            if (capacity < 1) throw new ArgumentOutOfRangeException(nameof(capacity), "Must be at least 1.");
            this.capacity = capacity;
        }

        public int Count => items.Count;

        /// <summary>How many items have been thrown away because the queue was full.</summary>
        public long DroppedCount { get; private set; }

        public void Add(T item)
        {
            if (items.Count == capacity)
            {
                items.Dequeue();
                DroppedCount++;
            }

            items.Enqueue(item);
        }

        /// <summary>Removes and returns up to <paramref name="maxCount"/> items, oldest first.</summary>
        public T[] Take(int maxCount)
        {
            var batch = new T[Math.Min(maxCount, items.Count)];
            for (var i = 0; i < batch.Length; i++) batch[i] = items.Dequeue();
            return batch;
        }
    }
}
