# Simam Unity OTel

An open-source bridge that sends OpenTelemetry traces and metrics from a Unity client to an OTLP collector, typically
the .NET Aspire dashboard. Web requests from the client carry a W3C `traceparent` header. That way a Unity XR app's
scene loads, asset loads and taps line up, in one trace, with the ASP.NET Core API spans behind them.

**Status: early.** The exporter core works: ids, `traceparent`, spans, OTLP protobuf and JSON, batching and retry rules.
It has been tested against the live Aspire 17 dashboard from .NET. The Unity side (hooks, sending through
UnityWebRequest, settings) isn't written yet, and nothing has been run inside Unity.

The plan is in [NEXT.md](NEXT.md).

```mermaid
flowchart LR
    subgraph Unity["Unity XR app (IL2CPP / Mono)"]
        H[Hooks<br/>scene and asset loads, frame stats,<br/>XR device info, gameplay markers]
        C[Core<br/>spans, metrics, traceparent,<br/>OTLP encoder, batch + retry]
        W[UnityWebRequest]
        H --> C --> W
    end
    subgraph Aspire["Aspire 17 AppHost (dotnet/)"]
        D[Aspire dashboard<br/>OTLP/HTTP :18720]
        A[Sample API<br/>ASP.NET Core + OpenTelemetry]
    end
    W -- "OTLP/HTTP POST /v1/traces, /v1/metrics" --> D
    W -- "API call + traceparent header" --> A
    A -- "OTLP (ServiceDefaults)" --> D
```

## Why not the OpenTelemetry .NET SDK inside Unity?

The OpenTelemetry .NET maintainers don't support Unity, and its OTLP exporter has a recorded IL2CPP failure
(`Reflection.Emit`). It also brings about seven assemblies and its own export thread, and it has no Web-build path. The
bridge instead ships a small exporter of its own. It is plain C#, sends through UnityWebRequest and writes protobuf by
hand. See [docs/research.md](docs/research.md) and [ADR 0001](docs/adr/0001-exporter.md).

## Privacy

The defaults send nothing that identifies the person playing:

- no device identifiers;
- no user or scene content;
- URLs cut to scheme, host and path;
- a random id for each session.

Device model and XR runtime details are opt-in.

## Layout

| Path | What |
|---|---|
| `unity/com.simam.otel/` | UPM package: `Runtime/` (with `Runtime/Core/`, free of UnityEngine), `Editor/`, `Tests/` |
| `dotnet/` | Aspire 17 AppHost, sample API, ServiceDefaults and xUnit v3 tests (.NET 10) |
| `docs/` | Research and architecture decisions |

## Build and test (.NET sample)

```powershell
cd dotnet
dotnet build Simam.UnityOtel.slnx
dotnet test --solution Simam.UnityOtel.slnx
```

Run the sample with the repo-local Aspire CLI (`dotnet tool restore`, then `dotnet aspire run`). The global `aspire`
is 13.6.1 and is left alone.

## Licence

MIT. See [LICENSE](LICENSE).

---

Built by Junaid Malik · Simam Digital
