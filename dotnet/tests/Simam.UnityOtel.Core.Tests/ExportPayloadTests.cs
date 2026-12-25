using System.IO.Compression;
using Simam.Otel;

namespace Simam.UnityOtel.Core.Tests;

public class ExportPayloadTests
{
    [Fact]
    public void Is_not_compressed_unless_asked()
    {
        var body = new byte[5000];
        var payload = ExportPayload.Create(body, "a/b", OtlpCompression.None);

        payload.Body.ShouldBeSameAs(body);
        payload.ContentType.ShouldBe("a/b");
        payload.ContentEncoding.ShouldBeNull();
    }

    [Fact]
    public void Gzip_gives_back_the_same_bytes()
    {
        var body = Enumerable.Range(0, 5000).Select(i => (byte)(i % 7)).ToArray();
        var payload = ExportPayload.Create(body, "a/b", OtlpCompression.Gzip);

        payload.ContentEncoding.ShouldBe("gzip");
        payload.Body.Length.ShouldBeLessThan(body.Length / 5);
        using var unzipped = new MemoryStream();
        using (var gzip = new GZipStream(new MemoryStream(payload.Body), CompressionMode.Decompress)) gzip.CopyTo(unzipped);
        unzipped.ToArray().ShouldBe(body);
    }

    [Fact]
    public void Small_bodies_are_not_worth_compressing() =>
        ExportPayload.Create(new byte[500], "a/b", OtlpCompression.Gzip).ContentEncoding.ShouldBeNull();
}
