#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Simam.Otel;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>Only compiled when Addressables is in the project. It isn't by default: see the project's README.</summary>
public class AddressablesSpanTests : IPrebuildSetup
{
    private const string AssetPath = "Assets/lantern.txt";
    private const string Key = "secret-lantern";

    private readonly List<SpanData> ended = new List<SpanData>();
    private SimamOtelSettings settings;

    public void Setup()
    {
        File.WriteAllText(AssetPath, "glow");
        AssetDatabase.ImportAsset(AssetPath);
        var addressables = AddressableAssetSettingsDefaultObject.GetSettings(true);
        addressables.CreateOrMoveEntry(AssetDatabase.AssetPathToGUID(AssetPath), addressables.DefaultGroup).address = Key;
        AssetDatabase.SaveAssets();
    }

    [TearDown]
    public void TearDown()
    {
        SimamOtel.SpanEnded = null;
        SimamOtel.Stop();
        Object.Destroy(settings);
    }

    [UnityTest]
    public IEnumerator A_load_is_a_span_and_the_key_is_opt_in([Values(false, true)] bool recordContentNames)
    {
        Begin(recordContentNames);
        var handle = TracedAddressables.LoadAssetAsync<TextAsset>(Key);
        yield return handle;
        yield return null;

        Assert.That(handle.Result.text, Is.EqualTo("glow"));
        Assert.That(ended.Single().Name, Is.EqualTo("asset load"));
        Assert.That(ended.Single().Status, Is.EqualTo(SpanStatus.Unset));
        Assert.That(Value("simam.unity.asset.key"), Is.EqualTo(recordContentNames ? Key : null));
        handle.Release();
    }

    [UnityTest]
    public IEnumerator A_missing_asset_is_an_error()
    {
        Begin(false);
        LogAssert.ignoreFailingMessages = true;
        yield return TracedAddressables.LoadAssetAsync<TextAsset>("nowhere");
        yield return null;

        Assert.That(ended.Single().Status, Is.EqualTo(SpanStatus.Error));
        Assert.That(Value("error.type"), Is.EqualTo("asset_load_failed"));
    }

    private void Begin(bool recordContentNames)
    {
        ended.Clear();
        settings = ScriptableObject.CreateInstance<SimamOtelSettings>();
        settings.Endpoint = "http://localhost:9";
        settings.RecordContentNames = recordContentNames;
        SimamOtel.SpanEnded = ended.Add;
        SimamOtel.Start(settings);
    }

    private string Value(string key) =>
        ended.Single().Attributes.Where(a => a.Key == key).Select(a => a.Value.ToString()).FirstOrDefault();
}
#endif
