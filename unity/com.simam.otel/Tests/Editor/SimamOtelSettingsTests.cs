using NUnit.Framework;
using UnityEngine;

namespace Simam.Otel.Editor.Tests
{
    public class SimamOtelSettingsTests
    {
        private SimamOtelSettings settings;

        [SetUp]
        public void SetUp() => settings = ScriptableObject.CreateInstance<SimamOtelSettings>();

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(settings);

        [Test]
        public void Every_opt_in_is_off_by_default()
        {
            Assert.That(settings.RecordContentNames, Is.False);
            Assert.That(settings.RecordDeviceModel, Is.False);
            Assert.That(settings.Headers, Is.Empty);
        }

        [Test]
        public void Defaults_suit_the_sample_dashboard()
        {
            Assert.That(settings.Endpoint, Is.EqualTo("http://localhost:18720"));
            Assert.That(settings.SamplingRatio, Is.EqualTo(1));
            Assert.That(settings.Encoding, Is.EqualTo(OtlpEncoding.Protobuf));
        }

        [Test]
        public void Setting_a_header_twice_replaces_it()
        {
            settings.SetHeader("X-Key", "one");
            settings.SetHeader("x-key", "two");
            Assert.That(settings.Headers, Has.Count.EqualTo(1));
            Assert.That(settings.Headers[0].Value, Is.EqualTo("two"));
        }

        [Test]
        public void The_inspector_explains_a_bad_endpoint()
        {
            Assert.That(SimamOtelSettingsEditor.EndpointProblem("http://localhost:18720"), Is.Null);
            Assert.That(SimamOtelSettingsEditor.EndpointProblem("localhost"), Does.Contain("http"));
        }

        [Test]
        public void Refuses_to_start_outside_play_mode() =>
            Assert.Throws<System.InvalidOperationException>(() => SimamOtel.Start(settings));

        [Test]
        public void The_sdk_version_matches_the_package()
        {
            var package = UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(SimamOtel).Assembly);
            Assert.That(OtelResource.SdkVersion, Is.EqualTo(package.version));
        }
    }
}
