# Changelog

## [0.1.0] - unreleased

- Package skeleton: manifest and empty assembly definitions.
- Exporter core: ids, `traceparent`, spans, resource, OTLP protobuf and JSON encoders, batch queue, retry policy.
- Unity hooks: `SimamOtel`, `SimamOtelSettings` and its inspector, `TracedWebRequest`, `TracedAddressables`, scene loads,
  markers, sampling, and an exporter driven by the player loop.
- Metrics: frame time, dropped frames, memory and reconnects. Operating system details on everything sent; device model
  and XR display are opt-in.
- Sample: Traced requests.
