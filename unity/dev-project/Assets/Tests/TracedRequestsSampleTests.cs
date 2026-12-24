using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Text;
using System.Threading;
using NUnit.Framework;
using Simam.Otel;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

/// <summary>
/// Runs the package's sample against a stand-in for the API. The sample isn't part of this project until
/// <c>DevProject.ImportSample</c> has copied it in, so it is found by name.
/// </summary>
public class TracedRequestsSampleTests
{
    private const string LevelJson = "{\"id\":\"lantern-path\",\"title\":\"The Lantern Path\",\"checkpoints\":[\"gate\",\"bridge\"]}";

    private readonly List<SpanData> ended = new List<SpanData>();
    private readonly List<string> calls = new List<string>();
    private HttpListener api;
    private string apiUrl;
    private SimamOtelSettings settings;
    private GameObject host;

    [SetUp]
    public void SetUp()
    {
        ended.Clear();
        calls.Clear();
        settings = ScriptableObject.CreateInstance<SimamOtelSettings>();
        settings.Endpoint = "http://localhost:9";
        SimamOtel.SpanEnded = ended.Add;
        StartApi();
    }

    [TearDown]
    public void TearDown()
    {
        SimamOtel.SpanEnded = null;
        SimamOtel.Stop();
        Object.Destroy(host);
        Object.Destroy(settings);
        api.Close();
    }

    [UnityTest]
    public IEnumerator Both_calls_belong_to_one_trace()
    {
        RunSample("lantern-path");
        yield return UntilTheRootEnds();

        var root = ended.Single(s => s.Name == "open level");
        var requests = ended.Where(s => s.Kind == SpanKind.Client).ToList();
        Assert.That(requests.Select(s => s.Name),
            Is.EqualTo(new[] { "GET /api/levels/{id}", "POST /api/sessions/{id}/checkpoints" }));
        Assert.That(requests.Select(s => s.ParentSpanId), Is.All.EqualTo(root.SpanId));
        Assert.That(root.Status, Is.Not.EqualTo(SpanStatus.Error));

        lock (calls)
        {
            Assert.That(calls[0], Is.EqualTo(Header(requests[0]) + " "));
            Assert.That(calls[1], Is.EqualTo(Header(requests[1]) + " {\"levelId\":\"lantern-path\",\"checkpoint\":\"gate\"}"));
        }
    }

    [UnityTest]
    public IEnumerator A_refused_call_marks_the_trace_as_failed()
    {
        LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("didn't answer as expected"));
        RunSample("nowhere");
        yield return UntilTheRootEnds();

        Assert.That(ended.Single(s => s.Name == "open level").Status, Is.EqualTo(SpanStatus.Error));
    }

    private static string Header(SpanData span) => new TraceParent(span.TraceId, span.SpanId, true).ToString();

    private IEnumerator UntilTheRootEnds()
    {
        var giveUp = Time.realtimeSinceStartup + 20;
        while (ended.All(s => s.Name != "open level") && Time.realtimeSinceStartup < giveUp) yield return null;
    }

    private void RunSample(string levelId)
    {
        var type = Type.GetType("Simam.Otel.Samples.TracedRequests, Assembly-CSharp");
        Assert.That(type, Is.Not.Null, "Import the sample first: -executeMethod DevProject.ImportSample");

        // Inactive, so Start waits until the fields are set.
        host = new GameObject("Sample");
        host.SetActive(false);
        var sample = host.AddComponent(type);
        Set(sample, "settings", settings);
        Set(sample, "apiUrl", apiUrl);
        Set(sample, "levelId", levelId);
        host.SetActive(true);
    }

    private static void Set(Component sample, string field, object value) =>
        sample.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(sample, value);

    private void StartApi()
    {
        var probe = new TcpListener(IPAddress.Loopback, 0);
        probe.Start();
        apiUrl = "http://localhost:" + ((IPEndPoint)probe.LocalEndpoint).Port;
        probe.Stop();
        api = new HttpListener();
        api.Prefixes.Add(apiUrl + "/");
        api.Start();
        new Thread(Answer) { IsBackground = true }.Start();
    }

    private void Answer()
    {
        while (true)
        {
            HttpListenerContext context;
            try
            {
                context = api.GetContext();
            }
            catch (Exception)
            {
                return; // Closed.
            }

            string body;
            using (var reader = new System.IO.StreamReader(context.Request.InputStream)) body = reader.ReadToEnd();
            lock (calls) calls.Add(context.Request.Headers["traceparent"] + " " + body);

            var path = context.Request.Url.AbsolutePath;
            context.Response.StatusCode = path.EndsWith("/nowhere") ? 404 : 200;
            var answer = Encoding.UTF8.GetBytes(path == "/api/levels/lantern-path" ? LevelJson : "{}");
            context.Response.OutputStream.Write(answer, 0, answer.Length);
            context.Response.Close();
        }
    }
}
