using System;
using System.Globalization;

namespace Simam.Otel
{
    /// <summary>A 16-byte trace id. The default value is all zeros, which W3C Trace Context forbids.</summary>
    public readonly struct TraceId : IEquatable<TraceId>
    {
        internal TraceId(ulong high, ulong low)
        {
            High = high;
            Low = low;
        }

        internal ulong High { get; }

        internal ulong Low { get; }

        public bool IsValid => (High | Low) != 0;

        public static TraceId CreateRandom()
        {
            TraceId id;
            do
            {
                id = new TraceId(Hex.RandomUInt64(), Hex.RandomUInt64());
            }
            while (!id.IsValid);
            return id;
        }

        public bool Equals(TraceId other) => High == other.High && Low == other.Low;

        public override bool Equals(object obj) => obj is TraceId other && Equals(other);

        public override int GetHashCode() => HashCode.Combine(High, Low);

        /// <summary>32 lowercase hex characters.</summary>
        public override string ToString() =>
            High.ToString("x16", CultureInfo.InvariantCulture) + Low.ToString("x16", CultureInfo.InvariantCulture);

        public static bool operator ==(TraceId left, TraceId right) => left.Equals(right);

        public static bool operator !=(TraceId left, TraceId right) => !left.Equals(right);
    }
}
