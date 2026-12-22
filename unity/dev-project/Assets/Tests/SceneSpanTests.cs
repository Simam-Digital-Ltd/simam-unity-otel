using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Simam.Otel;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

/// <summary>Scene loads need scenes in the build settings, so these tests live in the project and not the package.</summary>
public class SceneSpanTests
{
    private readonly List<SpanData> ended = new List<SpanData>();
    private SimamOtelSettings settings;

    [SetUp]
    public void SetUp()
    {
        ended.Clear();
        settings = ScriptableObject.CreateInstance<SimamOtelSettings>();
        settings.Endpoint = "http://localhost:9";
    }

    [UnityTearDown]
    public IEnumerator TearDown()
    {
        SimamOtel.SpanEnded = null;
        SimamOtel.Stop();
        Object.Destroy(settings);
        if (SceneManager.GetSceneByName("Grove").isLoaded) yield return SceneManager.UnloadSceneAsync("Grove");
    }

    [UnityTest]
    public IEnumerator A_scene_load_is_one_span_without_the_scene_name()
    {
        Begin();
        yield return SimamOtel.LoadSceneAsync("Grove", LoadSceneMode.Additive);
        yield return null;

        var span = ended.Single();
        Assert.That(span.Name, Is.EqualTo("scene load"));
        Assert.That(span.EndUnixNano, Is.GreaterThan(span.StartUnixNano));
        Assert.That(Value(span, "simam.unity.scene.build_index"), Is.EqualTo("1"));
        Assert.That(Value(span, "simam.unity.scene.load_mode"), Is.EqualTo("additive"));
        Assert.That(Value(span, "simam.unity.scene.name"), Is.Null);
    }

    [UnityTest]
    public IEnumerator The_scene_name_is_sent_when_opted_in()
    {
        settings.RecordContentNames = true;
        Begin();
        yield return SimamOtel.LoadSceneAsync(1, LoadSceneMode.Additive);
        yield return null;

        Assert.That(Value(ended.Single(), "simam.unity.scene.name"), Is.EqualTo("Grove"));
    }

    [UnityTest]
    public IEnumerator A_scene_loaded_directly_is_still_recorded()
    {
        Begin();
        yield return SceneManager.LoadSceneAsync("Grove", LoadSceneMode.Additive);
        yield return null;

        Assert.That(ended.Single().Name, Is.EqualTo("scene loaded"));
    }

    [Test]
    public void A_missing_scene_is_an_error()
    {
        Begin();
        LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("couldn't be loaded"));
        Assert.That(SimamOtel.LoadSceneAsync("Nowhere", LoadSceneMode.Additive), Is.Null);

        Assert.That(ended.Single().Status, Is.EqualTo(SpanStatus.Error));
    }

    private void Begin()
    {
        SimamOtel.SpanEnded = ended.Add;
        SimamOtel.Start(settings);
    }

    private static string Value(SpanData span, string key) =>
        span.Attributes.Where(a => a.Key == key).Select(a => a.Value.ToString()).FirstOrDefault();
}
