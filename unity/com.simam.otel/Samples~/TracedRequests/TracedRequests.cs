using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Networking;

namespace Simam.Otel.Samples
{
    /// <summary>
    /// Loads a level from the sample API, then reports its first checkpoint. Both calls and the API's own spans end up
    /// in one trace. Add it to any object in any scene and press Play.
    /// </summary>
    public sealed class TracedRequests : MonoBehaviour
    {
        [Tooltip("Assets > Create > Simam > OpenTelemetry Settings. The sample still runs without it, untraced.")]
        [SerializeField] private SimamOtelSettings settings;

        [SerializeField] private string apiUrl = "http://localhost:5720";

        [SerializeField] private string levelId = "lantern-path";

        private IEnumerator Start()
        {
            if (settings != null) SimamOtel.Start(settings);
            else Debug.LogWarning("Traced Requests has no settings, so nothing is traced.");

            // The parent of everything below. Ending it is what sends it.
            using (var openLevel = SimamOtel.StartSpan("open level"))
            {
                Level level;
                using (var request = UnityWebRequest.Get(apiUrl + "/api/levels/" + UnityWebRequest.EscapeURL(levelId)))
                {
                    // The template names the span, so every level's requests are grouped together.
                    yield return TracedWebRequest.Send(request, openLevel, "/api/levels/{id}");
                    if (Failed(request, openLevel)) yield break;
                    level = JsonUtility.FromJson<Level>(request.downloadHandler.text);
                }

                var checkpoint = level.checkpoints[0];
                SimamOtel.Marker("checkpoint.reached", span: openLevel);

                // A random id for this run. Don't use anything that identifies the player.
                var url = apiUrl + "/api/sessions/" + Guid.NewGuid() + "/checkpoints";
                var body = JsonUtility.ToJson(new CheckpointReached { levelId = level.id, checkpoint = checkpoint });
                using (var request = UnityWebRequest.Post(url, body, "application/json"))
                {
                    yield return TracedWebRequest.Send(request, openLevel, "/api/sessions/{id}/checkpoints");
                    if (Failed(request, openLevel)) yield break;
                }

                Debug.Log("Reached \"" + checkpoint + "\" in " + level.title + ". Trace " + openLevel.Context.TraceId);
            }
        }

        private static bool Failed(UnityWebRequest request, Span span)
        {
            if (request.result == UnityWebRequest.Result.Success) return false;
            span.SetError();
            Debug.LogError("The sample API didn't answer as expected: " + request.error);
            return true;
        }

        // Field names match the API's JSON.
        [Serializable]
        private sealed class Level
        {
            public string id;
            public string title;
            public string[] checkpoints;
        }

        [Serializable]
        private sealed class CheckpointReached
        {
            public string levelId;
            public string checkpoint;
        }
    }
}
