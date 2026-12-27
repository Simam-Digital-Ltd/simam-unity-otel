# Traced requests

One script that calls an API twice inside one trace. The API is the sample in this repository's `dotnet` folder:
"Lantern Grove", an invented XR training app.

1. In this repository's `dotnet` folder, run `dotnet tool restore`, then `dotnet aspire run`. Leave it running.
2. In a second terminal, in the same folder, print the dashboard's key. Aspire makes the key on the first run and keeps it on
   your PC, outside the repository:

   ```powershell
   dotnet aspire secret get "AppHost:OtlpApiKey"
   ```

3. In Unity, choose **Assets > Create > Simam > OpenTelemetry Settings**. Add a header called `x-otlp-api-key` with
   the key from step 2.
4. Add **Traced Requests** to any object, give it the settings and press Play.
5. Open **Traces** in the Aspire dashboard. "open level" holds both requests, and each holds the API's own span.

The key in that settings asset is only for your own dashboard. Don't commit the asset, and don't ship it: anyone who has
a build can read it. For a real collector, call `settings.SetHeader` while the app runs.

The script needs Unity's built-in **JSON Serialize** module, which is on in new projects.

Built by Junaid Malik · Simam Digital
