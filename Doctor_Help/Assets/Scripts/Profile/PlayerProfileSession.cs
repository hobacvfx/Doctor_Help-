using System;
using System.Collections.Generic;

namespace DoctorHelp
{
    // PlayerProfileService autosaves WorkingProfile outside the Office working day.
    // An opened working day stays memory-only until BeginDinner checkpoints the evening of the same day (day N,
    // nothing settled). Only EndDinnerDay settles day N and creates the checkpoint of day N+1 (2026-12-01).
    public sealed class PlayerProfileSession
    {
        public PlayerProfileData WorkingProfile { get; private set; }
        private readonly Action<PlayerProfileData> persist;
        private readonly Action<PlayerProfileData> updateObjectives;

        public PlayerProfileSession(PlayerProfileData checkpoint, Action<PlayerProfileData> persist)
            : this(checkpoint, persist, null) { }

        internal PlayerProfileSession(PlayerProfileData checkpoint, Action<PlayerProfileData> persist,
            Action<PlayerProfileData> updateObjectives)
        {
            if (checkpoint == null || !checkpoint.IsValid())
                throw new ArgumentException("Invalid checkpoint.", nameof(checkpoint));
            this.persist = persist ?? throw new ArgumentNullException(nameof(persist));
            this.updateObjectives = updateObjectives;
            WorkingProfile = checkpoint.Copy();
            updateObjectives?.Invoke(WorkingProfile);
        }

        // Dinner entry checkpoint: the profile as the clinic session left it, still day N, plus everything End day
        // needs to settle it later. No end-of-day rule runs here. Already in this evening: nothing to do.
        public void BeginDinner(PendingDaySettlement settlement)
        {
            var current = WorkingProfile;
            if (current.dinner.IsActive)
            {
                if (current.dinner.day == current.currentDay) return;
                throw new InvalidOperationException("A Dinner from another day is still pending.");
            }
            if (settlement == null || !settlement.IsValid(current.currentDay))
                throw new ArgumentException("The day result does not belong to the current day.", nameof(settlement));
            var candidate = current.Copy();
            var pending = settlement.Copy();
            // The day's earnings are spendable at Dinner: credited now, in the same save as the evening, so a
            // restart can neither lose them nor pay them twice.
            candidate.money = checked(candidate.money + pending.netGold);
            candidate.walterQuest.RecordEarnings(pending.totalEarn);
            MainObjectives.RecordEarnings(candidate, CurrencyKind.Gold, pending.totalEarn);
            pending.goldCredited = true;
            candidate.dinner = new DinnerEvening { day = candidate.currentDay, settlement = pending };
            updateObjectives?.Invoke(candidate);
            persist(candidate.Copy()); // Failure keeps the working day in memory for a retry.
            WorkingProfile = candidate;
        }

        // End day in Dinner: the only point where day N officially ends. The candidate starts from the profile as it
        // is now (after Dinner purchases/meals), applies day N's cached settlement once, moves to N+1 and applies the
        // start-of-day Hunger/Health loss. One synchronous save; on failure nothing changes and the same candidate is
        // rebuilt on retry. Throws when no evening is pending, so a second call can never settle twice.
        // illnessRoll(member) → 0..1; default is repeatable per profile/day/person, so a retried End day after a
        // failed save rolls the same result.
        public void EndDinnerDay(DinnerCatalog catalog, float requiredStreakDays, int electricityUsed, int electricityProduced,
            Func<DinnerMember, float> illnessRoll = null)
        {
            if (catalog == null) throw new ArgumentNullException(nameof(catalog));
            var current = WorkingProfile;
            var evening = current.dinner;
            if (!evening.IsActive || evening.day != current.currentDay || evening.settlement == null)
                throw new InvalidOperationException("No Dinner is waiting for End day.");
            var settlement = evening.settlement;
            var nextDay = current.Copy();
            // Food was only reserved on the plates. Apply it to the candidate so a failed save cannot feed twice.
            foreach (DinnerMember member in new[] { DinnerMember.Player, DinnerMember.Wife })
            {
                string id = evening.PreparedFoodId(member);
                if (nextDay.IsDead(member)) continue;
                if (string.IsNullOrEmpty(id)) continue;
                var food = catalog.Find(id);
                if (food == null || food.Kind != DinnerSupplyKind.Food)
                    throw new InvalidOperationException("A prepared Dinner food is missing from the catalog.");
                nextDay.SetHunger(member, nextDay.Hunger(member) + food.HungerGain);
                nextDay.SetHealth(member, nextDay.Health(member) + food.HealthGain);
            }
            int elapsedDays = nextDay.currentDay; // Calendar days completed before the new day: day 1 → 2 uses 1.
            bool credited = settlement.goldCredited; // Gold was paid at Dinner entry; only older evenings pay here.
            ApplyDayEnd(nextDay, settlement.incorrectPatients, credited ? 0 : settlement.netGold, settlement.DailyRating,
                settlement.hadConsultations, requiredStreakDays, credited ? 0 : settlement.totalEarn, settlement.patientsExamined,
                electricityUsed, electricityProduced);
            float hunger = catalog.HungerDecay(elapsedDays);
            illnessRoll ??= member => IllnessRoll(current.illnessSeed, current.currentDay, member);
            foreach (DinnerMember member in new[] { DinnerMember.Player, DinnerMember.Wife })
            {
                if (nextDay.IsDead(member)) continue;
                nextDay.SetHunger(member, nextDay.Hunger(member) - hunger);
                ApplyIllness(nextDay, member, elapsedDays, catalog, illnessRoll);
                nextDay.AdvanceFamilySurvival(member);
            }
            nextDay.dinner = new DinnerEvening(); // Meals reset with the new day.
            updateObjectives?.Invoke(nextDay);
            persist(nextDay.Copy());
            WorkingProfile = nextDay;
        }

        // Start of the new day for one person (2026-12-01). Healthy people lose no Health; they may fall ill (chance
        // grows with the days played, capped; no roll while already ill). Falling ill or staying ill costs Health this
        // morning. An ill person whose Health ended the previous day full counts one more full day in a row (a day
        // that did not end full resets the count); reaching the recovery count cures them before any loss.
        private static void ApplyIllness(PlayerProfileData day, DinnerMember member, int elapsedDays, DinnerCatalog catalog,
            Func<DinnerMember, float> roll)
        {
            float health = day.Health(member);
            if (day.IsIll(member))
            {
                int fullDays = health >= DinnerRules.StatMax - 1e-4f ? day.FullHealthDays(member) + 1 : 0;
                if (fullDays >= catalog.RecoveryFullHealthDays) { day.SetIllness(member, false, 0); return; }
                day.SetIllness(member, true, fullDays);
            }
            else
            {
                if (!(roll(member) < catalog.IllnessChance(elapsedDays))) return;
                day.SetIllness(member, true, 0);
            }
            day.SetHealth(member, health - catalog.IllnessLoss(elapsedDays));
        }

        internal static float IllnessRoll(int seed, int day, DinnerMember member)
        {
            unchecked
            {
                int hash = seed;
                hash = hash * 486187739 + day;
                hash = hash * 486187739 + (int)member + 1;
                return (float)new Random(hash).NextDouble();
            }
        }

        // The end-of-day rules formerly run by CompleteDay (rating, gold, Walter, day/playtime, dirt, electricity,
        // difficulty, clinic dirt expiry, ghosts/deaths, street rocks). Mutates the given candidate only.
        private static void ApplyDayEnd(PlayerProfileData nextDay, int incorrectPatients, int goldDelta, float? dailyRating,
            bool hadConsultations, float requiredStreakDays, int goldEarned, int patientsExamined, int electricityUsed,
            int electricityProduced)
        {
            if (incorrectPatients < 0) throw new ArgumentOutOfRangeException(nameof(incorrectPatients));
            if (patientsExamined < 0) throw new ArgumentOutOfRangeException(nameof(patientsExamined));
            if (electricityUsed < 0) throw new ArgumentOutOfRangeException(nameof(electricityUsed));
            if (electricityProduced < 0) throw new ArgumentOutOfRangeException(nameof(electricityProduced));
            if (dailyRating is float value)
            {
                if (value < 1f || !PlayerProfileData.IsRatingValid(value))
                    throw new ArgumentOutOfRangeException(nameof(dailyRating));
                nextDay.dayRatings.Add(new ClinicDayRating { day = nextDay.currentDay, rating = value });
                // Plain average of the rated days, no buffer days (2026-12-01): bad days pull the rating down at once.
                double total = 0d;
                foreach (var entry in nextDay.dayRatings) total += entry.rating;
                nextDay.rating = (float)(total / nextDay.dayRatings.Count);
            }
            // Net gold of the day (0 here when it was already credited at Dinner entry); Dinner purchases are kept.
            nextDay.money = checked(nextDay.money + goldDelta);
            nextDay.walterQuest.RecordEarnings(goldEarned);
            MainObjectives.RecordEarnings(nextDay, CurrencyKind.Gold, goldEarned);
            MainObjectives.RecordEarnings(nextDay, CurrencyKind.Electricity, electricityProduced);
            nextDay.walterQuest.CloseDay(nextDay.currentDay);
            nextDay.currentDay = checked(nextDay.currentDay + 1);
            nextDay.playSeconds = 0d;
            // Every examined patient leaves the doctor half a point dirtier for the next day.
            nextDay.dirt = Math.Min(PlayerProfileData.MaxDirt,
                nextDay.dirt + patientsExamined * PlayerProfileData.DirtPerPatient);
            // Add generation BEFORE paying consumption; clamp only the final balance, so power can run out.
            long electricityBalance = (long)nextDay.electricity + electricityProduced - electricityUsed;
            nextDay.electricity = (int)Math.Min(int.MaxValue, Math.Max(0L, electricityBalance));
            DifficultyProfile.Advance(nextDay, incorrectPatients, hadConsultations, requiredStreakDays);
            nextDay.clinicDirtDays.RemoveAll(entry => entry.IsExpiredOn(nextDay.currentDay));
            nextDay.ghostNumber = checked(nextDay.ghostNumber + incorrectPatients);
            // Day results already use one Ghost for each failed consultation.
            nextDay.patientsKilled = checked(nextDay.patientsKilled + incorrectPatients);
            UpdateStreetRockThrowing(nextDay, incorrectPatients);
        }

        // Grants the catalog's starter supplies once per profile (new game or a save from before Dinner).
        internal bool GrantDinnerStarter(DinnerCatalog catalog)
        {
            if (catalog == null || WorkingProfile.dinnerStarterGranted) return false;
            foreach (var supply in catalog.Supplies)
                if (supply != null && supply.IsConfigured && supply.InitialQuantity > 0)
                    AddDinnerItem(WorkingProfile, supply.Id, supply.InitialQuantity);
            WorkingProfile.dinnerStarterGranted = true;
            return true;
        }

        // Food is reserved until End day; medicine is used immediately and remembered for its slot icon.
        internal bool TryConsumeDinnerSupply(DinnerMember member, DinnerSupplyDefinition supply, float medicineBelowHealth,
            out string error)
        {
            error = null;
            var profile = WorkingProfile;
            if (!profile.dinner.IsActive || profile.dinner.day != profile.currentDay)
            { error = "Supper is over."; return false; }
            if (supply == null || !supply.IsConfigured) { error = "This item is unavailable."; return false; }
            if (profile.IsDead(member)) { error = "A ghost needs resurrection, not supplies."; return false; }
            if (supply.Kind == DinnerSupplyKind.Food) return TryPrepareDinnerFood(member, supply, out error);
            var stock = profile.dinnerItems.Find(entry => entry.itemId == supply.Id);
            if (stock == null || stock.quantity < 1) { error = "None left."; return false; }
            // Ill people can take medicine up to full Health (full days cure them).
            bool needs = profile.Health(member) < medicineBelowHealth ||
                (profile.IsIll(member) && profile.Health(member) < DinnerRules.StatMax - 1e-4f);
            if (!needs) { error = "Already healthy."; return false; }
            profile.SetHealth(member, profile.Health(member) + supply.HealthGain);
            profile.SetHunger(member, profile.Hunger(member) + supply.HungerGain);
            profile.dinner.SetMedicine(member, supply.Id);
            if (--stock.quantity == 0) profile.dinnerItems.Remove(stock);
            return true;
        }

        // One refundable food reservation per person; reserved stock is unavailable to the other plate.
        internal bool TryPrepareDinnerFood(DinnerMember member, DinnerSupplyDefinition food, out string error)
        {
            error = null;
            var profile = WorkingProfile;
            if (!profile.dinner.IsActive || profile.dinner.day != profile.currentDay)
            { error = "Supper is over."; return false; }
            if (food == null || !food.IsConfigured || food.Kind != DinnerSupplyKind.Food)
            { error = "Only food goes on the plate."; return false; }
            if (profile.IsDead(member)) { error = "A ghost needs resurrection, not food."; return false; }
            if (!string.IsNullOrEmpty(profile.dinner.FoodId(member)))
            { error = "Already had supper."; return false; } // Preserve already-consumed meals from older saves.
            if (!string.IsNullOrEmpty(profile.dinner.PreparedFoodId(member)))
            { error = "Return the food to your pantry first."; return false; }
            var stock = profile.dinnerItems.Find(item => item.itemId == food.Id);
            if (stock == null || stock.quantity < 1) { error = "None left."; return false; }
            profile.dinner.SetPreparedFood(member, food.Id);
            if (--stock.quantity == 0) profile.dinnerItems.Remove(stock);
            return true;
        }

        internal bool TryReturnDinnerFood(DinnerMember member, out string error)
        {
            error = null;
            var profile = WorkingProfile;
            string id = profile.dinner.PreparedFoodId(member);
            if (!profile.dinner.IsActive || profile.dinner.day != profile.currentDay || string.IsNullOrEmpty(id))
            { error = "There is no prepared food to return."; return false; }
            if (profile.DinnerQuantity(id) == int.MaxValue) { error = "Your pantry is full for this item."; return false; }
            AddDinnerItem(profile, id, 1);
            profile.dinner.SetPreparedFood(member, "");
            return true;
        }

        // Dinner shop: full price in gold, no debt.
        internal bool TryBuyDinnerSupply(DinnerSupplyDefinition supply, int price, out string error)
        {
            error = null;
            if (supply == null || !supply.IsConfigured) { error = "This item is unavailable."; return false; }
            if (WorkingProfile.DinnerQuantity(supply.Id) == int.MaxValue) { error = "Your pantry is full for this item."; return false; }
            if (price < 0 || WorkingProfile.money < price) { error = "Not enough gold."; return false; }
            WorkingProfile.money -= price;
            AddDinnerItem(WorkingProfile, supply.Id, 1);
            return true;
        }

        private static void AddDinnerItem(PlayerProfileData profile, string id, int amount)
        {
            var stock = profile.dinnerItems.Find(entry => entry.itemId == id);
            if (stock == null) profile.dinnerItems.Add(new DinnerItemStock { itemId = id, quantity = amount });
            else stock.quantity = checked(stock.quantity + amount);
        }

        private static void UpdateStreetRockThrowing(PlayerProfileData nextDay, int deathsToday)
        {
            if (!nextDay.IsStreetRockThrowingActive)
            {
                int remaining = PlayerProfileData.RockThrowDeathThreshold - nextDay.rockThrowDeaths;
                nextDay.rockThrowDeaths += Math.Min(deathsToday, remaining);
                return;
            }

            nextDay.rockThrowCleanDays = deathsToday == 0 ? nextDay.rockThrowCleanDays + 1 : 0;
            if (nextDay.rockThrowCleanDays < 2) return;
            nextDay.rockThrowCleanDays = 0;
            nextDay.rockThrowDeaths = 0;
        }

        public bool TryGive(PillProfile pills, IReadOnlyList<string> ids, Action record, out string error,
            bool allowEmpty = false)
        {
            error = null;
            if (ids == null || (ids.Count == 0 && !allowEmpty)) { error = "Select at least one medicine."; return false; }
            if (!pills.TryGetCost(ids, out long cost)) { error = "Selected medicine is unavailable."; return false; }
            // Medicines may be paid on credit: gold can go negative (debt), only int overflow is refused.
            if ((long)WorkingProfile.money - cost < int.MinValue) { error = "Debt limit reached."; return false; }
            try { record(); }
            catch (Exception ex) { error = "Cannot record treatment. Retry: " + ex.Message; return false; }
            WorkingProfile.money -= (int)cost;
            return true;
        }

        internal bool CanBuyUpgrade(ClinicShopItem item, IReadOnlyList<ClinicShopItem> definitions)
        {
            int highestOwned = -1;
            foreach (var candidate in definitions)
            {
                if (candidate == null || !candidate.IsConfigured || candidate.FurnitureSlot != item.FurnitureSlot)
                    continue;
                if (candidate.IsDefaultFurniture || WorkingProfile.shopItems.Exists(stock => stock.itemId == candidate.Id))
                    highestOwned = Math.Max(highestOwned, candidate.FurnitureLevel);
            }
            // Existing saves can already own a higher tier. Keep it and allow filling gaps.
            return !item.IsDefaultFurniture && item.FurnitureLevel <= highestOwned + 1;
        }

        internal bool TryBuy(ClinicShopItem item, IReadOnlyList<ClinicShopItem> definitions, out string error)
        {
            error = null;
            if (item == null || !item.IsConfigured) { error = "This item is unavailable."; return false; }
            var stock = WorkingProfile.shopItems.Find(entry => entry.itemId == item.Id);
            if (item.IsEquippable && stock != null) { error = "You already own this item."; return false; }
            if (item.IsEquippable && !CanBuyUpgrade(item, definitions))
            { error = "Buy the previous level first."; return false; }
            if (stock?.quantity == int.MaxValue) { error = "Your inventory is full for this item."; return false; }
            if (item.Price > 0 && WorkingProfile.money < item.Price) { error = "Not enough gold."; return false; }

            if (stock == null)
                WorkingProfile.shopItems.Add(new ShopItemStock { itemId = item.Id, quantity = 1 });
            else
                stock.quantity++;
            WorkingProfile.money -= item.Price;
            if (item.IsEquippable) SetEquipment(item);
            return true;
        }

        internal bool TryEquip(ClinicShopItem item)
        {
            if (item == null || !item.IsConfigured || !item.IsEquippable ||
                (!item.IsDefaultFurniture && !WorkingProfile.shopItems.Exists(entry => entry.itemId == item.Id)))
                return false;
            SetEquipment(item);
            return true;
        }

        private void SetEquipment(ClinicShopItem item)
        {
            var entry = WorkingProfile.equippedFurniture.Find(value => value.slotId == item.FurnitureSlot);
            if (item.IsDefaultFurniture)
            {
                if (entry != null) WorkingProfile.equippedFurniture.Remove(entry);
            }
            else if (entry == null)
                WorkingProfile.equippedFurniture.Add(new FurnitureEquipment { slotId = item.FurnitureSlot, itemId = item.Id });
            else
                entry.itemId = item.Id;
        }
    }
}
