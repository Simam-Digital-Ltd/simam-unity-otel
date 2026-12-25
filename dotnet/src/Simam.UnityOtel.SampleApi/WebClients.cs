using Microsoft.Net.Http.Headers;

namespace Simam.UnityOtel.SampleApi;

/// <summary>
/// Lets a Unity web build served from another address call this API. A browser asks first (CORS), and the
/// <c>traceparent</c> header has to be allowed by name or the call never leaves the page.
/// </summary>
internal static class WebClients
{
    public static void AddWebClients(this WebApplicationBuilder builder)
    {
        var origins = builder.Configuration.GetSection("WebClients:Origins").Get<string[]>() ?? [];
        builder.Services.AddCors(cors => cors.AddDefaultPolicy(policy => policy
            .WithOrigins(origins)
            .WithMethods(HttpMethods.Get, HttpMethods.Post)
            .WithHeaders(HeaderNames.TraceParent, HeaderNames.ContentType)));
    }
}
