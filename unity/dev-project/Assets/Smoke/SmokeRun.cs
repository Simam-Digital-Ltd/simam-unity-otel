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
        using (var request = UnityWebRequest.Get(new Uri(new Uri(Application.absoluteURL), "smoke.json").ToString()))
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
        settings.SetHeader("x-otlp-api-key", config.key);
        SimamOtel.Start(settings);

        var root = SimamOtel.StartSpan("open level");
        yield return SimamOtel.LoadSceneAsync("Grove", LoadSceneMode.Additive, root);
        var attributes = new AttributeSet();
        attributes.Set("checkpoint", 1);
        SimamOtel.Marker("checkpoint.reached", attributes, root);

        using (var request = UnityWebRequest.Get(config.api + "/api/ping"))
        {
            yield return TracedWebRequest.Send(request, root, "/api/ping");
            Debug.Log("SMOKE api " + request.responseCode + " " + request.downloadHandler.text);
        }

        root.End();
        SimamOtel.CountReconnect();
        SimamOtel.Flush();
        yield return new WaitForSecondsRealtime(2);
        Debug.Log("SMOKE trace " + root.Context.TraceId + " dropped " + SimamOtel.DroppedSpans);
    }

    [Serializable]
    private sealed class Config
    {
        public string endpoint;
        public string key;
        public string api;
        public bool json;
    }
}
