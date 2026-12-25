using System;
using System.Globalization;
using System.Text;

namespace Simam.Otel
{
    /// <summary>
    /// What a collector turned down while answering 200. Default means it took everything. Reading never throws: a
    /// collector may answer with anything, and an answer that makes no sense counts as a full success.
    /// </summary>
    public readonly struct PartialSuccess
    {
        public PartialSuccess(long rejected, string message)
        {
            Rejected = rejected;
            Message = message;
        }

        /// <summary>How many spans or data points it turned down.</summary>
        public long Rejected { get; }

        /// <summary>Why, in the collector's words, or null. It can be there with nothing rejected, as a warning.</summary>
        public string Message { get; }

        // The trace and metrics answers have the same shape: field 1 holds a message with the number in field 1 and
        // the text in field 2.
        internal static PartialSuccess FromProtobuf(byte[] response)
        {
            if (response == null) return default;

            var outer = new Reader(response, 0, response.Length);
            while (outer.TryReadField(out var field))
            {
                if (field != 1 || !outer.IsBytes) continue;

                long rejected = 0;
                string message = null;
                var inner = new Reader(response, outer.Start, outer.End);
                while (inner.TryReadField(out field))
                {
                    if (field == 1 && !inner.IsBytes) rejected = (long)inner.Number;
                    if (field == 2 && inner.IsBytes) message = Encoding.UTF8.GetString(response, inner.Start, inner.End - inner.Start);
                }

                return inner.Failed ? default : Create(rejected, message);
            }

            return default;
        }

        // Looks for the two names, quotes included. They can't be found inside a string, where quotes are escaped.
        internal static PartialSuccess FromJson(byte[] response)
        {
            if (response == null) return default;

            var json = Encoding.UTF8.GetString(response);
            if (!TryFindValue(json, "\"rejectedSpans\"", out var at)) TryFindValue(json, "\"rejectedDataPoints\"", out at);
            long rejected = 0;
            if (at >= 0)
            {
                // 64-bit numbers are strings in OTLP JSON, but accept a plain one too.
                if (at < json.Length && json[at] == '"') at++;
                var end = at;
                while (end < json.Length && json[end] >= '0' && json[end] <= '9') end++;
                long.TryParse(json.AsSpan(at, end - at), NumberStyles.None, CultureInfo.InvariantCulture, out rejected);
            }

            string message = null;
            if (TryFindValue(json, "\"errorMessage\"", out at) && at < json.Length && json[at] == '"')
            {
                var end = ++at;
                while (end < json.Length && json[end] != '"') end += json[end] == '\\' ? 2 : 1;
                if (end < json.Length) message = json.Substring(at, end - at); // Escapes stay as they are: it's for the log.
            }

            return Create(rejected, message);
        }

        private static PartialSuccess Create(long rejected, string message) =>
            new PartialSuccess(Math.Max(0, rejected), string.IsNullOrEmpty(message) ? null : message);

        private static bool TryFindValue(string json, string name, out int at)
        {
            at = json.IndexOf(name, StringComparison.Ordinal);
            if (at < 0) return false;

            at = SkipSpaces(json, at + name.Length);
            if (at < json.Length && json[at] == ':')
            {
                at = SkipSpaces(json, at + 1);
                return true;
            }

            at = -1;
            return false;
        }

        private static int SkipSpaces(string json, int at)
        {
            while (at < json.Length && char.IsWhiteSpace(json[at])) at++;
            return at;
        }

        /// <summary>Walks the fields of one protobuf message.</summary>
        private struct Reader
        {
            private readonly byte[] data;
            private readonly int limit;
            private int position;

            public Reader(byte[] data, int start, int limit)
            {
                this.data = data;
                this.limit = limit;
                position = start;
                Number = 0;
                Start = End = 0;
                IsBytes = Failed = false;
            }

            public ulong Number { get; private set; }

            /// <summary>Where the current field's bytes start and end, when <see cref="IsBytes"/>.</summary>
            public int Start { get; private set; }

            public int End { get; private set; }

            public bool IsBytes { get; private set; }

            /// <summary>True when it stopped because the data made no sense.</summary>
            public bool Failed { get; private set; }

            public bool TryReadField(out int field)
            {
                field = 0;
                if (position >= limit || Failed) return false;

                Failed = true;
                if (!TryReadVarint(out var tag)) return false;
                field = (int)(tag >> 3);
                IsBytes = false;
                switch (tag & 7)
                {
                    case 0:
                        if (!TryReadVarint(out var number)) return false;
                        Number = number;
                        break;
                    case 1:
                        if (limit - position < 8) return false;
                        position += 8;
                        return Skipped(out field);
                    case 5:
                        if (limit - position < 4) return false;
                        position += 4;
                        return Skipped(out field);
                    case 2:
                        if (!TryReadVarint(out var length) || length > (ulong)(limit - position)) return false;
                        IsBytes = true;
                        Start = position;
                        End = position += (int)length;
                        break;
                    default:
                        return false;
                }

                Failed = false;
                return true;
            }

            // A fixed-size number: nothing we need, so report a field that matches nothing.
            private bool Skipped(out int field)
            {
                field = 0;
                Failed = false;
                return true;
            }

            private bool TryReadVarint(out ulong value)
            {
                value = 0;
                for (var shift = 0; shift < 64 && position < limit; shift += 7)
                {
                    var next = data[position++];
                    value |= (ulong)(next & 0x7f) << shift;
                    if (next < 0x80) return true;
                }

                return false;
            }
        }
    }
}
