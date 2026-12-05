using System;
namespace DoctorHelp
{
    // One offer window per consultation. Ad loading/failure never restarts its countdown.
    internal sealed class PatienceAdOffer
    {
        internal const float WindowSeconds = 20f;
        internal const float BonusSeconds = 40f;
        internal bool Started { get; private set; }
        internal bool Consumed { get; private set; }
        internal bool Busy { get; private set; }
        internal float Remaining { get; private set; }
        internal bool Available => Started && !Consumed && !Busy && Remaining > 0f;
        internal void Tick(float patienceLeft, float delta)
        {
            if (Consumed || Busy) return;
            if (!Started)
            {
                if (patienceLeft <= 0 || patienceLeft > WindowSeconds) return;
                Started = true;
                Remaining = Math.Min(WindowSeconds, patienceLeft);
                return;
            }
            Remaining = Math.Max(0, Remaining - Math.Max(0, delta));
        }
        internal bool Begin()
        {
            if (!Available) return false;
            Busy = true; return true;
        }
        internal void Finish(bool earned) { if (!Busy) return; Busy = false; Consumed |= earned; }
        internal static string Countdown(float seconds)
        {
            int whole = (int)Math.Ceiling(Math.Max(0, seconds));
            return $"{whole / 60:00}:{whole % 60:00}";
        }
    }
}
