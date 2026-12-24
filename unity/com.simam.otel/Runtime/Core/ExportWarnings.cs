using System;
using System.Collections.Generic;

namespace Simam.Otel
{
    /// <summary>Explains why the collector isn't taking telemetry. Says each thing once, so it can't flood the log.</summary>
    public sealed class ExportWarnings
    {
        private readonly HashSet<int> warnedAbout = new HashSet<int>();
        private readonly Action<string> warn;

        public ExportWarnings(Action<string> warn) => this.warn = warn ?? throw new ArgumentNullException(nameof(warn));

        public void Failed(int statusCode)
        {
            if (!warnedAbout.Add(statusCode)) return;

            switch (statusCode)
            {
                case RetryPolicy.NoResponse:
                    warn("The collector didn't answer, so some telemetry was dropped. Check the endpoint and that the collector is running.");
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
