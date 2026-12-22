# CLAUDE.md

@AGENTS.md

## Claude Code specifics

- Check .NET, Aspire and ASP.NET Core API shapes on Microsoft Learn or aspire.dev, and OpenTelemetry rules on
  opentelemetry.io. Don't rely on memory: OTLP JSON and semconv details are easy to get subtly wrong.
- Plan first for anything larger than one file. Write the plan, name the tests that will prove it, then build.
- When you run the AppHost, note the PIDs that `aspire run` prints and stop only those. Child service processes can
  outlive the AppHost; stop them by their own PID.
- Start a Unity Editor only in batch mode and only on `unity/dev-project` or a scratch copy of it. Never touch any other
  Unity project.
