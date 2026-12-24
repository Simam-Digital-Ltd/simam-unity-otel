using UnityEngine;

namespace Simam.Otel
{
    /// <summary>Drives the exporter from Unity's player loop. Created by <see cref="SimamOtel.Start"/>.</summary>
    [AddComponentMenu("")]
    internal sealed class SimamOtelRunner : MonoBehaviour
    {
        internal static SimamOtelRunner Create()
        {
            var host = new GameObject("Simam OpenTelemetry") { hideFlags = HideFlags.HideInHierarchy };
            DontDestroyOnLoad(host);
            return host.AddComponent<SimamOtelRunner>();
        }

        private void Update() => SimamOtel.Tick(Time.unscaledDeltaTime);

        private void OnApplicationPause(bool paused) => SimamOtel.OnPaused(paused);

        private void OnApplicationQuit() => SimamOtel.Stop();
    }
}
