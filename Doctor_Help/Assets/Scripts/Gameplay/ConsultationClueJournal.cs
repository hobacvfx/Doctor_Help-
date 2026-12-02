using System;
using System.Collections.Generic;

namespace DoctorHelp
{
    // Ephemeral per-consultation evidence; never serialized into the player profile.
    // A clue is detected (pending) while its copy flies to the Doctor Book, and only becomes
    // collected when that flight actually arrives. Both states belong to one ConsultationId.
    public sealed class ConsultationClueJournal
    {
        private readonly HashSet<string> found = new HashSet<string>(StringComparer.Ordinal);
        private readonly HashSet<string> pending = new HashSet<string>(StringComparer.Ordinal);
        private readonly List<string> order = new List<string>();
        public string ConsultationId { get; private set; }
        public bool Unread { get; private set; }
        public int Count => found.Count;
        // Collected symptom IDs in the order their flights arrived (stable for the consultation).
        public IReadOnlyList<string> Collected => order;
        public bool Contains(string id) => id != null && found.Contains(id);
        public bool IsPending(string id) => id != null && pending.Contains(id);
        // Detected already: collected or still flying. Observation must not start another flight.
        public bool IsKnown(string id) => Contains(id) || IsPending(id);
        public bool Begin(string consultationId)
        {
            if (ConsultationId == consultationId) return false;
            ConsultationId = consultationId; found.Clear(); pending.Clear(); order.Clear(); Unread = false; return true;
        }
        // Detection: reserves the clue for its flight. False for another consultation or a known clue.
        public bool BeginPending(string consultationId, string symptomId)
        {
            if (!Matches(consultationId) || string.IsNullOrEmpty(symptomId) || IsKnown(symptomId)) return false;
            pending.Add(symptomId); return true;
        }
        // Arrival: the pending clue becomes collected. A flight of an older consultation never commits.
        public bool Commit(string consultationId, string symptomId)
        {
            if (!Matches(consultationId) || symptomId == null || !pending.Remove(symptomId) || !found.Add(symptomId)) return false;
            order.Add(symptomId); Unread = true; return true;
        }
        // Flight destroyed before arriving (scene change, disabled feedback): forget the reservation.
        public bool Cancel(string consultationId, string symptomId) => Matches(consultationId) && symptomId != null && pending.Remove(symptomId);
        // Detect and collect at once (no flight can be shown).
        public bool Discover(string consultationId, string symptomId) => BeginPending(consultationId, symptomId) && Commit(consultationId, symptomId);
        public void Acknowledge() => Unread = false;
        private bool Matches(string consultationId) => !string.IsNullOrEmpty(consultationId) && consultationId == ConsultationId;
    }

    public sealed class ContinuousClueHold
    {
        public float Seconds { get; private set; }
        public bool Advance(bool eligible, float delta, float required)
        {
            if (!eligible) { Reset(); return false; }
            Seconds += Math.Max(0, delta);
            return Seconds + .00001f >= required;
        }
        public void Reset() => Seconds = 0;
    }
}
