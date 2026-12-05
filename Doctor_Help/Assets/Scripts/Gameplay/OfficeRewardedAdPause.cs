using System;
using UnityEngine;
namespace DoctorHelp
{
    // A scoped pause for Office rewarded ads; unscaled patient/clinic timers obey it explicitly.
    internal sealed class OfficeRewardedAdPause : IDisposable
    {
        private static int count;
        private bool released;
        internal static bool Active => count > 0;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() => count = 0;
        internal OfficeRewardedAdPause() { count++; DeskActionButton.WorldBlockers++; }
        public void Dispose()
        {
            if (released) return;
            released = true;
            count = Math.Max(0, count - 1);
            DeskActionButton.WorldBlockers = Math.Max(0, DeskActionButton.WorldBlockers - 1);
        }
    }
}
