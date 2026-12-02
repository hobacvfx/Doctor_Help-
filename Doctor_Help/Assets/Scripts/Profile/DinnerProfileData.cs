using System;
using System.Collections.Generic;

namespace DoctorHelp
{
    public enum DinnerMember { Player = 0, Wife = 1 }

    [Serializable]
    public sealed class DinnerItemStock
    {
        public string itemId;
        public int quantity;
    }

    // Everything End day needs to settle day N after a restart. Built from the clinic session snapshot when Dinner
    // is entered; the treatment journal is memory-only, so it is not enough on its own.
    [Serializable]
    public sealed class PendingDaySettlement
    {
        public int day;
        public int correctPatients;
        public int incorrectPatients;
        public int totalEarn;
        public int totalLoss;
        public int netGold;
        public bool hasDailyRating;
        public float dailyRating;
        public bool hadConsultations;
        public int patientsExamined;
        // netGold (and Walter earnings) were added to the balance at Dinner entry, right after the report
        // (2026-12-01): End day must not add them again.
        public bool goldCredited;

        public float? DailyRating => hasDailyRating ? dailyRating : (float?)null;

        public static PendingDaySettlement From(DayTreatmentResult result) => new PendingDaySettlement
        {
            day = result.Day,
            correctPatients = result.CorrectPatients,
            incorrectPatients = result.IncorrectPatients,
            totalEarn = result.TotalEarn,
            totalLoss = result.TotalLoss,
            netGold = result.NetGold,
            hasDailyRating = result.DailyRating.HasValue,
            dailyRating = result.DailyRating ?? 0f,
            hadConsultations = result.HasCompletedConsultations,
            patientsExamined = result.CorrectPatients + result.IncorrectPatients
        };

        internal PendingDaySettlement Copy() => (PendingDaySettlement)MemberwiseClone();

        internal bool IsValid(int currentDay) =>
            day == currentDay && correctPatients >= 0 && incorrectPatients >= 0 && totalEarn >= 0 && totalLoss >= 0 &&
            patientsExamined >= 0 && (long)totalEarn - totalLoss == netGold &&
            (!hasDailyRating || (dailyRating >= 1f && PlayerProfileData.IsRatingValid(dailyRating)));
    }

    // The evening of day N between the report and End day. day == 0 means no Dinner is in progress.
    [Serializable]
    public sealed class DinnerEvening
    {
        public int day;
        // Food eaten this evening (empty = that person's single meal is still available).
        public string playerFoodId = "";
        public string wifeFoodId = "";
        // Reserved from the pantry, refundable until End day. Legacy food IDs above were already consumed.
        public string playerPreparedFoodId = "", wifePreparedFoodId = "";
        // Last medicine used: presentation only; its Health gain was already applied on drop.
        public string playerMedicineId = "", wifeMedicineId = "";
        public PendingDaySettlement settlement;

        internal bool IsActive => day != 0;

        internal string FoodId(DinnerMember member) => member == DinnerMember.Player ? playerFoodId : wifeFoodId;
        internal string PreparedFoodId(DinnerMember member) => member == DinnerMember.Player ? playerPreparedFoodId : wifePreparedFoodId;
        internal string MedicineId(DinnerMember member) => member == DinnerMember.Player ? playerMedicineId : wifeMedicineId;
        internal void SetPreparedFood(DinnerMember member, string id)
        { if (member == DinnerMember.Player) playerPreparedFoodId = id; else wifePreparedFoodId = id; }
        internal void SetMedicine(DinnerMember member, string id)
        { if (member == DinnerMember.Player) playerMedicineId = id; else wifeMedicineId = id; }
        internal void SetFood(DinnerMember member, string id)
        {
            if (member == DinnerMember.Player) playerFoodId = id; else wifeFoodId = id;
        }

        internal DinnerEvening Copy() => new DinnerEvening
        {
            day = day, playerFoodId = playerFoodId ?? "", wifeFoodId = wifeFoodId ?? "", settlement = settlement?.Copy(),
            playerPreparedFoodId = playerPreparedFoodId ?? "", wifePreparedFoodId = wifePreparedFoodId ?? "",
            playerMedicineId = playerMedicineId ?? "", wifeMedicineId = wifeMedicineId ?? ""
        };

        internal bool IsValid(int currentDay)
        {
            if (day == 0) return string.IsNullOrEmpty(playerFoodId) && string.IsNullOrEmpty(wifeFoodId) &&
                string.IsNullOrEmpty(playerPreparedFoodId) && string.IsNullOrEmpty(wifePreparedFoodId) &&
                string.IsNullOrEmpty(playerMedicineId) && string.IsNullOrEmpty(wifeMedicineId) &&
                (settlement == null || settlement.day == 0);
            return day == currentDay && settlement != null && settlement.IsValid(currentDay);
        }
    }
}
