// Sample API that the Unity client calls. ASP.NET Core reads the incoming W3C `traceparent` header by default, so a
// request from the Unity bridge continues the client's trace.
using System.Diagnostics;
using Simam.UnityOtel.SampleApi;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();
builder.AddWebClients();

var app = builder.Build();

app.UseCors();
app.MapDefaultEndpoints();

// Echoes the trace the request joined, so a client (or a smoke test) can check that propagation worked.
app.MapGet("/api/ping", () => TraceEcho.From(Activity.Current));

app.MapLanternGrove();

app.Run();
