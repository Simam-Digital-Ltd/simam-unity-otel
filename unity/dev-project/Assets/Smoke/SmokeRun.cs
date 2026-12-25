using System;
using System.Collections;
using Simam.Otel;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.SceneManagement;

/// <summary>Sends one trace and one set of metrics from a real build. Logs the trace id.</summary>
public sealed class SmokeRun : MonoBehaviour
{
    private IEnumerator Start()
    {
        // Written beside the build by hand, so no key is ever inside it.
        Config config;
        using (var request = UnityWebRequest.Get(ConfigUrl))
        {
            yield return request.SendWebRequest();
            if (request.result != UnityWebRequest.Result.Success)
            {
                Debug.Log("SMOKE no smoke.json, so nothing was sent");
                yield break;
            }

            config = JsonUtility.FromJson<Config>(request.downloadHandler.text);
        }

        var settings = ScriptableObject.CreateInstance<SimamOtelSettings>();
        settings.Endpoint = config.endpoint;
        settings.ServiceName = "lantern-grove-web";
        settings.Encoding = config.json ? OtlpEncoding.Json : OtlpEncoding.Protobuf;
        settings.Compression = config.gzip ? OtlpCompression.Gzip : OtlpCompression.None;
        settings.SetHeader("x-otlp-api-key", config.key);
        SimamOtel.Start(settings);

        if (config.quit)
        {
            // Does the last batch get out? Nothing is flushed here: quitting has to do it.
            yield return new WaitForSecondsRealtime(1);
            var last = SimamOtel.StartSpan("last words");
            last.End();
            Debug.Log("SMOKE trace " + last.Context.TraceId);
            Application.Quit();
            yield break;
        }

        var root = SimamOtel.StartSpan("open level");
        yield return SimamOtel.LoadSceneAsync("Grove", LoadSceneMode.Additive, root);
        var attributes = new AttributeSet();
        attributes.Set("checkpoint", 1);
        SimamOtel.Marker("checkpoint.reached", attributes, root);

        using (var request = UnityWebRequest.Get(config.api + "/api/levels/lantern-path"))
        {
            yield return TracedWebRequest.Send(request, root, "/api/levels/{id}");
            Debug.Log("SMOKE api " + request.responseCode + " " + request.downloadHandler.text);
        }

        root.End();
        for (var i = 0; config.gzip && i < 50; i++) SimamOtel.StartSpan("filler").End(); // Enough to be worth zipping.
        SimamOtel.CountReconnect();
        SimamOtel.Flush();
        yield return new WaitForSecondsRealtime(2);
        Debug.Log("SMOKE trace " + root.Context.TraceId + " dropped " + SimamOtel.DroppedSpans);
    }

    // Beside index.html on the web, beside the .exe on Windows.
    private static string ConfigUrl => Application.platform == RuntimePlatform.WebGLPlayer
        ? new Uri(new Uri(Application.absoluteURL), "smoke.json").ToString()
        : new Uri(System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, "..", "smoke.json"))).AbsoluteUri;

    [Serializable]
    private sealed class Config
    {
        public string endpoint;
        public string key;
        public string api;
        public bool json;
        public bool gzip;
        public bool quit;
    }
}
