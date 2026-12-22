using System;
using System.Globalization;

namespace Simam.Otel
{
    /// <summary>How a web request finished, apart from its status code.</summary>
    public enum HttpOutcome
    {
        /// <summary>A response arrived. The status code says whether it was an error.</summary>
        Completed = 0,

        /// <summary>The game cancelled the request. Not an error.</summary>
        Cancelled = 1,

        Timeout = 2,

        ConnectionError = 3,

        /// <summary>A response arrived but couldn't be processed.</summary>
        DataProcessingError = 4,
    }

    /// <summary>
    /// Client spans for web requests, following the OpenTelemetry HTTP conventions
    /// (https://opentelemetry.io/docs/specs/semconv/http/http-spans/).
    /// </summary>
    public static class HttpClientSpan
    {
        private const string OtherMethod = "_OTHER";

        /// <param name="tracer">Starts the span.</param>
        /// <param name="method">The HTTP method, in capitals.</param>
        /// <param name="url">Only the scheme, host, port and path of an http(s) URL are recorded.</param>
        /// <param name="urlTemplate">The path with placeholders, such as <c>/levels/{id}</c>. Goes in the span name.</param>
        /// <param name="parent">The span this request belongs to, or default to start a new trace.</param>
        public static Span Start(Tracer tracer, string method, string url, string urlTemplate, TraceParent parent)
        {
            if (tracer == null) throw new ArgumentNullException(nameof(tracer));

            var known = IsKnown(method);
            var name = known ? method : "HTTP";
            var hasTemplate = !string.IsNullOrEmpty(urlTemplate);
            var span = tracer.StartSpan(hasTemplate ? name + " " + urlTemplate : name, SpanKind.Client, parent);
            if (!span.IsRecording) return span;

            span.SetAttribute(AttributeNames.HttpRequestMethod, known ? method : OtherMethod);
            if (!known && !string.IsNullOrEmpty(method)) span.SetAttribute(AttributeNames.HttpRequestMethodOriginal, method);
            if (hasTemplate) span.SetAttribute(AttributeNames.UrlTemplate, urlTemplate);
            SetUrl(span, url);
            return span;
        }

        /// <summary>Ends the span. Pass 0 as the status code if no response arrived.</summary>
        public static void End(Span span, int statusCode, HttpOutcome outcome)
        {
            if (span == null) throw new ArgumentNullException(nameof(span));

            if (statusCode > 0) span.SetAttribute(AttributeNames.HttpResponseStatusCode, statusCode);
            var error = ErrorType(statusCode, outcome);
            if (error != null)
            {
                span.SetAttribute(AttributeNames.ErrorType, error);
                span.SetError();
            }

            span.End();
        }

        private static string ErrorType(int statusCode, HttpOutcome outcome)
        {
            switch (outcome)
            {
                case HttpOutcome.Cancelled: return null;
                case HttpOutcome.Timeout: return "timeout";
                case HttpOutcome.ConnectionError: return "connection_error";
                case HttpOutcome.DataProcessingError: return "data_processing_error";
                default: return statusCode >= 400 ? statusCode.ToString(CultureInfo.InvariantCulture) : null;
            }
        }

        private static void SetUrl(Span span, string url)
        {
            // Only http(s): a file URL can hold the player's user name.
            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)
                || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            {
                return;
            }

            // These components leave out the user name, password, query and fragment.
            span.SetAttribute(AttributeNames.UrlFull,
                uri.GetComponents(UriComponents.SchemeAndServer | UriComponents.Path, UriFormat.UriEscaped));
            span.SetAttribute(AttributeNames.ServerAddress, uri.Host);
            span.SetAttribute(AttributeNames.ServerPort, uri.Port);
        }

        private static bool IsKnown(string method)
        {
            switch (method)
            {
                case "CONNECT":
                case "DELETE":
                case "GET":
                case "HEAD":
                case "OPTIONS":
                case "PATCH":
                case "POST":
                case "PUT":
                case "QUERY":
                case "TRACE":
                    return true;
                default:
                    return false;
            }
        }
    }
}
