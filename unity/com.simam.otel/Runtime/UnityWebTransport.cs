using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;

namespace Simam.Otel
{
    /// <summary>Posts batches with UnityWebRequest, which works on every platform including the web.</summary>
    internal sealed class UnityWebTransport : IExportTransport
    {
        private const int TimeoutSeconds = 10;

        // An OTLP answer is tiny. Don't read through anything else a wrong address might send back.
        private const int LargestAnswer = 64 * 1024;

        private readonly string url;
        private readonly List<SimamOtelSettings.Header> headers;

        public UnityWebTransport(string url, IEnumerable<SimamOtelSettings.Header> headers)
        {
            this.url = url;
            this.headers = new List<SimamOtelSettings.Header>(headers);
        }

        public void Send(ExportPayload payload, Action<ExportResult> done)
        {
            var request = new UnityWebRequest(url, UnityWebRequest.kHttpVerbPOST, new DownloadHandlerBuffer(),
                new UploadHandlerRaw(payload.Body) { contentType = payload.ContentType })
            {
                timeout = TimeoutSeconds,
                redirectLimit = 0, // The headers hold the collector's key; don't carry it to another address.
            };

            UnityWebRequestAsyncOperation operation;
            try
            {
                if (payload.ContentEncoding != null) request.SetRequestHeader("Content-Encoding", payload.ContentEncoding);
                foreach (var header in headers) request.SetRequestHeader(header.Name, header.Value);
                operation = request.SendWebRequest();
            }
            catch (InvalidOperationException exception)
            {
                // For example, http:// addresses are blocked in Player Settings.
                request.Dispose();
                Debug.LogException(exception);
                done(new ExportResult(ExportResult.NotSent, null));
                return;
            }

            operation.completed += _ =>
            {
                var answered = request.result != UnityWebRequest.Result.ConnectionError;
                var result = new ExportResult(answered ? (int)request.responseCode : RetryPolicy.NoResponse,
                    answered ? request.GetResponseHeader("Retry-After") : null,
                    answered && request.downloadedBytes <= LargestAnswer ? request.downloadHandler.data : null);
                request.Dispose();
                done(result);
            };
        }
    }
}
