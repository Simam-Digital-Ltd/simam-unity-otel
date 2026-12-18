// Simam Unity OTel - local orchestration (Aspire 17).
// `dotnet aspire run` starts the sample API with the Aspire dashboard. The Unity client sends its spans to the
// dashboard's OTLP/HTTP endpoint (launchSettings.json, port 18720) and calls the API with a `traceparent` header,
// so both sides land in one trace. Resource names are prefixed so this AppHost runs beside the others on this PC.

var builder = DistributedApplication.CreateBuilder(args);

builder.AddDotnetProject("uotel-api", "../Simam.UnityOtel.SampleApi/Simam.UnityOtel.SampleApi.csproj")
    .WithHttpHealthCheck("/health")
    .WithExternalHttpEndpoints();

builder.Build().Run();
