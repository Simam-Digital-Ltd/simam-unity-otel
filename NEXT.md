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

## Slice 2: Unity hooks for spans (done 22 Dec 2026)

- `unity/dev-project` is the empty Unity project Junaid chose for this. Tests: 20 play mode, 6 edit mode, plus 3 for
  Addressables in a scratch copy.
- `SimamOtel` (start, stop, spans, markers, scene loads), `SimamOtelSettings` with an inspector, `TracedWebRequest` and
  `TracedAddressables`. A hidden object drives the exporter from `Update` and flushes on pause and quit.
- Proven in an IL2CPP web build with stripping on High: root span, scene load, API call and the API's own span arrived
  in the dashboard as one trace.
- Learned: Unity resumes a coroutine waiting on a web request *before* it raises `completed`. A `using` block then
  disposes the request too early, so `TracedWebRequest` is its own yieldable and awaitable type.
- Not checked yet:
  - a 6000.0 editor (only 6000.4.2f1 is installed here);
  - IL2CPP on Windows (the module isn't installed) or on a headset;
  - whether the last batch gets out when a player quits.
- Sampling is done here too (a ratio for new traces; children follow their parent).

## Slice 3: metrics and XR resource attributes (done 24 Dec 2026)

- Metrics every 10 seconds to `/v1/metrics`: frame time histogram, dropped frames, memory and reconnects
  (`SimamOtel.CountReconnect()`). They are cumulative, so a lost export is made good by the next one and nothing is
  queued. The names are in `MetricNames`; OpenTelemetry has no conventions for these.
- Changed from the plan:
  - frame time comes from `Time.unscaledDeltaTime`, not `FrameTimingManager`, which needs a Player Setting. So it says
    how long a frame took, not whether the CPU or the GPU was slow;
  - memory comes from `ProfilerRecorder` counters, which work in release builds;
  - `SIMAM_OTEL_XR` now follows Unity's built-in XR module, so XR Plug-in Management isn't needed.
- `os.type`, `os.name` and `os.version` are always sent, without the build number. The device model and the XR display
  in use are opt-in (`RecordDeviceModel`). A device id is never sent.
- Proven in an IL2CPP web build with stripping on High: the Aspire dashboard took the metrics as protobuf and as JSON,
  and shows all six. Tests: 25 play mode, 6 edit mode, plus 3 for Addressables in a scratch copy.
- Not checked yet:
  - anything on a headset: the XR code compiles, but its refresh rate, dropped-frame count and display name have never
    run;
  - a browser that slows a background page to a few frames a second (rather than one) makes those count as dropped.

## Slice 4: the .NET side shows one trace (done 24 Dec 2026)

- Sample API for the invented "Lantern Grove" app: `GET /api/levels/{id}` and `POST /api/sessions/{id}/checkpoints`. It
  keeps nothing, and the session id must be a GUID, so a name can't end up there.
- `Simam.UnityOtel.AppHost.Tests` starts the real AppHost and reads the spans the API exports: they are children of the
  client's. The client side is the package's own Core code, not a Unity player.
- `Samples~/TracedRequests` in the package, tested in `unity/dev-project` against a stand-in API (27 play mode tests).
- Learned:
  - a plain build took Aspire's process launcher from the global 13.6.1 CLI. The AppHost project now points at the
    repo-local 17.0.0 one;
  - on a busy PC that launcher can take about 50 seconds to start, so the AppHost and the test allow 90;
  - `dotnet aspire run` didn't start with the default `https` profile, because Unity's telemetry address is `http`. The
    profile now allows that. Everything listens on localhost only.
- Proven on 25 Dec 2026: the sample ran in the Unity editor against the live AppHost, and the dashboard shows one trace
  of five spans, with each API span under the Unity request that caused it.

## Slice 5: harden and package for release

- Gzip, partial-success answers, reporting how many spans were dropped, offline buffer
  (in memory only).
- Web build check: CORS through `Dashboard:Otlp:Cors:AllowedOrigins`, and no blocking waits.
- `Documentation~` pages, `CHANGELOG`, version 0.1.0, a git URL install
  (`...git?path=unity/com.simam.otel#v0.1.0`).
- CI: a GitHub Actions workflow running `dotnet build`/`dotnet test`. A Unity test run waits until there's a licence
  plan; no Editor installs here.
- Decide with Junaid whether the repo goes public (it's private until he says yes).

## Open questions for Junaid

- Should the package minimum stay at Unity `6000.0`, or must 2022.3 be supported?
- The repo is private at `Simam-Digital-Ltd/simam-unity-otel`. Should it go public after slice 5?

---

Built by Junaid Malik · Simam Digital
