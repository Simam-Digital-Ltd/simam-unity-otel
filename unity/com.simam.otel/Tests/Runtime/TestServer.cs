using System;
using System.Collections.Concurrent;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Threading;

namespace Simam.Otel.Tests
{
    /// <summary>A small HTTP server that stands in for both the collector and the game's API.</summary>
    internal sealed class TestServer : IDisposable
    {
        private readonly HttpListener listener = new HttpListener();

        public TestServer()
        {
            var probe = new TcpListener(IPAddress.Loopback, 0);
            probe.Start();
            Url = "http://localhost:" + ((IPEndPoint)probe.LocalEndpoint).Port;
            probe.Stop();
            listener.Prefixes.Add(Url + "/");
            listener.Start();
            new Thread(Run) { IsBackground = true }.Start();
        }

        public string Url { get; }

        /// <summary>Every export received.</summary>
        public ConcurrentQueue<Received> Exports { get; } = new ConcurrentQueue<Received>();

        /// <summary>Every metrics export received.</summary>
        public ConcurrentQueue<Received> Metrics { get; } = new ConcurrentQueue<Received>();

        /// <summary>Every other request received.</summary>
        public ConcurrentQueue<Received> Calls { get; } = new ConcurrentQueue<Received>();

        public void Dispose() => listener.Close();

        private void Run()
        {
            while (true)
            {
                HttpListenerContext context;
                try
                {
                    context = listener.GetContext();
                }
                catch (Exception)
                {
                    return; // Closed.
                }

                var path = context.Request.Url.AbsolutePath;
                if (path == "/never") continue;

                using (var reader = new StreamReader(context.Request.InputStream))
                {
                    var received = new Received(path, reader.ReadToEnd(), context.Request.ContentType,
                        context.Request.Headers["traceparent"], context.Request.Headers["x-otlp-api-key"]);
                    (path == "/v1/traces" ? Exports : path == "/v1/metrics" ? Metrics : Calls).Enqueue(received);
                }

                if (path == "/slow") Thread.Sleep(50);
                context.Response.StatusCode = path == "/missing" ? 404 : 200;
                context.Response.Close();
            }
        }
    }

    internal sealed class Received
    {
        public Received(string path, string body, string contentType, string traceParent, string apiKey)
        {
            Path = path;
            Body = body;
            ContentType = contentType;
            TraceParent = traceParent;
            ApiKey = apiKey;
        }

        public string Path { get; }

        public string Body { get; }

        public string ContentType { get; }

        public string TraceParent { get; }

        public string ApiKey { get; }
    }
}
