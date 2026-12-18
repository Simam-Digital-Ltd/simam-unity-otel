# ADR 0001: Our own small OTLP/HTTP exporter, not the OpenTelemetry .NET SDK, inside Unity

- Status: Accepted (skeleton). Slice 1 checks that the Aspire 17 dashboard accepts it.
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
  and retry policy. A `netstandard2.1` .NET test project compiles those files as links, so xUnit v3 can test them fast,
  without a Unity Editor. Unity-facing code (hooks, UnityWebRequest transport, frame stats) lives in the rest of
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

  Device model and XR runtime need an explicit opt-in. See NEXT.md.

## Consequences

- We own a small piece of encoding code. Golden-payload tests in the .NET test project cover it: each payload is
  decoded with the official protobuf definitions on the .NET side, as test-only code.
- No OpenTelemetry semantic-convention helpers. The attribute names we use are constants in one file and checked
  against the semconv pages.
- If Unity moves to CoreCLR and the official SDK becomes supported there, we can revisit. The public API of the
  package (spans, markers and metrics) should not need to change.
- **Risk:** the AppHost-launched dashboard may need its OTLP/HTTP endpoint enabled and an API key sent. Slice 1
  settles both. If the dashboard rejects our payloads, the fallback is to send them to an OpenTelemetry Collector and
  let it forward to the dashboard over gRPC. The Collector runs as a container, and there is no Docker yet.
