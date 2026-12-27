# Troubleshooting

Each kind of problem is logged once, starting with `[Simam.Otel]`.

| What you see | What to do |
|---|---|
| "The collector isn't answering" | Check the address and that the collector is running. In a web build, see [Web builds](web.md): a browser hides a refused origin the same way |
| "The collector refused the telemetry (HTTP 401)" | The key is missing or old. For the Aspire dashboard, run `aspire secret get "AppHost:OtlpApiKey"` in the AppHost's folder and use the key it prints |
| "wouldn't take the telemetry (HTTP 500)", or 400 | If you use the Aspire dashboard, turn compression off |
| "Telemetry couldn't be sent" | Allow HTTP in **Player Settings > Allow downloads over HTTP**, or use https |
| "turned some telemetry down" | The collector took the request but rejected part of it, for the reason it gives |
| Nothing at all, and no warning | Check that `SimamOtel.IsRunning` is true and **Sampling Ratio** isn't 0, and that your spans are ended |
| The API's spans are in a separate trace | Send the request with `TracedWebRequest`. Check that the API reads `traceparent`: ASP.NET Core does |
| The last few spans are missing | Quitting sends what is left without waiting, so the app can close first. Call `SimamOtel.Flush()` a moment before you quit |
| Dropped frames look far too high in a web build | Browsers slow down pages in the background, and the missed refreshes are counted |

Set **Encoding** to JSON to read what is being sent in a proxy.

Built by Junaid Malik · Simam Digital
