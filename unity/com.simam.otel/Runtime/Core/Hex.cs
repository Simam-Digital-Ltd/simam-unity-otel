using System;
using System.Security.Cryptography;

namespace Simam.Otel
{
    /// <summary>Lowercase-only hex, as W3C Trace Context requires, and random ids.</summary>
    internal static class Hex
    {
        /// <summary>Reads <paramref name="length"/> (at most 16) lowercase hex characters.</summary>
        public static bool TryParse(string text, int start, int length, out ulong value)
        {
            value = 0;
            for (var i = start; i < start + length; i++)
            {
                var c = text[i];
                int digit;
                if (c >= '0' && c <= '9') digit = c - '0';
                else if (c >= 'a' && c <= 'f') digit = c - 'a' + 10;
                else return false;
                value = (value << 4) | (uint)digit;
            }

            return true;
        }

        public static ulong RandomUInt64()
        {
            Span<byte> bytes = stackalloc byte[8];
            RandomNumberGenerator.Fill(bytes);
            return BitConverter.ToUInt64(bytes);
        }
    }
}
