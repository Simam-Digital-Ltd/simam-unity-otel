# Simam OpenTelemetry Bridge (`com.simam.otel`)

Sends OpenTelemetry traces and metrics from a Unity client to an OTLP/HTTP collector, such as the .NET Aspire
dashboard. Web requests carry a W3C `traceparent` header, so a tap in a headset and the API call behind it show up as
one trace.

**Status: early.** `Runtime/Core` works and is tested from .NET; the Unity hooks aren't written yet. See `NEXT.md` at the repository root for the
slice plan, and `docs/adr/0001-exporter.md` for why this package doesn't use the OpenTelemetry .NET SDK.

## Install (once slice 2 lands)

In Package Manager, choose **Add package from disk** and pick this folder's `package.json`. Alternatively, add a
git URL with `?path=unity/com.simam.otel`.

## Privacy

Nothing that identifies the person playing is sent by default: no device id, no user or scene content, and URLs are
cut to scheme, host and path. Device model and XR runtime details are opt-in.

## Layout

| Folder | Assembly | Notes |
|---|---|---|
| `Runtime/Core` | `Simam.Otel` | Plain C# 9, no `UnityEngine`. Also compiled by the .NET test project. |
| `Runtime` | `Simam.Otel` | Unity hooks: scene loads, Addressables (`SIMAM_OTEL_ADDRESSABLES`), UnityWebRequest, frame stats, XR (`SIMAM_OTEL_XR`) |
| `Editor` | `Simam.Otel.Editor` | Settings asset and inspector |
| `Tests/Runtime`, `Tests/Editor` | `Simam.Otel.Tests`, `Simam.Otel.Editor.Tests` | Unity Test Framework |

MIT licence. Built by Junaid Malik · Simam Digital.
