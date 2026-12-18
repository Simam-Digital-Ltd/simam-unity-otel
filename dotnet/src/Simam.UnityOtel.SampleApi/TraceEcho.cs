using System.Diagnostics;

namespace Simam.UnityOtel.SampleApi;

/// <summary>The trace and span ids the API saw for a request, as lowercase W3C hex.</summary>
internal sealed record TraceEcho(string? TraceId, string? SpanId)
{
    public static TraceEcho From(Activity? activity) =>
        activity is null
            ? new TraceEcho(null, null)
            : new TraceEcho(activity.TraceId.ToHexString(), activity.SpanId.ToHexString());
}
