using Simam.Otel;

namespace Simam.UnityOtel.Core.Tests;

public class ResourceTests
{
    [Fact]
    public void Default_resource_carries_only_service_and_sdk_identity()
    {
        // The privacy promise: anything about the device or the person must be added deliberately.
        var resource = OtelResource.Create("lantern-grove", "1.2.0");

        resource.Attributes.Select(a => a.Key).ShouldBe(
            ["service.name", "service.version", "service.instance.id", "telemetry.sdk.name", "telemetry.sdk.language", "telemetry.sdk.version"],
            ignoreOrder: true);
        resource.Attributes.Single(a => a.Key == "service.name").Value.AsString().ShouldBe("lantern-grove");
        resource.Attributes.Single(a => a.Key == "telemetry.sdk.name").Value.AsString().ShouldBe("simam.unity.otel");
    }

    [Fact]
    public void Instance_id_is_a_new_random_uuid_each_time()
    {
        var first = InstanceId();

        Guid.TryParse(first, out _).ShouldBeTrue();
        InstanceId().ShouldNotBe(first);

        static string InstanceId() => OtelResource.Create("lantern-grove", "1.2.0")
            .Attributes.Single(a => a.Key == "service.instance.id").Value.AsString();
    }

    [Fact]
    public void Service_name_is_required() =>
        Should.Throw<ArgumentException>(() => OtelResource.Create(" ", "1.2.0"));

    [Fact]
    public void Setting_an_attribute_again_replaces_it()
    {
        // OTLP requires attribute keys to be unique.
        var attributes = new AttributeSet();
        attributes.Set("scene", "Harbour");
        attributes.Set("scene", "Orchard");

        attributes.Single().Value.AsString().ShouldBe("Orchard");
    }
}
