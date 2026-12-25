using System;
using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;
using UnityEngine.SceneManagement;
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;

namespace Simam.Otel
{
    /// <summary>
    /// The way in: start it once with your settings, then trace. Every call is safe when telemetry isn't running; you get
    /// a span that does nothing. Main thread only.
    /// </summary>
    public static class SimamOtel
    {
        private static readonly List<PendingScene> PendingScenes = new List<PendingScene>();

        private static SimamOtelRunner runner;
        private static MonotonicClock clock;
        private static SpanExporter exporter;
        private static MetricExporter metricExporter;
        private static UnityMetrics metrics;
        private static bool recordContentNames;

        public static bool IsRunning => Tracer != null;

        /// <summary>Spans lost because the queue was full or the collector wouldn't take them.</summary>
        public static long DroppedSpans => exporter?.DroppedCount ?? 0;

        internal static Tracer Tracer { get; private set; }

        internal static UnityMetrics Metrics => metrics;

        internal static bool RecordContentNames => recordContentNames;

        /// <summary>For tests: sees each span on its way to the exporter.</summary>
        internal static Action<SpanData> SpanEnded { get; set; }

        /// <summary>Starts sending telemetry. The settings are read once, here. Play mode or a player only.</summary>
        public static void Start(SimamOtelSettings settings)
        {
            if (settings == null) throw new ArgumentNullException(nameof(settings));
            if (!Application.isPlaying) throw new InvalidOperationException("Telemetry can only start in play mode or a player.");
            var tracesUrl = OtlpEndpoint.Traces(settings.Endpoint);
            Stop();

            var resource = OtelResource.Create(
                string.IsNullOrWhiteSpace(settings.ServiceName) ? Application.productName : settings.ServiceName,
                string.IsNullOrWhiteSpace(settings.ServiceVersion) ? Application.version : settings.ServiceVersion);
            resource.SetOperatingSystem(SystemInfo.operatingSystem);
            if (settings.RecordDeviceModel) AddDeviceModel(resource);

            var encoder = settings.Encoding == OtlpEncoding.Json ? (IOtlpEncoder)new OtlpJsonEncoder() : new OtlpProtobufEncoder();
            var time = new MonotonicClock(DateTimeOffset.UtcNow, Stopwatch.GetTimestamp, Stopwatch.Frequency);

            var retryPolicy = new RetryPolicy();
            var warnings = new ExportWarnings(message => Debug.LogWarning("[Simam.Otel] " + message));

            clock = time;
            exporter = new SpanExporter(encoder, resource, new UnityWebTransport(tracesUrl, settings.Headers), retryPolicy,
                () => time.UtcNow, warnings, settings.Compression);
            if (settings.SendMetrics)
            {
                var transport = new UnityWebTransport(OtlpEndpoint.Metrics(settings.Endpoint), settings.Headers);
                var spans = exporter;
                metrics = new UnityMetrics(time.NowUnixNano, () => spans.DroppedCount);
                metricExporter = new MetricExporter(encoder, resource, transport, retryPolicy, () => time.UtcNow, warnings,
                    metrics.All, metrics.TakeReadings, settings.Compression);
            }

            Tracer = new Tracer(() => time.NowUnixNano, settings.SamplingRatio, OnSpanEnded);
            recordContentNames = settings.RecordContentNames;

            SceneManager.sceneLoaded += OnSceneLoaded;
            runner = SimamOtelRunner.Create();
        }

        /// <summary>Sends what's left and stops. Happens by itself when the app quits.</summary>
        public static void Stop()
        {
            if (!IsRunning) return;

            Flush();
            SceneManager.sceneLoaded -= OnSceneLoaded;
            PendingScenes.Clear();
            Tracer = null;
            exporter = null;
            clock = null;
            metricExporter = null;
            metrics?.Dispose();
            metrics = null;
            if (runner != null) Object.Destroy(runner.gameObject);
            runner = null;
        }

        /// <summary>Sends everything now, without waiting for the collector to answer.</summary>
        public static void Flush()
        {
            exporter?.Flush();
            metricExporter?.Flush();
        }

        /// <summary>Call this when your game gets its connection to a server back.</summary>
        public static void CountReconnect() => metrics?.Reconnects.Add(1);

        /// <summary>Starts a span. Without a <paramref name="parent"/> it begins a new trace.</summary>
        public static Span StartSpan(string name, Span parent = null) =>
            Tracer?.StartSpan(name, SpanKind.Internal, ContextOf(parent)) ?? Span.None;

        /// <summary>
        /// Records that something happened: an event on <paramref name="span"/>, or a span of its own without one.
        /// The name and attributes are sent as they are, so keep personal details out of them.
        /// </summary>
        public static void Marker(string name, AttributeSet attributes = null, Span span = null)
        {
            if (span != null)
            {
                span.AddEvent(name, attributes);
                return;
            }

            using (var own = StartSpan(name))
            {
                if (attributes == null) return;
                foreach (var attribute in attributes) own.SetAttribute(attribute.Key, attribute.Value);
            }
        }

        /// <summary>Loads a scene inside a "scene load" span. Returns what <see cref="SceneManager"/> returns.</summary>
        public static AsyncOperation LoadSceneAsync(string sceneName, LoadSceneMode mode = LoadSceneMode.Single, Span parent = null)
        {
            var pending = StartSceneLoad(sceneName, -1, mode, parent);
            return FinishWith(pending, SceneManager.LoadSceneAsync(sceneName, mode));
        }

        /// <summary>Loads a scene inside a "scene load" span. Returns what <see cref="SceneManager"/> returns.</summary>
        public static AsyncOperation LoadSceneAsync(int buildIndex, LoadSceneMode mode = LoadSceneMode.Single, Span parent = null)
        {
            var pending = StartSceneLoad(null, buildIndex, mode, parent);
            return FinishWith(pending, SceneManager.LoadSceneAsync(buildIndex, mode));
        }

        internal static TraceParent ContextOf(Span span) => span?.Context ?? default;

        internal static void Tick(float frameSeconds)
        {
            metrics?.OnFrame(frameSeconds);
            exporter?.Tick();
            metricExporter?.Tick();
        }

        internal static void OnPaused(bool paused)
        {
            if (paused)
            {
                Flush();
                return;
            }

            clock?.CatchUp(DateTimeOffset.UtcNow);
            metrics?.SkipNextFrame();
        }

        // Statics survive entering play mode when domain reload is off.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            PendingScenes.Clear();
            Tracer = null;
            exporter = null;
            clock = null;
            metricExporter = null;
            metrics?.Dispose();
            metrics = null;
            runner = null;
            recordContentNames = false;
            SpanEnded = null;
        }

        private static void AddDeviceModel(OtelResource resource)
        {
            resource.Attributes.Set(AttributeNames.DeviceModel, SystemInfo.deviceModel);
#if SIMAM_OTEL_XR
            if (XrDisplay.TryGetRunning(out var display))
            {
                resource.Attributes.Set(AttributeNames.XrDisplay, display.subsystemDescriptor.id);
            }
#endif
        }

        private static void OnSpanEnded(SpanData span)
        {
            exporter?.Add(span);
            SpanEnded?.Invoke(span);
        }

        private static PendingScene StartSceneLoad(string name, int buildIndex, LoadSceneMode mode, Span parent)
        {
            var pending = new PendingScene(name, buildIndex, StartSpan("scene load", parent));
            pending.Span.SetAttribute(AttributeNames.SceneLoadMode, ModeName(mode));
            if (IsRunning) PendingScenes.Add(pending);
            return pending;
        }

        private static AsyncOperation FinishWith(PendingScene pending, AsyncOperation operation)
        {
            if (operation == null)
            {
                // Unity has already logged why.
                PendingScenes.Remove(pending);
                pending.Span.SetAttribute(AttributeNames.ErrorType, "scene_not_found");
                pending.Span.SetError();
                pending.Span.End();
                return null;
            }

            operation.completed += _ =>
            {
                PendingScenes.Remove(pending);
                pending.Span.End();
            };
            return operation;
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            var index = PendingScenes.FindIndex(p => p.Matches(scene));
            if (index >= 0)
            {
                Describe(PendingScenes[index].Span, scene);
                PendingScenes.RemoveAt(index);
                return;
            }

            // Loaded without our LoadSceneAsync, so when it began isn't known. Record the moment it finished.
            using (var span = StartSpan("scene loaded"))
            {
                span.SetAttribute(AttributeNames.SceneLoadMode, ModeName(mode));
                Describe(span, scene);
            }
        }

        private static void Describe(Span span, Scene scene)
        {
            span.SetAttribute(AttributeNames.SceneBuildIndex, scene.buildIndex);
            if (recordContentNames) span.SetAttribute(AttributeNames.SceneName, scene.name);
        }

        private static string ModeName(LoadSceneMode mode) => mode == LoadSceneMode.Additive ? "additive" : "single";

        private sealed class PendingScene
        {
            private readonly string nameOrPath;
            private readonly int buildIndex;

            public PendingScene(string nameOrPath, int buildIndex, Span span)
            {
                this.nameOrPath = nameOrPath;
                this.buildIndex = buildIndex;
                Span = span;
            }

            public Span Span { get; }

            public bool Matches(Scene scene) => nameOrPath == null
                ? scene.buildIndex == buildIndex
                : string.Equals(scene.name, nameOrPath, StringComparison.OrdinalIgnoreCase)
                    || scene.path.IndexOf(nameOrPath, StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }
}
