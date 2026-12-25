using System.Text;
using Google.Protobuf;
using OpenTelemetry.Proto.Collector.Metrics.V1;
using OpenTelemetry.Proto.Collector.Trace.V1;
using Simam.Otel;

namespace Simam.UnityOtel.Core.Tests;

/// <summary>A collector can answer 200 and still turn some of it down.</summary>
public class PartialSuccessTests
{
    private static readonly IOtlpEncoder Protobuf = new OtlpProtobufEncoder();
    private static readonly IOtlpEncoder Json = new OtlpJsonEncoder();

    [Fact]
    public void Reads_rejected_spans_from_protobuf()
    {
        var response = new ExportTraceServiceResponse { PartialSuccess = new() { RejectedSpans = 300, ErrorMessage = "too old – sorry" } };

        Read(Protobuf, response.ToByteArray()).ShouldBe((300, "too old – sorry"));
    }

    [Fact]
    public void Reads_rejected_data_points_from_protobuf()
    {
        var response = new ExportMetricsServiceResponse { PartialSuccess = new() { RejectedDataPoints = 2, ErrorMessage = "x" } };

        Read(Protobuf, response.ToByteArray()).ShouldBe((2, "x"));
    }

    [Theory]
    [InlineData("""{"partialSuccess":{"rejectedSpans":"3","errorMessage":"too old"}}""", 3, "too old")]
    [InlineData("""{ "partialSuccess" : { "errorMessage" : "no", "rejectedDataPoints" : 4 } }""", 4, "no")]
    [InlineData("""{"partialSuccess":{"errorMessage":"only a warning"}}""", 0, "only a warning")]
    [InlineData("""{"partialSuccess":{"errorMessage":"say \"rejectedSpans\":9","rejectedSpans":"1"}}""", 1, "say \\\"rejectedSpans\\\":9")]
    public void Reads_json(string response, long rejected, string message) =>
        Read(Json, Encoding.UTF8.GetBytes(response)).ShouldBe((rejected, message));

    [Theory]
    [InlineData("")]
    [InlineData("{}")]
    [InlineData("""{"partialSuccess":{}}""")]
    [InlineData("OK")]
    [InlineData("<html>\"rejectedSpans\"</html>")]
    [InlineData("""{"partialSuccess":{"rejectedSpans":""")]
    [InlineData("""{"partialSuccess":{"rejectedSpans":"-3"}}""")]
    [InlineData("""{"partialSuccess":{"errorMessage":"cut o""")]
    public void Anything_else_is_a_full_success(string response)
    {
        Read(Json, Encoding.UTF8.GetBytes(response)).ShouldBe((0, null));
        Read(Protobuf, Encoding.UTF8.GetBytes(response)).ShouldBe((0, null));
    }

    [Fact]
    public void Copes_with_every_way_a_protobuf_answer_can_be_cut_short()
    {
        var whole = new ExportTraceServiceResponse { PartialSuccess = new() { RejectedSpans = 300, ErrorMessage = "x" } }.ToByteArray();
        for (var length = 0; length < whole.Length; length++) Read(Protobuf, whole[..length]).Rejected.ShouldBe(0);
        Read(Protobuf, null).ShouldBe((0, null));
        Read(Json, null).ShouldBe((0, null));
    }

    [Fact]
    public void Survives_random_bytes()
    {
        var random = new Random(5);
        for (var i = 0; i < 20_000; i++)
        {
            var bytes = new byte[random.Next(40)];
            random.NextBytes(bytes);
            if (bytes.Length > 0) bytes[0] = 0x0a;
            Read(Protobuf, bytes).Rejected.ShouldBeGreaterThanOrEqualTo(0);
        }
    }

    private static (long Rejected, string? Message) Read(IOtlpEncoder encoder, byte[]? response)
    {
        var result = encoder.ReadPartialSuccess(response);
        return (result.Rejected, result.Message);
    }
}
