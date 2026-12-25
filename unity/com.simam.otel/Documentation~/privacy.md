# Privacy

By default nothing sent identifies the player or the device.

| Always sent | |
|---|---|
| Your service's name and version | From the settings, or the project's |
| A random id for this run | New every time telemetry starts, kept nowhere |
| Operating system type, name and version | Without the build number |
| Span names, timings and the attributes you add | Exactly as you write them |
| Web requests | Method, status, and the URL cut to scheme, host, port and path. Only http(s) URLs |

| Only if you turn it on | Setting |
|---|---|
| Scene names and Addressables keys | **Record Content Names** |
| Device model and the XR display in use | **Record Device Model** |

A device id is never sent, whatever the settings.

Three things are up to you:

- **Names and attributes** you pass in are sent as they are. Keep player names, emails and free text out of them.
- **URL paths** are recorded. If a path holds something personal, such as a user name, change the path; the URL template
  only names the span.
- **`traceparent`** goes to whichever server you call with `TracedWebRequest`. Use it for your own servers.

Your collector sees the player's IP address, as any server does.

Built by Junaid Malik · Simam Digital
