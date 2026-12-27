# Collectors

Anything that takes OTLP over HTTP works. Enter the base address; `/v1/traces` and `/v1/metrics` are added for you. OTLP
over gRPC isn't supported, because UnityWebRequest can't speak it.

## The Aspire dashboard

- **Address:** OTLP over HTTP is off until the AppHost's launch profile sets `ASPIRE_DASHBOARD_OTLP_HTTP_ENDPOINT_URL`,
  for example to `http://localhost:18720`. With an `https` profile, a plain `http` address also needs
  `ASPIRE_ALLOW_UNSECURED_TRANSPORT` set to `true`.
- **Key:** the dashboard refuses telemetry without its key, sent in a header called `x-otlp-api-key`. Aspire 17
  makes one on the AppHost's first run and keeps it. To print it, run `aspire secret get "AppHost:OtlpApiKey"`. Don't set
  it with `dotnet user-secrets`: Aspire 17 only imports those once, the first time an AppHost runs.
- **Encoding:** it takes protobuf (the default) and JSON.
- **Compression:** leave it off. Aspire 17.0.0 answers gzip with an error (500 for protobuf, 400 for JSON).

## Keys

Anything saved in the settings asset ships in the build, where anyone can read it. Supply a real key while the app runs:

```csharp
settings.SetHeader("Authorization", "Bearer " + token);
SimamOtel.Start(settings);
```

## Compression

Set **Compression** to Gzip for a collector that takes it; the OTLP specification says they all should. Requests under 1 KB
are sent as they are.

## When the collector can't be reached

- **Nothing answers:** spans stay in memory, up to 2,048 of them, then the oldest go. It keeps trying, at most every 16
  seconds, and sends what it has when the connection is back. Nothing is written to disk, so quitting while offline loses
  them.
- **It answers that it's busy** (408, 429, 502, 503 or 504): the same batch is sent again, up to five times, waiting as
  long as `Retry-After` asks.
- **It refuses** (such as 400 or 401): the batch is dropped.
- **It takes only some of a batch:** the rest is dropped, as the OTLP specification requires.

Metrics are running totals, so a lost export is made good by the next one. The `simam.unity.span.dropped` metric says how many
spans were lost, and the log explains each kind of problem once.

Built by Junaid Malik · Simam Digital
