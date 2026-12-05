using System;
#if UNITY_EDITOR
// Editor validation exercises profile transactions without making gameplay internals public.
[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("Assembly-CSharp-Editor")]
#endif
namespace DoctorHelp
{
    // Stable identifiers from the main quest design sheet.
    internal enum MainObjective { Q001 = 0, Q002 = 1, Q003 = 2, Q004 = 3, Completed = 4 }
    internal static class MainObjectives
    {
        internal const int Reward = 50, GoldTarget = 200, ElectricityTarget = 100;
        internal static int Target(MainObjective quest) => quest == MainObjective.Q002 ? GoldTarget :
            quest == MainObjective.Q003 ? ElectricityTarget : 0;
        internal static void Advance(PlayerProfileData profile, int ownedReceptionistLevel)
        {
            if (profile.mainObjective == MainObjective.Q004 && ownedReceptionistLevel >= 2)
                profile.mainObjectiveReady = true;
        }
        internal static void WorkClicked(PlayerProfileData profile)
        {
            if (profile.mainObjective == MainObjective.Q001) profile.mainObjectiveReady = true;
        }
        internal static void RecordEarnings(PlayerProfileData profile, CurrencyKind kind, int amount)
        {
            if (amount <= 0 || profile.mainObjectiveReady) return;
            if ((profile.mainObjective != MainObjective.Q002 || kind != CurrencyKind.Gold) &&
                (profile.mainObjective != MainObjective.Q003 || kind != CurrencyKind.Electricity)) return;
            int target = Target(profile.mainObjective);
            profile.mainObjectiveEarned = (int)Math.Min(target, (long)profile.mainObjectiveEarned + amount);
            if (profile.mainObjectiveEarned >= target) profile.mainObjectiveReady = true;
        }
        internal static bool Claim(PlayerProfileData profile, int ownedReceptionistLevel)
        {
            if (!profile.mainObjectiveReady || profile.mainObjective == MainObjective.Completed ||
                profile.money > int.MaxValue - Reward) return false;
            // Credit before opening the next counter: Q001's reward is not Q002's earnings.
            profile.money += Reward;
            profile.walterQuest.RecordEarnings(Reward);
            profile.mainObjective = (MainObjective)((int)profile.mainObjective + 1);
            profile.mainObjectiveEarned = 0;
            profile.mainObjectiveReady = false;
            Advance(profile, ownedReceptionistLevel);
            return true;
        }
    }
}
