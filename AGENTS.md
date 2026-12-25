# Working in this repository (for coding agents and people)

This file is the contract for anyone changing this code, human or AI. Claude Code reads `CLAUDE.md`, which points
here; other agents (Copilot, Codex, Cursor) read `AGENTS.md` directly. Keep it short and true: if a rule here is
wrong, fix the rule in the same change.

## What this is

An open-source bridge that sends OpenTelemetry traces and metrics from a Unity client to an OTLP/HTTP collector,
usually the .NET Aspire dashboard. W3C `traceparent` on web requests joins client spans to the ASP.NET Core spans
behind them. Two halves: a UPM package (`unity/com.simam.otel`) and a .NET 10 sample (`dotnet/`). Sample names and
data are invented.

## Commands

| Task | Command (from `dotnet/`) |
|---|---|
| Build everything (warnings are errors) | `dotnet build Simam.UnityOtel.slnx` |
| Tests | `dotnet test --solution Simam.UnityOtel.slnx` |
| Only the quick tests, without starting the AppHost | `dotnet test --project tests/Simam.UnityOtel.Core.Tests`, or `SampleApi.Tests` |
| Run the sample with the dashboard | `dotnet tool restore`, then `dotnet aspire run --detach --format Json --non-interactive` (prints the PIDs) |

Aspire 17 runs from the repo-local `Aspire.Cli` tool (`dotnet/dotnet-tools.json`). Never update the global `aspire`
(13.6.1): other repos on this machine depend on it.

`dotnet/src/Simam.UnityOtel.Core` compiles `Runtime/Core` as linked files, so most logic is tested without Unity. Put
logic there when you can. The Unity layer is tested in `unity/dev-project`; its README has the commands. CI
(`.github/workflows/dotnet.yml`) runs the .NET build and tests; it has no Unity step, which would need a licence.

## Architecture rules

- **`Runtime/Core` has no `UnityEngine` or `UnityEditor` reference.** It holds:
  - the model and the encoders;
  - `traceparent`;
  - batching and retry.

  It must compile both in Unity and in `dotnet/src/Simam.UnityOtel.Core` (.NET Standard 2.1, C# 9). Every new file in
  the package needs a `.meta` file.
- **Unity-safe code only in the package:**
  - C# 9 and no init-only setters;
  - no reflection, no `System.Reflection.Emit`, no threads or `Task.Run`;
  - export runs from the player loop or a coroutine.

  A package can't ship `link.xml`, so nothing may depend on code surviving stripping by luck.
- **No OpenTelemetry .NET SDK, Google.Protobuf or DiagnosticSource inside Unity** ([ADR 0001](docs/adr/0001-exporter.md)).
  The OTLP protobuf is written by hand. Tests decode payloads with the official OTLP types.
- **Optional Unity packages are compiled in only through `versionDefines`:**
  - `SIMAM_OTEL_ADDRESSABLES` (Addressables) and `SIMAM_OTEL_XR` (Unity's built-in XR module);
  - `package.json` depends only on modules built into Unity, never on a package that has to be downloaded.
- **Attribute names come from `AttributeNames`, metric names from `MetricNames`.** Each one is checked against
  the OpenTelemetry semantic conventions pages. `telemetry.sdk.name` is `simam.unity.otel`, never `opentelemetry`, which is reserved.

## Rules that are not negotiable

1. **Privacy by default.** Never send any of the following unless a setting the developer turns on allows it:
   - a device identifier (`SystemInfo.deviceUniqueIdentifier`, `device.id`): these two are never sent, opted in or not;
   - the device model or headset;
   - a user name, or user or scene content, which includes scene names and asset keys;
   - query strings, URL fragments, or URLs that aren't http(s) (a file path can hold a user name).

   Every opt-in has a test proving it is off by default.
2. **Fictional data only.** Never name a real employer, client or public health body anywhere in the repository.
3. **No package downloads without Junaid's go.** The .NET sample uses versions already in the local NuGet cache. Name
   a new package in `docs/research.md` and ask.
4. **Never install or upgrade a Unity Editor, and never open or modify Junaid's Unity projects.** Reading them is allowed. The only project to open is `unity/dev-project`.
5. **Tests prove behaviour.** Never delete or weaken a test to make a build pass.
6. **Processes are stopped by PID**, never by name: other work on this machine runs `dotnet` and Aspire too.

## Conventions

- .NET 10, C# latest, nullable on, `TreatWarningsAsErrors`, Central Package Management (`dotnet/Directory.Packages.props`).
- Tests: xUnit v3 and Shouldly. No FluentAssertions.
- Ports for this repo end in 720: AppHost 17720/15720, dashboard OTLP/HTTP 18720, API 5720,
  a web build served locally 8720.
- Commits are authored by Junaid Malik, with no AI co-author trailer. One slice per commit, and the message explains
  why.
- README and docs end with "Built by Junaid Malik · Simam Digital". MIT licence.

## Where to look

- The plan: `NEXT.md`.
- Research and sources: `docs/research.md`.
- Decisions: `docs/adr/`.
- Package notes: `unity/com.simam.otel/README.md` and `Runtime/Core/README.md`.
