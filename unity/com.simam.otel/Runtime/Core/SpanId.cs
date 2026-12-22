using System;
using System.Globalization;

namespace Simam.Otel
{
    /// <summary>An 8-byte span id. The default value is all zeros, which means "no span".</summary>
    public readonly struct SpanId : IEquatable<SpanId>
    {
        internal SpanId(ulong value) => Value = value;

        internal ulong Value { get; }

        public bool IsValid => Value != 0;

        public static SpanId CreateRandom()
        {
            SpanId id;
            do
            {
                id = new SpanId(Hex.RandomUInt64());
            }
            while (!id.IsValid);
            return id;
        }

        public bool Equals(SpanId other) => Value == other.Value;

        public override bool Equals(object obj) => obj is SpanId other && Equals(other);

        public override int GetHashCode() => Value.GetHashCode();

        /// <summary>16 lowercase hex characters.</summary>
        public override string ToString() => Value.ToString("x16", CultureInfo.InvariantCulture);

        public static bool operator ==(SpanId left, SpanId right) => left.Equals(right);

        public static bool operator !=(SpanId left, SpanId right) => !left.Equals(right);
    }
}
