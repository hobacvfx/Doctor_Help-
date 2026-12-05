using System.Linq;
using NUnit.Framework;
using UnityEditor;

namespace DoctorHelp.Tests
{
    // Day report (2026-12-03): the medicine card total is the gold paid at Give for every patient (correct, wrong or
    // dead); TOTAL EARN shown (ReportedEarn) subtracts it, the gold credited (NetGold) does not. No save is touched.
    public sealed class DayReportMedicineTests
    {
        private static AllSickness Medical() =>
            AssetDatabase.LoadAssetAtPath<AllSickness>("Assets/Data/Medical/AllSickness.asset");

        private static TreatmentJournal.Entry Give(string consultation, SicknessDefinition sickness, params PillDefinition[] pills)
        {
            var entry = new TreatmentJournal.Entry { consultationId = consultation, npcId = "npc-" + consultation,
                npcName = consultation, decisionKind = TreatmentDecisionKind.GiveMedicine, patienceStars = 5 };
            entry.sicknesses.Add(new TreatmentJournal.Item { id = sickness.Id, name = sickness.DisplayName });
            foreach (var pill in pills)
                entry.medicines.Add(new TreatmentJournal.Item { id = pill.Id, name = pill.DisplayName, price = pill.Price });
            return entry;
        }

        [Test]
        public void MedicineTotalAndWrongMedicineFine()
        {
            var medical = Medical();
            Assert.NotNull(medical);
            var pills = medical.PillProfile;
            var sickness = medical.Sicknesses.First(x => x != null && x.Treatment == SicknessTreatment.RequiredPills &&
                x.PillIds.Count == 1);
            var right = pills.Find(sickness.PillIds[0]);
            var wrong = pills.Pills.First(x => x != null && x.Id != right.Id);
            var day = new TreatmentJournal.Day { day = 3 };
            day.treatments.Add(Give("cured", sickness, right));
            day.treatments.Add(Give("dead", sickness, wrong));

            var result = TreatmentEvaluator.Evaluate(3, day, medical, goldBefore: 100);

            var cured = result.Patients.First(x => x.NpcName == "cured");
            var dead = result.Patients.First(x => x.NpcName == "dead");
            Assert.IsTrue(dead.DiedFromMedicine);
            Assert.AreEqual(-DayTreatmentResult.WrongMedicineFineGold, dead.GoldDelta, "Wrong medicine is fined.");
            Assert.AreEqual(right.Price, cured.MedicineCost);
            Assert.AreEqual(wrong.Price, dead.MedicineCost);
            Assert.AreEqual(right.Price + wrong.Price, result.TotalMedicineCost);
            Assert.AreEqual(DayTreatmentResult.WrongMedicineFineGold, result.TotalLoss);
            Assert.AreEqual(cured.GoldDelta - DayTreatmentResult.WrongMedicineFineGold, result.NetGold,
                "Gold credited at Dinner: earnings minus fines (medicine was already paid at Give).");
            Assert.AreEqual(100 + result.NetGold, result.GoldAfter, "The report balance ends on the real gold.");
            Assert.AreEqual(result.NetGold - right.Price - wrong.Price, result.ReportedEarn,
                "TOTAL EARN shown: earnings minus fines minus medicine.");
        }

        [Test]
        public void NoMedicineGivenMeansZeroTotal()
        {
            var day = new TreatmentJournal.Day { day = 2 };
            day.treatments.Add(new TreatmentJournal.Entry { consultationId = "left", npcId = "npc", npcName = "left",
                decisionKind = TreatmentDecisionKind.LostPatience });
            day.treatments[0].sicknesses.Add(new TreatmentJournal.Item
                { id = Medical().Sicknesses.First(x => x != null && x.Treatment == SicknessTreatment.RequiredPills).Id });
            Assert.AreEqual(0, TreatmentEvaluator.Evaluate(2, day, Medical()).TotalMedicineCost);
        }
    }
}
