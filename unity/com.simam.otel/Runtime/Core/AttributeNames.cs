namespace Simam.Otel
{
    /// <summary>
    /// Every attribute name the bridge sends, from the OpenTelemetry semantic conventions
    /// (https://opentelemetry.io/docs/specs/semconv/). Names starting <c>simam.unity</c> are our own: the conventions
    /// have none for scenes or assets.
    /// </summary>
    public static class AttributeNames
    {
        public const string ServiceName = "service.name";
        public const string ServiceVersion = "service.version";
        public const string ServiceInstanceId = "service.instance.id";
        public const string TelemetrySdkName = "telemetry.sdk.name";
        public const string TelemetrySdkLanguage = "telemetry.sdk.language";
        public const string TelemetrySdkVersion = "telemetry.sdk.version";

        public const string OsType = "os.type";
        public const string OsName = "os.name";
        public const string OsVersion = "os.version";

        /// <summary>Opt-in: only sent when <c>RecordDeviceModel</c> is on. <c>device.id</c> is never sent.</summary>
        public const string DeviceModel = "device.model.identifier";

        /// <summary>Opt-in: only sent when <c>RecordDeviceModel</c> is on.</summary>
        public const string XrDisplay = "simam.unity.xr.display";

        public const string HttpRequestMethod = "http.request.method";
        public const string HttpRequestMethodOriginal = "http.request.method_original";
        public const string HttpResponseStatusCode = "http.response.status_code";
        public const string UrlFull = "url.full";
        public const string UrlTemplate = "url.template";
        public const string ServerAddress = "server.address";
        public const string ServerPort = "server.port";
        public const string ErrorType = "error.type";

        public const string SceneBuildIndex = "simam.unity.scene.build_index";
        public const string SceneLoadMode = "simam.unity.scene.load_mode";

        /// <summary>Content, so only sent when <c>RecordContentNames</c> is on.</summary>
        public const string SceneName = "simam.unity.scene.name";

        /// <summary>Content, so only sent when <c>RecordContentNames</c> is on.</summary>
        public const string AssetKey = "simam.unity.asset.key";
    }
}
