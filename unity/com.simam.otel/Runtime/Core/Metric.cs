using System;
using System.Collections.Generic;

namespace Simam.Otel
{
    /// <summary>
    /// Something measured over the whole run. Values are running totals, never reset, so an export that gets lost is made
    /// good by the next one. Main thread only.
    /// </summary>
    public abstract class Metric
    {
        private protected Metric(string name, string unit, string description)
        {
            if (string.IsNullOrEmpty(name)) throw new ArgumentException("A metric needs a name.", nameof(name));
            Name = name;
            Unit = unit;
            Description = description;
        }

        public string Name { get; }

        /// <summary>A UCUM unit, such as <c>s</c>, <c>By</c> or <c>{frame}</c>.</summary>
        public string Unit { get; }

        public string Description { get; }

        /// <summary>When counting began.</summary>
        public ulong StartUnixNano { get; set; }

        /// <summary>False until something has been recorded. Such a metric isn't sent.</summary>
        public bool HasData { get; private protected set; }
    }

    /// <summary>A total that only goes up.</summary>
    public sealed class Counter : Metric
    {
        public Counter(string name, string unit, string description)
            : base(name, unit, description)
        {
        }

        public long Value { get; private set; }

        /// <summary>Adding zero counts as data: it says "none so far" rather than nothing.</summary>
        public void Add(long amount)
        {
            if (amount < 0) throw new ArgumentOutOfRangeException(nameof(amount), "A counter only goes up.");
            Value += amount;
            HasData = true;
        }

        /// <summary>Follows a total kept elsewhere. Nothing is recorded until it moves.</summary>
        public void RaiseTo(long total)
        {
            if (total > Value) Add(total - Value);
        }
    }

    /// <summary>The latest reading of something that goes up and down.</summary>
    public sealed class Gauge : Metric
    {
        public Gauge(string name, string unit, string description)
            : base(name, unit, description)
        {
        }

        public long Value { get; private set; }

        public void Set(long value)
        {
            Value = value;
            HasData = true;
        }
    }

    /// <summary>How often values fell in each range. Recording allocates nothing, so it can run every frame.</summary>
    public sealed class Histogram : Metric
    {
        private readonly double[] bounds;
        private readonly ulong[] bucketCounts;

        /// <param name="name">The metric's name.</param>
        /// <param name="unit">A UCUM unit.</param>
        /// <param name="description">What it measures.</param>
        /// <param name="bounds">The upper limit of each bucket, rising. One more bucket takes everything above.</param>
        public Histogram(string name, string unit, string description, double[] bounds)
            : base(name, unit, description)
        {
            if (bounds == null) throw new ArgumentNullException(nameof(bounds));
            for (var i = 1; i < bounds.Length; i++)
            {
                if (!(bounds[i] > bounds[i - 1])) throw new ArgumentException("The bounds must rise.", nameof(bounds));
            }

            this.bounds = (double[])bounds.Clone();
            bucketCounts = new ulong[bounds.Length + 1];
        }

        public IReadOnlyList<double> Bounds => bounds;

        public IReadOnlyList<ulong> BucketCounts => bucketCounts;

        public ulong Count { get; private set; }

        public double Sum { get; private set; }

        public double Min { get; private set; }

        public double Max { get; private set; }

        public void Record(double value)
        {
            if (double.IsNaN(value) || double.IsInfinity(value)) return;

            var bucket = 0;
            while (bucket < bounds.Length && value > bounds[bucket]) bucket++;
            bucketCounts[bucket]++;

            Min = Count == 0 ? value : Math.Min(Min, value);
            Max = Count == 0 ? value : Math.Max(Max, value);
            Count++;
            Sum += value;
            HasData = true;
        }
    }
}
