# Simam OpenTelemetry Bridge

Sends OpenTelemetry traces and metrics from a Unity game or XR app to an OTLP/HTTP collector, such as the .NET Aspire
dashboard. Web requests carry a W3C `traceparent` header, so what the player did and what your API did about it show up as
one trace.

- [Collectors](collectors.md): the Aspire dashboard, other collectors, being offline
- [Web builds](web.md): what a browser needs from your servers
- [Privacy](privacy.md): what is sent, what isn't, and what you can turn on
- [Troubleshooting](troubleshooting.md)

## Requirements

Unity 6000.0 or later. It has been tested on 6000.4.2f1 in the editor, as a web build (IL2CPP) and as a Windows build (Mono).
It hasn't run on a headset yet, or on IL2CPP outside the web.

## Install

In Package Manager, choose **Install package from git URL** and enter:

```
https://github.com/Simam-Digital-Ltd/simam-unity-otel.git?path=unity/com.simam.otel#v0.1.0
```

While the repository is private, git on your PC must be signed in to an account that can see it.

## A first trace

1. Choose **Assets > Create > Simam > OpenTelemetry Settings** and enter your collector's address.
2. Start telemetry once, early on:

   ```csharp
   SimamOtel.Start(settings);
   ```

3. Trace something:

   ```csharp
   using (var level = SimamOtel.StartSpan("open level"))
   {
       yield return SimamOtel.LoadSceneAsync("Grove", LoadSceneMode.Additive, level);
       using (var request = UnityWebRequest.Get("http://localhost:5720/api/levels/lantern-path"))
       {
           yield return TracedWebRequest.Send(request, level, "/api/levels/{id}");
       }
   }
   ```

The **Traced requests** sample does this against a real API. Import it from the package's **Samples** tab.

## What you can call

| Call | What it does |
|---|---|
| `SimamOtel.Start(settings)`, `Stop()` | Begins and ends telemetry. Quitting stops it for you |
| `SimamOtel.StartSpan(name, parent)` | Times something. End it, or put it in a `using` block |
| `SimamOtel.LoadSceneAsync(...)` | Loads a scene inside a span |
| `TracedWebRequest.Send(request, parent, urlTemplate)` | Sends a request inside a span, with `traceparent`. Yield it or await it |
| `TracedAddressables.LoadAssetAsync(...)` | Loads an asset inside a span, when the project has Addressables |
| `SimamOtel.Marker(name, attributes, span)` | Records that something happened |
| `SimamOtel.CountReconnect()` | Adds one to the reconnects metric |
| `SimamOtel.Flush()` | Sends everything now, without waiting |
| `SimamOtel.DroppedSpans` | Spans that never reached the collector |

Every call is safe before `Start`: nothing is recorded and nothing fails. Call them from the main thread.

Built by Junaid Malik · Simam Digital
