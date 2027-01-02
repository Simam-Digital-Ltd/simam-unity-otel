# Simam OpenTelemetry Bridge (`com.simam.otel`)

Sends OpenTelemetry traces and metrics from a Unity client to an OTLP/HTTP collector, such as the .NET Aspire
dashboard. Web requests carry a W3C `traceparent` header, so a tap in a headset and the API call behind it show up as
one trace.

**Status: 0.1.1, early.** Spans and metrics work. It hasn't run on a headset yet. See `NEXT.md` at the repository root for the plan, and
`docs/adr/0001-exporter.md` for why this package doesn't use the OpenTelemetry .NET SDK.

## Install

In Package Manager, choose **Install package from git URL** and enter
`https://github.com/Simam-Digital-Ltd/simam-unity-otel.git?path=unity/com.simam.otel#v0.1.1`. Or choose **Install package
from disk** and pick this folder's `package.json`.

The [documentation](Documentation~/index.md) covers collectors, web builds, privacy and troubleshooting.

## Try it

In Package Manager, select this package, open **Samples** and import **Traced requests**. Its README has the steps for
seeing Unity and an API in one trace in the Aspire dashboard.

## Use

Create settings with **Assets > Create > Simam > OpenTelemetry Settings**, then:

```csharp
SimamOtel.Start(settings);

var level = SimamOtel.StartSpan("open level");
yield return SimamOtel.LoadSceneAsync("Grove", LoadSceneMode.Additive, level);

using (var request = UnityWebRequest.Get("http://localhost:5720/api/ping"))
{
    yield return TracedWebRequest.Send(request, level, "/api/ping"); // or await it
}

SimamOtel.Marker("checkpoint.reached", span: level);
level.End();
```

- Spans are sent every 5 seconds, and when the app pauses or quits. Quitting doesn't wait, so the last ones can be lost:
  call `SimamOtel.Flush()` a moment before.
- While the collector can't be reached, up to 2,048 spans wait in memory. `SimamOtel.DroppedSpans` counts any that are lost.
- Gzip is off by default, because the Aspire 17 dashboard refuses it.
- `TracedAddressables.LoadAssetAsync` is there when the project has Addressables.
- Scenes loaded without `SimamOtel.LoadSceneAsync` show up as a "scene loaded" moment with no duration.
- Call `SimamOtel.CountReconnect()` when your game gets its connection to a server back.
- **API keys:** anything saved in the settings asset ships in the build. Supply a real key while the app runs, with
  `settings.SetHeader("x-otlp-api-key", key)` before `Start`.
- **http:// endpoints** in a player may need **Player Settings > Allow downloads over HTTP**.

## Metrics

Sent every 10 seconds unless you turn off **Send Metrics**. They are running totals since telemetry started.

| Metric | Type | Notes |
|---|---|---|
| `simam.unity.frame.duration` | histogram, seconds | Buckets separate on-time from late frames at 30 to 120 Hz |
| `simam.unity.frame.dropped` | counter | The headset's own count if it has one; otherwise refreshes missed, worked out from the refresh rate or `targetFrameRate`. Not sent when neither is known. Stalls over half a second only show in the histogram |
| `simam.unity.memory.used`, `.reserved` | gauge, bytes | Unity's own totals |
| `simam.unity.memory.managed.used` | gauge, bytes | C# objects |
| `simam.unity.connection.reconnects` | counter | From `CountReconnect`; not sent until the first one |
| `simam.unity.span.dropped` | counter | Spans that never reached the collector; not sent until the first one |

Everything also carries the operating system's type, name and version, without the build number.

## Privacy

Nothing that identifies the person playing is sent by default: no device id, no scene names or asset keys, and URLs are
cut to scheme, host, port and path. Only http(s) URLs are recorded, because a file path can hold a user name. Turn on
**Record Content Names** to send scene names and asset keys, and **Record Device Model** to send the device model and
the XR display in use (start the headset before telemetry). A device id is never sent. The names and attributes you pass in are sent as they are.

## Layout

| Folder | Assembly | Notes |
|---|---|---|
| `Runtime/Core` | `Simam.Otel` | Plain C# 9, no `UnityEngine`. Also compiled by the .NET test project. |
| `Runtime` | `Simam.Otel` | Unity hooks: scene loads, Addressables (`SIMAM_OTEL_ADDRESSABLES`), UnityWebRequest, frame stats, XR (`SIMAM_OTEL_XR`) |
| `Editor` | `Simam.Otel.Editor` | Settings asset and inspector |
| `Samples~/TracedRequests` | none | Imported from Package Manager |
| `Tests/Runtime`, `Tests/Editor` | `Simam.Otel.Tests`, `Simam.Otel.Editor.Tests` | Unity Test Framework |

MIT licence. Built by Junaid Malik · Simam Digital.
