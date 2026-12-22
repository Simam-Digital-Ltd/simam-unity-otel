using System;

namespace Simam.Otel
{
    /// <summary>Turns the collector's base address into the address spans are posted to.</summary>
    public static class OtlpEndpoint
    {
        private const string TracesPath = "/v1/traces";

        public static string Traces(string endpoint)
        {
            var url = (endpoint ?? string.Empty).Trim().TrimEnd('/');
            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)
                || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            {
                throw new ArgumentException(
                    "The collector endpoint must be an http or https address, such as http://localhost:18720.", nameof(endpoint));
            }

            return url.EndsWith(TracesPath, StringComparison.Ordinal) ? url : url + TracesPath;
        }
    }
}
