# NEXT

Slice 0 (skeleton) is done:

- Folder layout, the UPM `package.json` and empty assembly definitions with `.meta` files.
- An Aspire 17 AppHost, a sample API and ServiceDefaults.
- One placeholder test. `dotnet build` and `dotnet test` are green.
- Research is in `docs/research.md`; the exporter decision is in `docs/adr/0001-exporter.md`.

Each slice below is one commit (or a short series) that leaves the build green.

## Slice 1: exporter core and proof against the dashboard

- In `Runtime/Core`, with no UnityEngine:
  - `TraceId`/`SpanId` (random, non-zero, lowercase hex) and `TraceParent` (parse and format to the W3C rules);
  - `SpanData`, `Resource`, attributes;
  - `IOtlpEncoder` with `OtlpProtobufEncoder` (hand-written varint/length-delimited, the default) and
    `OtlpJsonEncoder` (hex ids, integer enums, int64 as strings);
  - a bounded batch queue;
  - a retry policy: 408/429/502/503/504 with `Retry-After` and jittered backoff, never 400, never on `partialSuccess`.
- Add `dotnet/tests/Simam.UnityOtel.Core.Tests` (`netstandard2.1`-compatible files linked from `Runtime/Core`). Include
  golden payloads, decoded in the test with the official OTLP protos. That needs `Google.Protobuf` plus the proto
  files. **Junaid approved this on 22 Dec 2026 for the test project only**; it never goes in the Unity package or the
  sample API.
- Spike: POST a hand-built span to the AppHost dashboard's OTLP/HTTP endpoint (18720) and settle three things:
  - Does the dashboard accept `application/json` as well as protobuf?
  - Does the AppHost enforce `x-otlp-api-key`, and how does the client get the key?
  - Does the endpoint work from `launchSettings.json`, or only from an `aspire.config.json` launch profile? The docs
    disagree.

  Record the answers in ADR 0001.

## Slice 2: Unity hooks for spans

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
- The AppHost turns on OTLP/HTTP for the dashboard (whatever slice 1 found) and passes the endpoint and key to the
  Unity sample through a small `GET /api/telemetry-config` for development only. Alternatively it documents them.
- Integration test (needs `Aspire.Hosting.Testing` 17.0.0. Only 13.4.6 is cached, so **ask Junaid before adding it**): send a request with a known `traceparent` and check the
  API span is a child of it.
- A `Samples~/TracedRequests` sample in the package. It has a scene-less MonoBehaviour that loads a level and calls the
  API.

## Slice 5: harden and package for release

- Sampling (parent-based ratio), batch limits, gzip, back-pressure (drop the oldest, count the drops), offline buffer
  (in memory only).
- Web build check: CORS through `Dashboard:Otlp:Cors:AllowedOrigins`, and no blocking waits.
- `Documentation~` pages, `CHANGELOG`, version 0.1.0, a git URL install
  (`...git?path=unity/com.simam.otel#v0.1.0`).
- CI: a GitHub Actions workflow running `dotnet build`/`dotnet test`. A Unity test run waits until there's a licence
  plan; no Editor installs here.
- Decide with Junaid whether the repo goes public (it's private until he says yes).

## Open questions for Junaid

- OK to add `Aspire.Hosting.Testing` 17.0.0 for the slice 4 integration test? Only 13.4.6 is cached.
- Should the package minimum stay at Unity `6000.0`, or must 2022.3 be supported?
- The repo isn't on GitHub yet. The active gh account can't see Simam-Digital-Ltd; see the report from the thread that
  created this.

---

Built by Junaid Malik · Simam Digital
