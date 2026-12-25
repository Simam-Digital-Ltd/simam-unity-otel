using System;
using System.IO;
using System.IO.Compression;

namespace Simam.Otel
{
    public enum OtlpCompression
    {
        None = 0,

        /// <summary>Smaller requests. OTLP collectors take it, but the Aspire 17 dashboard refuses it.</summary>
        Gzip = 1,
    }

    /// <summary>One request's body and the headers that describe it.</summary>
    public readonly struct ExportPayload
    {
        // Below this, gzip saves too little to be worth the work.
        private const int SmallestToCompress = 1024;

        private ExportPayload(byte[] body, string contentType, string contentEncoding)
        {
            Body = body;
            ContentType = contentType;
            ContentEncoding = contentEncoding;
        }

        public byte[] Body { get; }

        public string ContentType { get; }

        /// <summary>The Content-Encoding header, or null to leave it out.</summary>
        public string ContentEncoding { get; }

        public static ExportPayload Create(byte[] body, string contentType, OtlpCompression compression)
        {
            if (body == null) throw new ArgumentNullException(nameof(body));
            if (compression != OtlpCompression.Gzip || body.Length < SmallestToCompress)
            {
                return new ExportPayload(body, contentType, null);
            }

            using (var zipped = new MemoryStream())
            {
                using (var gzip = new GZipStream(zipped, CompressionLevel.Fastest, true)) gzip.Write(body, 0, body.Length);
                return new ExportPayload(zipped.ToArray(), contentType, "gzip");
            }
        }
    }
}
