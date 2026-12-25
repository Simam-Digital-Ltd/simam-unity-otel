using System;
using System.Collections.Generic;
using UnityEngine;

namespace Simam.Otel
{
    public enum OtlpEncoding
    {
        Protobuf = 0,

        /// <summary>Larger, but readable in a proxy when you're debugging.</summary>
        Json = 1,
    }

    /// <summary>Where telemetry goes and what it contains. Pass it to <see cref="SimamOtel.Start"/>.</summary>
    [CreateAssetMenu(fileName = "SimamOtelSettings", menuName = "Simam/OpenTelemetry Settings")]
    public sealed class SimamOtelSettings : ScriptableObject
    {
        [Tooltip("The collector's OTLP/HTTP address. /v1/traces and /v1/metrics are added for you.")]
        [SerializeField] private string endpoint = "http://localhost:18720";

        [Tooltip("Sent with every export. Anything saved here can be read by anyone who has the build.")]
        [SerializeField] private List<Header> headers = new List<Header>();

        [Tooltip("Leave empty to use the product name.")]
        [SerializeField] private string serviceName = "";

        [Tooltip("Leave empty to use the application version.")]
        [SerializeField] private string serviceVersion = "";

        [Tooltip("The share of traces to record.")]
        [Range(0, 1)]
        [SerializeField] private float samplingRatio = 1;

        [SerializeField] private OtlpEncoding encoding = OtlpEncoding.Protobuf;

        [Tooltip("Gzip makes requests smaller. Collectors accept it, but the Aspire 17 dashboard refuses it.")]
        [SerializeField] private OtlpCompression compression = OtlpCompression.None;

        [Tooltip("Frame times, dropped frames, memory and reconnects, every 10 seconds.")]
        [SerializeField] private bool sendMetrics = true;

        [Tooltip("Off by default. Adds scene names and Addressables keys, which can reveal what the player is doing.")]
        [SerializeField] private bool recordContentNames;

        [Tooltip("Off by default. Adds the device model, and which XR display is running. Never a device id.")]
        [SerializeField] private bool recordDeviceModel;

        public string Endpoint { get => endpoint; set => endpoint = value; }

        public string ServiceName { get => serviceName; set => serviceName = value; }

        public string ServiceVersion { get => serviceVersion; set => serviceVersion = value; }

        public float SamplingRatio { get => samplingRatio; set => samplingRatio = Mathf.Clamp01(value); }

        public OtlpEncoding Encoding { get => encoding; set => encoding = value; }

        /// <summary>Off by default, because the Aspire 17 dashboard refuses compressed requests.</summary>
        public OtlpCompression Compression { get => compression; set => compression = value; }

        /// <summary>Frame times, dropped frames, memory and reconnects.</summary>
        public bool SendMetrics { get => sendMetrics; set => sendMetrics = value; }

        /// <summary>Opt-in: adds scene names and Addressables keys to spans.</summary>
        public bool RecordContentNames { get => recordContentNames; set => recordContentNames = value; }

        /// <summary>
        /// Opt-in: adds the device model and the XR display in use. Read when telemetry starts, so start the headset first.
        /// </summary>
        public bool RecordDeviceModel { get => recordDeviceModel; set => recordDeviceModel = value; }

        public IReadOnlyList<Header> Headers => headers;

        /// <summary>
        /// Adds or replaces an export header. Use this to supply a key while the app runs instead of saving it in the
        /// asset, where it would ship in the build.
        /// </summary>
        public void SetHeader(string name, string value)
        {
            if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("A header needs a name.", nameof(name));
            headers.RemoveAll(h => string.Equals(h.Name, name, StringComparison.OrdinalIgnoreCase));
            headers.Add(new Header(name, value));
        }

        [Serializable]
        public struct Header
        {
            [SerializeField] private string name;
            [SerializeField] private string value;

            public Header(string name, string value)
            {
                this.name = name;
                this.value = value;
            }

            public string Name => name;

            public string Value => value;
        }
    }
}
