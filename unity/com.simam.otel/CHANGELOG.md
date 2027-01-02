# Changelog

## [0.1.1] - 2027-01-02

### Fixed

- The sample's README and the docs now give steps for the Aspire dashboard's key that work with Aspire 17.

## [0.1.0] - 2026-12-25

First version.

### Added

- Spans for scene loads, web requests, Addressables loads and your own code, joined to your API's spans by `traceparent`.
- Metrics for frame time, dropped frames, memory, reconnects and spans lost.
- OTLP over HTTP as protobuf or JSON, with optional gzip.
- Spans wait in memory while the collector can't be reached, up to a limit.
- Private by default: scene names, asset keys and the device model are opt-in, and a device id is never sent.
- The "Traced requests" sample.

### Not tried yet

- A headset, IL2CPP outside the web, and editors older than 6000.4.
