using Simam.Otel;

namespace Simam.UnityOtel.Core.Tests;

public class OsInfoTests
{
    [Theory]
    [InlineData("Windows 11  (10.0.26200) 64bit", "windows", "Windows", "10.0.26200")]
    [InlineData("Android OS 14 / API-34 (UP1A.231005.007.A1/50623140046300150)", "linux", "Android", "14")]
    [InlineData("iPhone OS 17.4.1", "darwin", "iOS", "17.4.1")]
    [InlineData("iPadOS 18.0", "darwin", "iPadOS", "18.0")]
    [InlineData("Mac OS X 14.1.0", "darwin", "macOS", "14.1.0")]
    [InlineData("macOS 26.1", "darwin", "macOS", "26.1")]
    [InlineData("visionOS 2.0", "darwin", "visionOS", "2.0")]
    [InlineData("Linux 6.8.0-ada-desktop Ubuntu 24.04 64bit", "linux", "Linux", "6.8.0")]
    public void Reads_type_name_and_version_only(string unity, string type, string name, string version)
    {
        // The build number after an Android version is close to unique, and a Linux kernel can carry a name.
        var resource = SampleSpans.Resource();
        resource.SetOperatingSystem(unity);

        Os(resource).ShouldBe(new Dictionary<string, string>
        {
            ["os.type"] = type, ["os.name"] = name, ["os.version"] = version,
        }, ignoreOrder: true);
    }

    [Theory]
    [InlineData("Lantern OS 3 (ada)")]
    [InlineData("")]
    [InlineData(null)]
    public void Sends_nothing_about_a_system_it_does_not_know(string? unity)
    {
        var resource = SampleSpans.Resource();
        resource.SetOperatingSystem(unity);
        Os(resource).ShouldBeEmpty();
    }

    [Fact]
    public void Leaves_out_a_version_it_cannot_read()
    {
        var resource = SampleSpans.Resource();
        resource.SetOperatingSystem("Windows");
        Os(resource).Keys.ShouldBe(["os.type", "os.name"], ignoreOrder: true);
    }

    private static Dictionary<string, string> Os(OtelResource resource) => resource.Attributes
        .Where(a => a.Key.StartsWith("os.", StringComparison.Ordinal)).ToDictionary(a => a.Key, a => a.Value.AsString());
}
