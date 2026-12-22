# Simam OpenTelemetry Bridge (`com.simam.otel`)

Sends OpenTelemetry traces and metrics from a Unity client to an OTLP/HTTP collector, such as the .NET Aspire
dashboard. Web requests carry a W3C `traceparent` header, so a tap in a headset and the API call behind it show up as
one trace.

**Status: early.** Spans work; metrics and XR details are next. See `NEXT.md` at the repository root for the plan, and
`docs/adr/0001-exporter.md` for why this package doesn't use the OpenTelemetry .NET SDK.

## Install

In Package Manager, choose **Add package from disk** and pick this folder's `package.json`. Alternatively, add a
git URL with `?path=unity/com.simam.otel`.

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

- Spans are sent every 5 seconds, and when the app pauses or quits (best effort: the app may close first).
- `TracedAddressables.LoadAssetAsync` is there when the project has Addressables.
- Scenes loaded without `SimamOtel.LoadSceneAsync` show up as a "scene loaded" moment with no duration.
- **API keys:** anything saved in the settings asset ships in the build. Supply a real key while the app runs, with
  `settings.SetHeader("x-otlp-api-key", key)` before `Start`.
- **http:// endpoints** in a player may need **Player Settings > Allow downloads over HTTP**.

## Privacy

Nothing that identifies the person playing is sent by default: no device id, no scene names or asset keys, and URLs are
cut to scheme, host, port and path. Only http(s) URLs are recorded, because a file path can hold a user name. Turn on
**Record Content Names** to send scene names and asset keys. The names and attributes you pass in are sent as they are.

## Layout

| Folder | Assembly | Notes |
|---|---|---|
| `Runtime/Core` | `Simam.Otel` | Plain C# 9, no `UnityEngine`. Also compiled by the .NET test project. |
| `Runtime` | `Simam.Otel` | Unity hooks: scene loads, Addressables (`SIMAM_OTEL_ADDRESSABLES`), UnityWebRequest, frame stats, XR (`SIMAM_OTEL_XR`) |
| `Editor` | `Simam.Otel.Editor` | Settings asset and inspector |
| `Tests/Runtime`, `Tests/Editor` | `Simam.Otel.Tests`, `Simam.Otel.Editor.Tests` | Unity Test Framework |

MIT licence. Built by Junaid Malik · Simam Digital.
