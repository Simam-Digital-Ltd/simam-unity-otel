using System;
using System.Globalization;

namespace Simam.Otel
{
    internal enum AttributeKind
    {
        Text = 0,
        Boolean = 1,
        Integer = 2,
        FloatingPoint = 3,
    }

    /// <summary>One attribute value: text, true/false, a whole number or a decimal number.</summary>
    public readonly struct AttributeValue
    {
        private readonly string text;
        private readonly long bits;

        private AttributeValue(AttributeKind kind, string text, long bits)
        {
            Kind = kind;
            this.text = text;
            this.bits = bits;
        }

        internal AttributeKind Kind { get; }

        internal string Text => text ?? string.Empty;

        internal bool Boolean => bits != 0;

        internal long Integer => bits;

        internal double FloatingPoint => BitConverter.Int64BitsToDouble(bits);

        public static implicit operator AttributeValue(string value) => new AttributeValue(AttributeKind.Text, value, 0);

        public static implicit operator AttributeValue(bool value) => new AttributeValue(AttributeKind.Boolean, null, value ? 1 : 0);

        public static implicit operator AttributeValue(long value) => new AttributeValue(AttributeKind.Integer, null, value);

        public static implicit operator AttributeValue(double value) =>
            new AttributeValue(AttributeKind.FloatingPoint, null, BitConverter.DoubleToInt64Bits(value));

        /// <summary>The value as text, whatever its kind.</summary>
        public string AsString()
        {
            switch (Kind)
            {
                case AttributeKind.Boolean: return Boolean ? "true" : "false";
                case AttributeKind.Integer: return Integer.ToString(CultureInfo.InvariantCulture);
                case AttributeKind.FloatingPoint: return FloatingPoint.ToString("R", CultureInfo.InvariantCulture);
                default: return Text;
            }
        }

        public override string ToString() => AsString();
    }
}
