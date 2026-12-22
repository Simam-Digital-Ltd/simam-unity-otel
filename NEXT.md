# NEXT

Slice 0 (skeleton) is done:

- Folder layout, the UPM `package.json` and empty assembly definitions with `.meta` files.
- An Aspire 17 AppHost, a sample API and ServiceDefaults.
- One placeholder test. `dotnet build` and `dotnet test` are green.
- Research is in `docs/research.md`; the exporter decision is in `docs/adr/0001-exporter.md`.

Each slice below is one commit (or a short series) that leaves the build green.

## Slice 1: exporter core and proof against the dashboard (done 22 Dec 2026)

- `Runtime/Core` holds ids, `TraceParent`, `SpanData`, attributes, `OtelResource`, the protobuf and JSON encoders,
  `BatchQueue` (drops the oldest when full and counts the drops) and `RetryPolicy`.
- `dotnet/src/Simam.UnityOtel.Core` compiles those files as .NET Standard 2.1 and C# 9, the way Unity does.
  `dotnet/tests/Simam.UnityOtel.Core.Tests` decodes protobuf payloads with the official OTLP v1.12.0 types.
- Proven against the live Aspire 17 dashboard; the answers are in ADR 0001. It hasn't been compiled in a Unity Editor
  or run under IL2CPP yet. That's the first thing to do in slice 2.

## Slice 2: Unity hooks for spans

- First, compile the package in a Unity 6000.0 project and make an IL2CPP build. That needs Junaid: he picks the
  project or makes an empty one.
- Time spans with a monotonic clock (`Stopwatch`) added to one wall-clock start. The device clock can jump, and the
  dashboard shows a span that ends before it starts as lasting 24 days.
- `SimamOtel` entry point and a `SimamOtelSettings` ScriptableObject (endpoint, headers, service name/version,
  sampling, encoding), with an Editor inspector.
- A transport using `UnityWebRequest` (`UploadHandlerRaw`, `SetRequestHeader`). It is driven from a coroutine or the
  player loop, with no threads.
- Spans for:
  - scene load (`SceneManager.LoadSceneAsync`, `sceneLoaded`);
  - Addressables loads, behind `SIMAM_OTEL_ADDRESSABLES` (wrap `AsyncOperationHandle` completion);
  - web requests, through a `TracedWebRequest` helper that starts a CLIENT span and sets `traceparent`. Name the span
    `{method}` or `{method} {template}`. Strip the query and fragment from `url.full`.
- Custom gameplay markers: `SimamOtel.Marker("checkpoint.reached", attrs)` as span events or short spans.
- Flush on `Application.quitting` and on pause, best-effort.

## Slice 3: metrics and XR resource attributes

- Metrics:
  - frame time histogram and dropped-frame counter (`FrameTimingManager`; XR display stats behind `SIMAM_OTEL_XR`);
  - memory gauges (`Profiler.GetTotalAllocatedMemoryLong` and others);
  - a reconnect counter.

  Encode them as OTLP metrics (`/v1/metrics`).
- Resource:
  - `service.*`, plus `service.instance.id` as a random UUID for each session;
  - `os.type`, `os.name`, `os.version`;
  - `telemetry.sdk.*` as `simam.unity.otel`.
- XR device info is **opt-in**: headset model and XR runtime/loader. Read the semconv `device.*` page first.
  `device.id` is never sent, even when opted in.
- Tests prove every opt-in is off by default.

## Slice 4: the .NET side shows one trace

- Sample API endpoints that a fictional XR training app ("Lantern Grove") calls: `GET /api/levels/{id}`,
  `POST /api/sessions/{id}/checkpoints`. They return invented data.
- OTLP/HTTP is already on (18720, in `launchSettings.json`). Set `AppHost:OtlpApiKey` in user secrets so the key stays
  the same between runs, and document pasting it into `SimamOtelSettings`. Never ship a key in a build or commit one.
- Integration test (needs `Aspire.Hosting.Testing` 17.0.0; **Junaid approved it on 22 Dec 2026 for test projects
  only**): send a request with a known `traceparent` and check the
  API span is a child of it.
- A `Samples~/TracedRequests` sample in the package. It has a scene-less MonoBehaviour that loads a level and calls the
  API.

## Slice 5: harden and package for release

- Sampling (parent-based ratio), batch limits, gzip, reporting how many spans were dropped, offline buffer
  (in memory only).
- Web build check: CORS through `Dashboard:Otlp:Cors:AllowedOrigins`, and no blocking waits.
- `Documentation~` pages, `CHANGELOG`, version 0.1.0, a git URL install
  (`...git?path=unity/com.simam.otel#v0.1.0`).
- CI: a GitHub Actions workflow running `dotnet build`/`dotnet test`. A Unity test run waits until there's a licence
  plan; no Editor installs here.
- Decide with Junaid whether the repo goes public (it's private until he says yes).

## Open questions for Junaid

- Should the package minimum stay at Unity `6000.0`, or must 2022.3 be supported?
- The repo isn't on GitHub yet. The active gh account can't see Simam-Digital-Ltd; see the report from the thread that
  created this.

---

Built by Junaid Malik · Simam Digital
