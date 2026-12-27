# ADR 0001: Our own small OTLP/HTTP exporter, not the OpenTelemetry .NET SDK, inside Unity

- Status: Accepted. Proven against the live Aspire 17 dashboard on 22 December 2026 (below).
- Date: 18 December 2026
- Evidence: [docs/research.md](../research.md)

## Context

The Unity client has to send spans and metrics to an OTLP collector, usually the Aspire dashboard. Those spans must
share trace ids with the ASP.NET Core API behind it. The client has to work under the following conditions.

- **Backends:** IL2CPP (Quest and Android builds), Mono (Editor and desktop), and ideally Web builds.
- **Language and stripping:** C# 9, with managed code stripping on.
- **Packaging:** the bridge is a UPM package, which can't ship a `link.xml`.

## Options

1. **The official OpenTelemetry .NET SDK** (`OpenTelemetry` + `OpenTelemetry.Exporter.OpenTelemetryProtocol`)
   unpacked into the project.
   - Maintainers say Unity is out of scope (#5964).
   - A recorded IL2CPP crash in the OTLP exporter (`DynamicMethod`, #4739).
   - Reports that Unity's Mono stubs `EventSource` (#2713).
   - About seven extra assemblies.
   - No JSON encoding, no UnityWebRequest, and an exporter thread of its own. No Web builds.
2. **SDK for the model, our exporter for the wire.** Use `System.Diagnostics.Activity`/`Meter` as the data model and
   write only the exporter.
   - This still carries DiagnosticSource with its dependencies, and the listener path relies on runtime pieces Unity
     may stub.
   - It saves little, because the encoding is the bulk of the work.
3. **Our own minimal exporter.**
   - Plain C# 9 data types for spans, metric points and the resource.
   - A W3C `traceparent` writer and parser.
   - A batch queue drained from Unity's main loop.
   - OTLP/HTTP sent with `UnityWebRequest`.
   - Behind an `IOtlpEncoder` with two implementations: hand-written protobuf (no `Google.Protobuf`) and JSON.

## Decision

Option 3.

- **No reflection, no `Reflection.Emit`, no threads.** Export runs from a coroutine or the player loop, so the same code
  works under IL2CPP, Mono and Web.
- **Default encoding: binary protobuf** (`application/x-protobuf`), because the Aspire dashboard is documented only as
  "Protobuf over HTTP". It is written by hand: OTLP needs only varints, length-delimited fields and fixed64. JSON
  (`application/json`, following the OTLP JSON rules) is kept as an option for collectors and for reading payloads
  while debugging.
- **The core code goes in `Runtime/Core` with no `UnityEngine` reference:** model, encoders, `traceparent`, batching
  and retry policy. `dotnet/src/Simam.UnityOtel.Core` compiles those files as links for
  .NET Standard 2.1 and C# 9, so xUnit v3 can test them fast, without a Unity Editor. Unity-facing code (hooks, UnityWebRequest transport, frame stats) lives in the rest of
  `Runtime`.
- **Our own SDK identity.** The official name `telemetry.sdk.name = opentelemetry` is reserved, so we use
  `telemetry.sdk.name = simam.unity.otel` and `telemetry.sdk.language = dotnet`.
- **Retries follow the OTLP spec:** 408, 429, 502, 503 and 504, with `Retry-After` and jittered backoff. Never retry a
  400.
- **Privacy defaults are off.** The defaults leave out anything about the person playing:
  - no `device.id` and no `SystemInfo.deviceUniqueIdentifier`;
  - no user or scene content in attributes;
  - full URLs reduced to scheme, host and path;
  - `service.instance.id` is a random UUID generated for each session.

  The device model and the XR display need an explicit opt-in.
- **Metrics are cumulative and never queued** (slice 3). Each export carries the totals since the start, so a failed one
  is dropped and the next makes it good. The dashboard accepts them as protobuf and as JSON.

## Consequences

- We own a small piece of encoding code. Golden-payload tests in the .NET test project cover it: each payload is
  decoded with the official protobuf definitions on the .NET side, as test-only code.
- No OpenTelemetry semantic-convention helpers. The attribute names we use are constants in one file and checked
  against the semconv pages.
- If Unity moves to CoreCLR and the official SDK becomes supported there, we can revisit. The public API of the
  package (spans, markers and metrics) should not need to change.

## What the live dashboard does (slice 1)

Tested with Aspire 17.0.0, the `http` launch profile, and payloads from our own encoders.

| Question | Answer |
|---|---|
| Does it accept protobuf? | Yes: 200, and the spans show up. |
| Does it accept JSON? | Yes: 200, and the spans show up. The docs don't promise it, so protobuf stays the default. |
| Is the API key enforced under the AppHost? | Yes: 401 without `x-otlp-api-key`. |
| How does a client get the key? | Aspire 17 makes one on the first run and keeps it in `~/.aspire/secrets`. `aspire secret get "AppHost:OtlpApiKey"` prints it. .NET user secrets are only imported once, on the first run (corrected 27 Dec 2026). |
| Where is OTLP/HTTP switched on? | `ASPIRE_DASHBOARD_OTLP_HTTP_ENDPOINT_URL` in `launchSettings.json` works. No `aspire.config.json` profile is needed. |
| Do the traces join? | Yes: our root span, our client span and the API's server span appeared as one trace, through `traceparent`. |

## What changed when hardening (slice 5, 25 Dec 2026)

| Question | Answer |
|---|---|
| Does the dashboard take gzip? | No: Aspire 17.0.0 answers 500 to protobuf and 400 to JSON, though OTLP says servers must accept it. So compression is a setting, off by default. |
| How is a web build's address allowed? | `ASPIRE_DASHBOARD_CORS_ALLOWED_ORIGINS` on the AppHost. It replaces the automatic list of the AppHost's own resources. The documented `DASHBOARD__OTLP__CORS__ALLOWEDORIGINS` had no effect there. |
| What happens to spans offline? | No answer at all means offline: the spans go back to the front of the queue, whose limit (2,048) covers everything waiting. An answer such as 503 means the collector is up, so that batch is still tried five times and then dropped. Nothing is written to disk, which would leave data on a player's device. |
| What about a partial success? | It is never resent. What was turned down is added to the count of dropped spans. |

The Collector fallback is not needed. Slice 2 (22 Dec 2026) proved the rest: the
package compiles in Unity 6000.4.2f1, and an IL2CPP web build with stripping on High sent a trace that the dashboard
joined to the API's span. IL2CPP on Windows and on a headset hasn't been tried.
