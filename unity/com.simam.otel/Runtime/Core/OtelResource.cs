using System;

namespace Simam.Otel
{
    /// <summary>What is sending the telemetry. Says nothing about the device or the person using it.</summary>
    public sealed class OtelResource
    {
        /// <summary>Our own name: the conventions reserve "opentelemetry" for the official SDK.</summary>
        public const string SdkName = "simam.unity.otel";

        /// <summary>Keep in step with the version in package.json.</summary>
        public const string SdkVersion = "0.1.1";

        private OtelResource()
        {
        }

        public AttributeSet Attributes { get; } = new AttributeSet();

        /// <summary>A resource with a new random instance id, so runs can be told apart but not traced to a device.</summary>
        public static OtelResource Create(string serviceName, string serviceVersion)
        {
            if (string.IsNullOrWhiteSpace(serviceName))
            {
                throw new ArgumentException("A service name is required.", nameof(serviceName));
            }

            var resource = new OtelResource();
            resource.Attributes.Set(AttributeNames.ServiceName, serviceName);
            resource.Attributes.Set(AttributeNames.ServiceVersion, serviceVersion);
            resource.Attributes.Set(AttributeNames.ServiceInstanceId, Guid.NewGuid().ToString());
            resource.Attributes.Set(AttributeNames.TelemetrySdkName, SdkName);
            resource.Attributes.Set(AttributeNames.TelemetrySdkLanguage, "dotnet");
            resource.Attributes.Set(AttributeNames.TelemetrySdkVersion, SdkVersion);
            return resource;
        }

        /// <summary>
        /// Adds the operating system's type, name and version from Unity's <c>SystemInfo.operatingSystem</c>. Build
        /// numbers are left out, and nothing is added for a system it doesn't know.
        /// </summary>
        public void SetOperatingSystem(string description)
        {
            if (!OsInfo.TryParse(description, out var type, out var name, out var version)) return;
            Attributes.Set(AttributeNames.OsType, type);
            Attributes.Set(AttributeNames.OsName, name);
            if (version != null) Attributes.Set(AttributeNames.OsVersion, version);
        }
    }
}
