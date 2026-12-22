namespace Simam.Otel
{
    /// <summary>
    /// Every attribute name the bridge sends, from the OpenTelemetry semantic conventions
    /// (https://opentelemetry.io/docs/specs/semconv/).
    /// </summary>
    public static class AttributeNames
    {
        public const string ServiceName = "service.name";
        public const string ServiceVersion = "service.version";
        public const string ServiceInstanceId = "service.instance.id";
        public const string TelemetrySdkName = "telemetry.sdk.name";
        public const string TelemetrySdkLanguage = "telemetry.sdk.language";
        public const string TelemetrySdkVersion = "telemetry.sdk.version";
    }
}
