using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Simam.Otel.Tests
{
    public class SimamOtelTests
    {
        private TestServer server;
        private SimamOtelSettings settings;

        [SetUp]
        public void SetUp()
        {
            server = new TestServer();
            settings = ScriptableObject.CreateInstance<SimamOtelSettings>();
            settings.Endpoint = server.Url;
            settings.Encoding = OtlpEncoding.Json;
            settings.ServiceName = "lantern-grove";
        }

        [TearDown]
        public void TearDown()
        {
            SimamOtel.Stop();
            Object.Destroy(settings);
            server.Dispose();
        }

        [Test]
        public void Does_nothing_until_started()
        {
            Assert.That(SimamOtel.IsRunning, Is.False);
            Assert.That(SimamOtel.StartSpan("x"), Is.SameAs(Span.None));
            SimamOtel.Marker("x");
            SimamOtel.Flush();
        }

        [Test]
        public void Refuses_a_bad_endpoint()
        {
            settings.Endpoint = "localhost";
            Assert.Throws<ArgumentException>(() => SimamOtel.Start(settings));
            Assert.That(SimamOtel.IsRunning, Is.False);
        }

        [UnityTest]
        public IEnumerator Sends_spans_with_the_configured_header()
        {
            settings.SetHeader("x-otlp-api-key", "test-only");
            SimamOtel.Start(settings);
            SimamOtel.StartSpan("open lantern").End();
            SimamOtel.Flush();
            yield return Until(() => server.Exports.Count > 0);

            var export = server.Exports.Single();
            Assert.That(export.ContentType, Does.StartWith("application/json"));
            Assert.That(export.ApiKey, Is.EqualTo("test-only"));
            Assert.That(export.Body, Does.Contain("open lantern").And.Contain("lantern-grove"));
        }

        [UnityTest]
        public IEnumerator Sends_protobuf_by_default()
        {
            settings.Encoding = ScriptableObject.CreateInstance<SimamOtelSettings>().Encoding;
            SimamOtel.Start(settings);
            SimamOtel.StartSpan("open lantern").End();
            SimamOtel.Flush();
            yield return Until(() => server.Exports.Count > 0);

            Assert.That(server.Exports.Single().ContentType, Is.EqualTo("application/x-protobuf"));
        }

        [UnityTest]
        public IEnumerator Exports_by_itself_from_the_player_loop()
        {
            SimamOtel.Start(settings);
            SimamOtel.StartSpan("open lantern").End();
            yield return Until(() => server.Exports.Count > 0);
        }

        [UnityTest]
        public IEnumerator A_web_request_carries_its_own_spans_traceparent()
        {
            SimamOtel.Start(settings);
            var parent = SimamOtel.StartSpan("open level");
            using (var request = UnityWebRequest.Get(server.Url + "/levels/7?player=ada"))
            {
                yield return TracedWebRequest.Send(request, parent, "/levels/{id}");
                Assert.That(request.responseCode, Is.EqualTo(200));
            }

            Assert.That(TraceParent.TryParse(server.Calls.Single().TraceParent, out var sent), Is.True);
            Assert.That(sent.TraceId, Is.EqualTo(parent.Context.TraceId));
            Assert.That(sent.SpanId, Is.Not.EqualTo(parent.Context.SpanId));

            SimamOtel.Flush();
            yield return Until(() => server.Exports.Count > 0);
            var body = server.Exports.Single().Body;
            Assert.That(body, Does.Contain("http.response.status_code").And.Contain("\"200\""));
            Assert.That(body, Does.Contain("GET /levels/{id}").And.Contain(sent.SpanId.ToString()));
            Assert.That(body, Does.Contain(server.Url + "/levels/7\"").And.Not.Contain("ada"));
        }

        [UnityTest]
        public IEnumerator A_request_can_be_awaited_and_disposed_straight_after()
        {
            SimamOtel.Start(settings);
            var call = AwaitThenDispose(server.Url + "/levels/7");
            yield return Until(() => call.IsCompleted);
            Assert.That(call.Result, Is.EqualTo(200));

            SimamOtel.Flush();
            yield return Until(() => server.Exports.Count > 0);
            Assert.That(Body, Does.Contain("http.response.status_code").And.Contain("\"200\""));
        }

        private static async System.Threading.Tasks.Task<long> AwaitThenDispose(string url)
        {
            using (var request = UnityWebRequest.Get(url))
            {
                await TracedWebRequest.Send(request);
                return request.responseCode;
            }
        }

        [UnityTest]
        public IEnumerator Requests_nobody_holds_on_to_survive_garbage_collection()
        {
            // Fire and forget: the game awaits the call and the exporter sends the batch, but neither is referenced.
            SimamOtel.Start(settings);
            for (var i = 0; i < 20; i++)
            {
                var call = AwaitThenDispose(server.Url + "/slow");
                Collect();
                yield return null;
                Collect();
                yield return Until(() => call.IsCompleted);
                Assert.That(call.Result, Is.EqualTo(200));
            }

            for (var i = 1; i <= 20; i++)
            {
                SimamOtel.StartSpan("x").End();
                SimamOtel.Flush();
                Collect();
                yield return null;
                Collect();
                var expected = i;
                yield return Until(() => server.Exports.Count >= expected);
            }
        }

        private static void Collect()
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }

        [UnityTest]
        public IEnumerator A_404_is_an_error()
        {
            yield return SendAndExport("/missing", _ => { });
            Assert.That(Body, Does.Contain("error.type").And.Contain("\"404\""));
        }

        [UnityTest]
        public IEnumerator A_cancelled_request_is_not_an_error()
        {
            yield return SendAndExport("/never", request => request.Abort());
            Assert.That(Body, Does.Contain("\"GET\"").And.Not.Contain("error.type"));
        }

        [UnityTest]
        public IEnumerator A_timeout_is_named()
        {
            yield return SendAndExport("/never", _ => { }, 1);
            Assert.That(Body, Does.Contain("error.type").And.Contain("\"timeout\""));
        }

        [UnityTest]
        public IEnumerator A_request_disposed_early_still_ends_its_span_quietly()
        {
            SimamOtel.Start(settings);
            var request = UnityWebRequest.Get(server.Url + "/never");
            TracedWebRequest.Send(request);
            yield return null;
            request.Dispose();
            yield return new WaitForSecondsRealtime(0.5f);
            SimamOtel.Flush();
            yield return Until(() => server.Exports.Count > 0);
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator A_request_works_when_telemetry_is_off()
        {
            using (var request = UnityWebRequest.Get(server.Url + "/levels/7"))
            {
                yield return TracedWebRequest.Send(request);
                Assert.That(request.responseCode, Is.EqualTo(200));
            }

            Assert.That(server.Calls.Single().TraceParent, Is.Null);
        }

        [UnityTest]
        public IEnumerator Markers_become_events_or_spans()
        {
            SimamOtel.Start(settings);
            var attributes = new AttributeSet();
            attributes.Set("checkpoint", 2);
            using (var span = SimamOtel.StartSpan("walk"))
            {
                SimamOtel.Marker("checkpoint.reached", attributes, span);
            }

            SimamOtel.Marker("lantern.lit", attributes);
            SimamOtel.Flush();
            yield return Until(() => server.Exports.Count > 0);
            Assert.That(Body, Does.Contain("\"events\"").And.Contain("checkpoint.reached").And.Contain("lantern.lit"));
        }

        [UnityTest]
        public IEnumerator Stopping_sends_what_is_left()
        {
            SimamOtel.Start(settings);
            SimamOtel.StartSpan("last one").End();
            SimamOtel.Stop();
            yield return Until(() => server.Exports.Count > 0);
            Assert.That(Body, Does.Contain("last one"));
        }

        [UnityTest]
        public IEnumerator Never_sends_device_or_user_identifiers()
        {
            SimamOtel.Start(settings);
            SimamOtel.StartSpan("x").End();
            SimamOtel.Flush();
            yield return Until(() => server.Exports.Count > 0);

            yield return Until(() => server.Metrics.Count > 0);

            var everything = Body + MetricsBody;
            Assert.That(everything, Does.Not.Contain(SystemInfo.deviceUniqueIdentifier));
            Assert.That(everything, Does.Not.Contain(SystemInfo.deviceName));
            Assert.That(everything, Does.Not.Contain(SystemInfo.deviceModel));
            Assert.That(everything, Does.Not.Contain("device."));
            Assert.That(everything, Does.Contain("os.type"));
        }

        [UnityTest]
        public IEnumerator The_device_model_is_sent_when_opted_in()
        {
            settings.RecordDeviceModel = true;
            SimamOtel.Start(settings);
            SimamOtel.StartSpan("x").End();
            SimamOtel.Flush();
            yield return Until(() => server.Exports.Count > 0);

            Assert.That(Body, Does.Contain("device.model.identifier").And.Not.Contain(SystemInfo.deviceUniqueIdentifier));
        }

        [UnityTest]
        public IEnumerator Sends_frame_memory_and_reconnect_metrics()
        {
            settings.SetHeader("x-otlp-api-key", "test-only");
            SimamOtel.Start(settings);
            for (var i = 0; i < 5; i++) yield return null;
            SimamOtel.CountReconnect();
            SimamOtel.CountReconnect();
            SimamOtel.Flush();
            yield return Until(() => server.Metrics.Count > 0);

            Assert.That(server.Metrics.Single().ApiKey, Is.EqualTo("test-only"));
            Assert.That(MetricsBody, Does.Contain("simam.unity.frame.duration"));
            Assert.That(MetricsBody, Does.Contain("simam.unity.memory.used"));
            Assert.That(MetricsBody, Does.Contain("simam.unity.memory.reserved"));
            Assert.That(MetricsBody, Does.Contain("simam.unity.memory.managed.used"));
            Assert.That(MetricsBody, Does.Match("connection\\.reconnects.*\"asInt\":\"2\""));
        }

        [UnityTest]
        public IEnumerator Nothing_is_compressed_by_default()
        {
            SimamOtel.Start(settings);
            for (var i = 0; i < 50; i++) SimamOtel.StartSpan("open lantern").End();
            SimamOtel.Flush();
            yield return Until(() => server.Exports.Count > 0);
            Assert.That(server.Exports.Single().Zipped, Is.False);
        }

        [UnityTest]
        public IEnumerator Gzip_arrives_readable()
        {
            settings.Compression = OtlpCompression.Gzip;
            SimamOtel.Start(settings);
            for (var i = 0; i < 50; i++) SimamOtel.StartSpan("open lantern").End();
            SimamOtel.Flush();
            yield return Until(() => server.Exports.Count > 0);

            Assert.That(server.Exports.Single().Zipped, Is.True);
            Assert.That(Body, Does.Contain("open lantern").And.EndWith("}"));
        }

        [UnityTest]
        public IEnumerator Spans_the_collector_turned_down_are_counted_and_reported()
        {
            server.TraceAnswer = "{\"partialSuccess\":{\"rejectedSpans\":\"2\",\"errorMessage\":\"too old\"}}";
            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("too old"));
            SimamOtel.Start(settings);
            for (var i = 0; i < 3; i++) SimamOtel.StartSpan("x").End();
            SimamOtel.Flush();
            yield return Until(() => SimamOtel.DroppedSpans > 0);
            Assert.That(SimamOtel.DroppedSpans, Is.EqualTo(2));

            SimamOtel.Flush();
            yield return Until(() => MetricsBody.Contains("simam.unity.span.dropped"));
        }

        [UnityTest]
        public IEnumerator Metrics_go_out_by_themselves()
        {
            SimamOtel.Start(settings);
            yield return Until(() => server.Metrics.Count > 0);
        }

        [UnityTest]
        public IEnumerator Metrics_can_be_turned_off()
        {
            settings.SendMetrics = false;
            SimamOtel.Start(settings);
            yield return null;
            SimamOtel.CountReconnect();
            SimamOtel.StartSpan("x").End();
            SimamOtel.Flush();
            yield return Until(() => server.Exports.Count > 0);
            yield return new WaitForSecondsRealtime(0.5f);

            Assert.That(server.Metrics, Is.Empty);
        }

        [Test]
        public void The_time_spent_paused_is_not_a_frame()
        {
            SimamOtel.Start(settings);
            SimamOtel.Tick(4); // Began before telemetry did.
            SimamOtel.Tick(0.01f);
            SimamOtel.OnPaused(true);
            SimamOtel.OnPaused(false);
            SimamOtel.Tick(600);
            SimamOtel.Tick(0.01f);

            Assert.That(SimamOtel.Metrics.FrameDuration.Count, Is.EqualTo(2));
            Assert.That(SimamOtel.Metrics.FrameDuration.Max, Is.LessThan(1));
        }

        private string MetricsBody => string.Concat(server.Metrics.Select(e => e.Body));

        private string Body => string.Concat(server.Exports.Select(e => e.Body));

        private IEnumerator SendAndExport(string path, Action<UnityWebRequest> afterSending, int timeout = 0)
        {
            SimamOtel.Start(settings);
            using (var request = UnityWebRequest.Get(server.Url + path))
            {
                request.timeout = timeout;
                var operation = TracedWebRequest.Send(request);
                yield return null;
                afterSending(request);
                yield return operation;
            }

            SimamOtel.Flush();
            yield return Until(() => server.Exports.Count > 0);
        }

        private static IEnumerator Until(Func<bool> condition, float seconds = 20)
        {
            var end = Time.realtimeSinceStartup + seconds;
            while (!condition())
            {
                if (Time.realtimeSinceStartup > end) Assert.Fail("Nothing arrived in " + seconds + " seconds.");
                yield return null;
            }
        }
    }
}
