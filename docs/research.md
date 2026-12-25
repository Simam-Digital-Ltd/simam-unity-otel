# Research: OpenTelemetry from a Unity client

Checked on 18 December 2026. The question: can the official OpenTelemetry .NET SDK run inside a Unity player (Mono or
IL2CPP), or is a small OTLP/HTTP exporter of our own the safer route? The decision is in
[ADR 0001](adr/0001-exporter.md).

## 1. What Unity gives us

| Fact | Source |
|---|---|
| Two API compatibility levels: .NET Standard 2.1 (the default and the recommended one) and .NET Framework 4.8 plus .NET Standard 2.1 APIs. | [.NET profile support](https://docs.unity.com/en-us/engine/6000.0/manual/programming-environment/overview-of-dot-net-in-unity/dotnet-profile-support) |
| Mono uses JIT. IL2CPP is AOT and "doesn't support dynamic code generation". Several platforms (including Android/Quest builds shipped to stores) need IL2CPP. | Same page; [Scripting backends](https://docs.unity.com/en-us/engine/6000.0/manual/programming-environment/scripting-backends) |
| The C# compiler is Roslyn at C# 9.0, and some C# 9 features are missing: init-only setters, covariant returns and module initialisers. | [C# compiler](https://docs.unity.com/en-us/engine/6000.0/manual/programming-environment/overview-of-dot-net-in-unity/csharp-compiler) |
| Managed code stripping can't see reflection or runtime-generated code. `[Preserve]` keeps code, but **a package can't ship a `link.xml`**: it must sit in the project's `Assets` folder. | [Managed code stripping](https://docs.unity.com/en-us/engine/6000.0/manual/programming-environment/script-compilation/managed-code-stripping), [Preserving code](https://docs.unity.com/en-us/engine/6000.0/manual/programming-environment/script-compilation/managed-code-stripping/preserving) |
| The Web (WebGL) platform has no `System.Net.Http`, sockets or WebSockets. `UnityWebRequest` is the supported route; it uses the browser's Fetch API, needs CORS, and must not be busy-waited. | [Web networking](https://docs.unity.com/en-us/engine/6000.0/manual/platform-specific/webgl/develop/networking) |
| The UPM package layout is `package.json`, `Runtime/`, `Editor/`, `Tests/Runtime/`, `Tests/Editor/`, `Samples~/` and `Documentation~/`. Asmdefs are named `<company>.<package>[.Editor][.Tests]`. `name` and `version` are required; `displayName`, `description` and `unity` are recommended. Folders ending in `~` get no `.meta` files. | [Package layout](https://docs.unity.com/en-us/engine/6000.0/manual/packages-list/cus-pkg-development/cus-layout), [Package manifest](https://docs.unity.com/en-us/engine/6000.0/manual/packages-list/cus-pkg-development/upm-manifest-pkg) |

The Unity docs pages for third-party DLLs and NuGet returned 404, so none of the pages we read says whether NuGet
is supported directly. In practice a NuGet package has to be unpacked into the project by hand or with a community tool.

The package targets Unity 6000.0 as its minimum.

## 2. What the OpenTelemetry .NET SDK needs

| Fact | Source |
|---|---|
| `OpenTelemetry` 1.22.0 (14 Dec 2026) targets net462, netstandard2.0, netstandard2.1, net10.0 and net11.0. On netstandard it pulls in `Microsoft.Extensions.Configuration.EnvironmentVariables`, `Diagnostics.Abstractions` and `Logging.Configuration` (all 11.0.0). | [nuget.org/packages/OpenTelemetry](https://www.nuget.org/packages/OpenTelemetry) |
| `OpenTelemetry.Api` 1.22.0 needs `System.Diagnostics.DiagnosticSource` 11.x, which on netstandard2.0 also needs `System.Memory` and `System.Runtime.CompilerServices.Unsafe`. | [OpenTelemetry.Api](https://www.nuget.org/packages/OpenTelemetry.Api), [DiagnosticSource](https://www.nuget.org/packages/System.Diagnostics.DiagnosticSource) |
| The OTLP exporter 1.22.0 no longer lists Google.Protobuf or Grpc. It supports `grpc` (the default) and `http/protobuf`; **it has no JSON option**. "On single-threaded platforms `ForceFlush()` … returns `false` while exports are still pending." | [Exporter package](https://www.nuget.org/packages/OpenTelemetry.Exporter.OpenTelemetryProtocol), [exporter README](https://github.com/open-telemetry/opentelemetry-dotnet/blob/main/src/OpenTelemetry.Exporter.OpenTelemetryProtocol/README.md) |
| The official docs say it supports "all officially supported versions of .NET and .NET Framework". Unity, Mono and IL2CPP are not mentioned. | [opentelemetry.io/docs/languages/dotnet](https://opentelemetry.io/docs/languages/dotnet/) |
| **Maintainers decline Unity.** In #5964 (closed as not planned, Nov 2024) a maintainer said Unity is "beyond the scope" of what they support and "you'll be working through issues yourself". | [#5964](https://github.com/open-telemetry/opentelemetry-dotnet/issues/5964) |
| **IL2CPP failure on record.** In #4739 the OTLP exporter threw `PlatformNotSupportedException` from `Reflection.Emit.DynamicMethod` on Android/IL2CPP (SDK 1.5.1). The issue was closed by the stale bot with no fix. | [#4739](https://github.com/open-telemetry/opentelemetry-dotnet/issues/4739) |
| A community report (not from a maintainer, Mar 2026) says that Unity's Mono fork stubs `EventSource`/`EventListener`, so the SDK "silently fails". It also guesses this may change with Unity's CoreCLR move. | [#2713](https://github.com/open-telemetry/opentelemetry-dotnet/issues/2713) |
| Maintainers have considered dropping the netstandard targets, which would "lose mono/unity/xamarin". That discussion is still open. | [#3448](https://github.com/open-telemetry/opentelemetry-dotnet/issues/3448) |

Nothing we read confirms that 1.22.0 works under IL2CPP. The dependency tree is about seven assemblies the game
must carry. Some of the code relies on reflection, which a package can't protect from stripping because it can't ship a
`link.xml`. The batch processor also exports on a thread of its own, and on Web builds there is no `HttpClient` at all.

`System.Diagnostics.Activity` as a data type is a different question. The maintainer in #5964 notes that "Unity does
support Activity", but we would still carry the DiagnosticSource package and its dependencies for little gain.

## 3. The wire format we would write ourselves

From [the OTLP specification](https://opentelemetry.io/docs/specs/otlp/) (OTLP 1.12.0):

- OTLP/HTTP is a `POST` to `/v1/traces`, `/v1/metrics` or `/v1/logs`, on port 4318 by default. HTTP/1.1 is fine,
  which matters because UnityWebRequest doesn't speak gRPC.
- The `Content-Type` is `application/x-protobuf` (binary) or `application/json`.
- JSON follows the proto3 mapping, with these exceptions:
  - `traceId` and `spanId` are **hex strings**, not base64.
  - Enums are **integers**.
  - Keys are lowerCamelCase.
  - 64-bit integers such as `startTimeUnixNano` are decimal strings.
- `gzip` is allowed and servers must accept it. The Aspire 17.0.0 dashboard doesn't: it answers 500 to protobuf and
  400 to JSON (tried 25 Dec 2026).
- Retry on 408, 429, 502, 503 and 504 only, and honour `Retry-After`. Never retry a 400, or a 200 with
  `partialSuccess` set.

From [W3C Trace Context](https://www.w3.org/TR/trace-context/):

- `traceparent` is `00-{32 hex trace-id}-{16 hex parent-id}-{2 hex flags}`. That is 55 characters, lowercase hex only.
- An all-zero trace-id or parent-id is invalid. Flag `01` means sampled.
- `tracestate` is optional, up to 32 `key=value` members.

From the semantic conventions:

- An HTTP client span is named `{method}` or `{method} {url.template}`, never the raw path. Its kind is `CLIENT`
  (`kind: 3`).
- Its required attributes are `http.request.method`, `server.address`, `server.port` and `url.full` (with credentials
  removed). Add `http.response.status_code` when there is a response, and `error.type` on failure.
- 4xx and 5xx responses on a client span are `Error`.
  ([HTTP spans](https://opentelemetry.io/docs/specs/semconv/http/http-spans/))
- On the resource:
  - `service.name` and `service.instance.id` are required. The instance id should be a random UUID.
  - `telemetry.sdk.name` is reserved for the official SDK ("opentelemetry"), so ours must identify itself under its
    own name.
  - `os.type`, `os.name` and `os.version` describe the OS.
  ([resource](https://opentelemetry.io/docs/specs/semconv/resource/), [service](https://opentelemetry.io/docs/specs/semconv/resource/service/), [os](https://opentelemetry.io/docs/specs/semconv/resource/os/))
- `device.*` has moved to the
  [client-side conventions](https://github.com/open-telemetry/semantic-conventions-client-side) (read 24 Dec 2026).
  `device.model.identifier` is still the model; `device.id` carries a privacy warning, and we never send it.
- Neither set of conventions has metrics for frame time, dropped frames or a game engine's memory, so ours are named
  `simam.unity.*`. Metric rules we follow: base units (`s`, `By`, `{frame}`) and no unit in the name.

## 4. The receiving end: the Aspire dashboard

From [aspire.dev/dashboard/configuration](https://aspire.dev/dashboard/configuration/) and
[enable-browser-telemetry](https://aspire.dev/dashboard/enable-browser-telemetry/) (Aspire 17 docs):

- The dashboard accepts OTLP over gRPC and OTLP over HTTP. The HTTP endpoint "receives telemetry using Protobuf over
  HTTP". **JSON isn't mentioned either way.**
- `ASPIRE_DASHBOARD_OTLP_HTTP_ENDPOINT_URL` turns on the HTTP endpoint. The standalone container serves it on 18890.
- **When the AppHost launches the dashboard, the OTLP/HTTP endpoint is off by default.** The two pages disagree on
  where to set it: one says an `aspire.config.json` launch profile, the other shows `launchSettings.json`.
- Auth: `Dashboard:Otlp:AuthMode` is `ApiKey`, `ClientCertificate` or `Unsecured`, and a key is sent as the
  `x-otlp-api-key` header. Under the AppHost an API key is enabled automatically, according to the browser-telemetry
  page; the configuration page gives `Unsecured` as the default. Slice 1 found that the AppHost does enforce a key
  ([ADR 0001](adr/0001-exporter.md)).
- CORS: `Dashboard:Otlp:Cors:AllowedOrigins`, but under the AppHost only `ASPIRE_DASHBOARD_CORS_ALLOWED_ORIGINS`
  worked (tried 25 Dec 2026). This matters only for Unity Web builds. Under the AppHost, resource
  origins are allowed automatically.

## 5. Conclusion

The full SDK is unsupported on Unity and has a recorded IL2CPP failure. It is also heavy for a game, and its exporter
can't do JSON and doesn't use UnityWebRequest. A small exporter of our own avoids all of that:

- plain C# 9 with no reflection;
- OTLP/HTTP through UnityWebRequest;
- our own span/metric model;
- the encoder kept behind an interface.

Because the dashboard is only documented to take protobuf, binary protobuf (written by hand, with no
`Google.Protobuf`) should be the default encoding, and JSON a debug option. Slice 1 proved that the
Aspire 17 dashboard accepts both.

## Packages that would be needed (each needs Junaid's go)

| Where | Package | Why | Status |
|---|---|---|---|
| Unity, optional | `com.unity.addressables` | Asset-load spans (slice 2). Compiled in only when present, through `versionDefines`. | Not added. Tested on 22 Dec 2026 with 2.9.1, in a scratch copy |
| Unity, optional | `com.unity.xr.management` | Not needed after all: slice 3 uses Unity's built-in XR module. | Not added |
| Unity, tests | `com.unity.test-framework` | Unity-side play-mode tests. Usually already in a project. | Not added |
| .NET sample | `OpenTelemetry.*` 1.21.0 and `Aspire.Hosting.*` 17.0.0 | ServiceDefaults and AppHost. **Already in the local NuGet cache**, so nothing new is downloaded. 1.22.0 is out; moving to it is a deliberate bump. | Used from cache |
| .NET tests | `Google.Protobuf` and the OTLP proto files | Decode golden payloads in `Simam.UnityOtel.Core.Tests` (slice 1). | **Approved 22 Dec 2026, test project only.** Added: 3.36.2, from the cache |
| .NET sample | `YamlDotNet` 18.1.2 | Security pin. Aspire.Hosting 17.0.0 asks for 18.1.0, which has [GHSA-r5w3-c3gf-w53h](https://github.com/advisories/GHSA-r5w3-c3gf-w53h). | Pinned, from the cache |
| .NET tests | `Aspire.Hosting.Testing` 17.0.0 | Trace-join integration test (slice 4). | **Approved 22 Dec 2026, test projects only.** Added on 24 Dec 2026; it also downloaded `Polly.Extensions` 8.7.0, which it depends on |
| Not planned | `OpenTelemetry`, `OpenTelemetry.Exporter.OpenTelemetryProtocol`, `Google.Protobuf`, `System.Diagnostics.DiagnosticSource` inside Unity | Rejected in ADR 0001. | Not added |
