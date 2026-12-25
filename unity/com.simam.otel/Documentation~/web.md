# Web builds

The bridge works in Unity web builds. It uses no threads and never waits for an answer, and UnityWebRequest goes through the
browser. That brings the browser's own rule: a page may only call another address if the server there allows it (CORS).
Two servers have to say yes.

## Your API

`TracedWebRequest` adds a `traceparent` header, and the browser won't send the call unless your API allows that header by name.
In ASP.NET Core:

```csharp
builder.Services.AddCors(cors => cors.AddDefaultPolicy(policy => policy
    .WithOrigins("https://play.example.com")
    .WithMethods("GET", "POST")
    .WithHeaders("traceparent", "Content-Type")));

app.UseCors();
```

Only use `TracedWebRequest` for servers that allow the header. Send other calls as plain web requests.

## Your collector

It has to allow your page's origin and the headers `content-type`, plus `x-otlp-api-key` or whichever key header you use, and
`content-encoding` if you turn on compression.

For the Aspire dashboard, set this in the AppHost's launch profile:

```json
"ASPIRE_DASHBOARD_CORS_ALLOWED_ORIGINS": "http://localhost:8720"
```

It replaces the list Aspire makes from the AppHost's own resources, so add any of those that need it, separated by commas.

If you'd rather not open the collector to browsers, forward `/v1/traces` and `/v1/metrics` from the site that serves the game.
Then the calls stay on one address, and the server can add the key.

## Good to know

- Everything in a web build can be read by its players, and so can its requests. Don't give it a key that matters.
- An `https` page can't send to an `http` address, except on localhost.
- Closing the tab can lose the last few seconds of telemetry.

Tested on 25 December 2026 in a Chromium browser: a page on one port, the Aspire 17 dashboard and an API on two others.

Built by Junaid Malik · Simam Digital
