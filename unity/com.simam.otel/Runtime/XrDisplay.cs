#if SIMAM_OTEL_XR
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

namespace Simam.Otel
{
    /// <summary>Finds the headset's display. Compiled when Unity's built-in XR module is in the project.</summary>
    internal static class XrDisplay
    {
        private static readonly List<XRDisplaySubsystem> Displays = new List<XRDisplaySubsystem>();

        public static bool TryGetRunning(out XRDisplaySubsystem display)
        {
            SubsystemManager.GetSubsystems(Displays);
            for (var i = 0; i < Displays.Count; i++)
            {
                if (!Displays[i].running) continue;
                display = Displays[i];
                return true;
            }

            display = null;
            return false;
        }
    }
}
#endif
