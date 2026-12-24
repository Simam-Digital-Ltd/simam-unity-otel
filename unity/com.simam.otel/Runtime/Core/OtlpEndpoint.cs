using System;

namespace Simam.Otel
{
    /// <summary>Turns the collector's base address into the addresses telemetry is posted to.</summary>
    public static class OtlpEndpoint
    {
        private const string TracesPath = "/v1/traces";
        private const string MetricsPath = "/v1/metrics";

        public static string Traces(string endpoint) => BaseOf(endpoint) + TracesPath;

        public static string Metrics(string endpoint) => BaseOf(endpoint) + MetricsPath;

        // Accepts the full traces address too, since that is what some collectors show.
        private static string BaseOf(string endpoint)
        {
            var url = (endpoint ?? string.Empty).Trim().TrimEnd('/');
            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)
                || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            {
                throw new ArgumentException(
                    "The collector endpoint must be an http or https address, such as http://localhost:18720.", nameof(endpoint));
            }

            return url.EndsWith(TracesPath, StringComparison.Ordinal) ? url.Substring(0, url.Length - TracesPath.Length) : url;
        }
    }
}
