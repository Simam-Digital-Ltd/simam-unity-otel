namespace Simam.Otel
{
    /// <summary>
    /// Every metric the bridge sends. The OpenTelemetry conventions have none for frames, a game engine's memory or
    /// reconnects (checked 24 Dec 2026, client-side conventions included), so these are our own.
    /// </summary>
    public static class MetricNames
    {
        public const string FrameDuration = "simam.unity.frame.duration";
        public const string FramesDropped = "simam.unity.frame.dropped";
        public const string MemoryUsed = "simam.unity.memory.used";
        public const string MemoryReserved = "simam.unity.memory.reserved";
        public const string ManagedMemoryUsed = "simam.unity.memory.managed.used";
        public const string Reconnects = "simam.unity.connection.reconnects";
        public const string SpansDropped = "simam.unity.span.dropped";
    }
}
