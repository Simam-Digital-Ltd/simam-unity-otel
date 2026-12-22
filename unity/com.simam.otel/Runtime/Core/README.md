# Runtime/Core

Code in this folder must not reference `UnityEngine` or `UnityEditor`. It holds the span and metric model, the OTLP
encoders, `traceparent`, batching and retry policy. `dotnet/src/Simam.UnityOtel.Core` compiles these files as
links so xUnit can test them without a Unity Editor.

Rules: C# 9 only (no init-only setters), no reflection, no `System.Reflection.Emit`, no threads.
