# Official OTLP definitions (test-only)

`opentelemetry/` is copied unchanged from
[open-telemetry/opentelemetry-proto](https://github.com/open-telemetry/opentelemetry-proto) v1.12.0, Apache License 2.0
(see `LICENSE`). `../Generated` is the C# that `protoc` 35.1 makes from it. The tests use it to decode what our
hand-written encoder produces.

To regenerate, run this from the `Protos` folder with `protoc`:

```
protoc -I. --csharp_out=../Generated --csharp_opt=base_namespace=OpenTelemetry.Proto,internal_access opentelemetry/proto/common/v1/common.proto opentelemetry/proto/resource/v1/resource.proto opentelemetry/proto/trace/v1/trace.proto opentelemetry/proto/collector/trace/v1/trace_service.proto opentelemetry/proto/metrics/v1/metrics.proto opentelemetry/proto/collector/metrics/v1/metrics_service.proto
```
