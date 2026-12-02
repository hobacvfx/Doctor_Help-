using System;
using System.Collections.Generic;
using UnityEngine;

namespace DoctorHelp
{

    [Serializable]
    public sealed class NpcDefinition
    {
        [SerializeField] private string id;
        [SerializeField] private GameObject prefab;
        [SerializeField] private string npcName;
        [SerializeField] private List<string> sicknessIds = new List<string>();
        [SerializeField] private NpcDialogueAsset dialogueAsset;
        [SerializeField, Range(1, 4)] private int difficulty = 1;
        [SerializeField, Range(1, DifficultyProfile.MaxNpcDifficulty),
         Tooltip("Office Diff 1–8. Diff 1/2 = 1 bệnh, 3/4 = 2, 5/6 = 3, 7/8 = 4; hai Diff cùng số bệnh chỉ khác thời gian kiên nhẫn.")]
        private int officeDifficulty = 1;

        // The prefab asset GUID is independent of its name and folder location.
        public string Id => id;
        public GameObject Prefab => prefab;
        public string NpcName => npcName;
        public IReadOnlyList<string> SicknessIds => sicknessIds.AsReadOnly();
        public NpcDialogueAsset Dialogue => dialogueAsset;
        public bool HasSickness => sicknessIds.Count > 0;
        public int DiseaseCount => sicknessIds.Count;
        // Office Diff 1–8 (spawn group + patience). A value that does not match the disease count falls back to the
        // longer-patience Diff of that count, so a record is never grouped with the wrong number of diseases.
        public int Difficulty
        {
            get
            {
                int count = sicknessIds.Count;
                if (count < 1) return 0;
                if (officeDifficulty >= 1 && officeDifficulty <= DifficultyProfile.MaxNpcDifficulty &&
                    DifficultyProfile.DiseasesFor(officeDifficulty) == count) return officeDifficulty;
                return Mathf.Clamp(2 * count - 1, 1, DifficultyProfile.MaxNpcDifficulty);
            }
        }
        internal int HauntingDifficulty => Mathf.Clamp(difficulty, 1, 4);
        internal bool RequiresPoliceReport => sicknessIds.Contains(NpcMedicalConditions.Vampire) ||
            sicknessIds.Contains(NpcMedicalConditions.Zombie);
        internal bool IsHauntedOnly => sicknessIds.Count == 1 && sicknessIds[0] == NpcMedicalConditions.Haunted;
        internal bool HasBrainRot => sicknessIds.Contains(NpcMedicalConditions.BrainRot);

        internal NpcDefinition ForConsultation(bool forceHaunted)
        {
            if (!forceHaunted || sicknessIds.Contains(NpcMedicalConditions.Haunted) ||
                sicknessIds.Count >= DifficultyProfile.MaxDifficulty) return this;
            var consultation = (NpcDefinition)MemberwiseClone();
            consultation.sicknessIds = new List<string>(sicknessIds) { NpcMedicalConditions.Haunted };
            return consultation;
        }
    }

    [CreateAssetMenu(fileName = "NpcProfile", menuName = "Doctor Help/Data/NPC Profile")]
    public sealed class NpcProfile : ScriptableObject
    {
        [SerializeField] private string npcFolder = "Assets/2D_Assets/NPC";
        [SerializeField] private AllSickness allSickness;
        [SerializeField, Range(0, 1)] private float secondSicknessChance = 0.3f;
        [SerializeField] private List<NpcDefinition> npcs = new List<NpcDefinition>();

        public string NpcFolder => npcFolder;
        public AllSickness AllSickness => allSickness;
        public float SecondSicknessChance => secondSicknessChance;
        public IReadOnlyList<NpcDefinition> Npcs => npcs.AsReadOnly();
        public NpcDefinition FindByPrefab(GameObject prefab) => prefab == null
            ? null : npcs.Find(npc => npc != null && npc.Prefab == prefab);
        public NpcDefinition Find(string id) => string.IsNullOrEmpty(id)
            ? null : npcs.Find(npc => npc != null && npc.Id == id);
    }
}





