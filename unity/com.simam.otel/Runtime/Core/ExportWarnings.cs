using System;
using System.Collections.Generic;

namespace Simam.Otel
{
    /// <summary>Explains why the collector isn't taking telemetry. Says each thing once, so it can't flood the log.</summary>
    public sealed class ExportWarnings
    {
        private const int MaxMessageLength = 200;

        private readonly HashSet<int> warnedAbout = new HashSet<int>();
        private readonly Action<string> warn;
        private bool warnedAboutPartialSuccess;

        public ExportWarnings(Action<string> warn) => this.warn = warn ?? throw new ArgumentNullException(nameof(warn));

        /// <summary>Call it for every accepted request. It only speaks up when something was turned down.</summary>
        public void Accepted(PartialSuccess answer)
        {
            if (warnedAboutPartialSuccess || (answer.Rejected == 0 && answer.Message == null)) return;

            warnedAboutPartialSuccess = true;
            var why = answer.Message ?? "It didn't say why.";
            if (why.Length > MaxMessageLength) why = why.Substring(0, MaxMessageLength) + "...";
            warn((answer.Rejected > 0 ? "The collector turned some telemetry down: " : "The collector has a warning: ") + why);
        }

        public void Failed(int statusCode)
        {
            if (!warnedAbout.Add(statusCode)) return;

            switch (statusCode)
            {
                case RetryPolicy.NoResponse:
                    warn("The collector isn't answering. Spans are kept until there are too many, then the oldest go. Check the endpoint and that the collector is running.");
                    break;
                case ExportResult.NotSent:
                    warn("Telemetry couldn't be sent. If the endpoint starts with http://, check that Player Settings allows HTTP.");
                    break;
                case 401:
                case 403:
                    warn("The collector refused the telemetry (HTTP " + statusCode + "). Check the API key header in the settings.");
                    break;
                default:
                    warn("The collector wouldn't take the telemetry (HTTP " + statusCode + "), so some was dropped.");
                    break;
            }
        }
    }
}
