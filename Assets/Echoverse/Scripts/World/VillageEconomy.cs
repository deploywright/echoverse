using System;
using System.Collections.Generic;
using UnityEngine;

namespace Echoverse.World
{
    public class ResidentInventory
    {
        public int raw=1, meals=1, coins=3, debt;
        public int wheat=1, flour, bread, fish, meat, herbs, wood=1, water=1;
        public bool Eat()
        {
            if (meals > 0) meals--;
            else if (bread > 0) bread--;
            else return false;
            return true;
        }
    }

    [Serializable]
    public sealed class VillageEconomyState
    {
        public int wheatStock = 18;
        public int flourStock = 10;
        public int breadStock = 12;
        public int fishStock = 8;
        public int woodStock = 24;
        public int waterStock = 30;
        public float cropHealth = 1.0f;   // 0..1 (rain/hail storm reduces this!)
        public float wheatGrowth = 0.72f; // 0..1 grows over simulation time
        public int wheatPrice = 2;
        public int flourPrice = 4;
        public int breadPrice = 6;
        public int fishPrice = 5;
        public string lastEconomyNote = "Stable valley market.";
        public List<string> recentEvents = new();

        public int wageSource, grainLost, storeCoins;
        public Dictionary<string,int> receivables = new();
        public HashSet<string> settledTrades = new();

        public int Harvest()
        {
            int amount = cropHealth > .55f ? 2 : 1;
            wheatStock += amount;
            wheatGrowth = Mathf.Max(0.15f, wheatGrowth - 0.35f);
            RecomputePrices();
            return amount;
        }

        public bool Mill(ResidentInventory worker)
        {
            if (wheatStock > 0) wheatStock--;
            else if (worker.wheat > 0) worker.wheat--;
            else return false;
            flourStock += 2;
            RecomputePrices();
            return true;
        }

        public bool Bake(ResidentInventory baker)
        {
            if (flourStock > 0) flourStock--;
            else if (baker.flour > 0) baker.flour--;
            else return false;
            // The baker keeps one loaf. The other belongs to the public store.
            baker.bread++;
            breadStock++;
            RecomputePrices();
            return true;
        }

        // Validate and settle on Unity's main thread, without yielding between
        // selecting stock and payment. A rejected order never reserves goods.
        public bool Sell(string request, string from, ResidentInventory seller,
            string to, ResidentInventory buyer, out string detail)
        {
            detail = "Invalid or duplicate order.";
            if (string.IsNullOrWhiteSpace(request) || settledTrades.Contains(request) ||
                string.IsNullOrEmpty(from) || string.IsNullOrEmpty(to) || from == to ||
                seller == null || buyer == null || seller == buyer) return false;
            bool own = seller.bread > 0;
            bool store = !own && seller.meals <= 0 && breadStock > 0;
            if (!own && !store && seller.meals <= 0) { detail = "No food for sale."; return false; }
            int price = breadPrice;
            if (price <= 0 || buyer.coins < 0 || seller.coins < 0 ||
                seller.coins > int.MaxValue - price || buyer.debt < 0 ||
                (own || store ? buyer.bread : buyer.meals) == int.MaxValue) return false;
            if (store && (buyer.coins < price || storeCoins > int.MaxValue-price))
            { detail = "The grain store requires payment in full."; return false; }
            int paid = Math.Min(price,buyer.coins);
            int credit = price-paid;
            if (credit > 0 && (seller.coins < 8 || buyer.debt > 12-credit))
            { detail = "Unable to pay or obtain credit."; return false; }
            string key = to + ">" + from;
            receivables.TryGetValue(key,out int owed);
            if (owed < 0 || owed > int.MaxValue-credit) return false;

            settledTrades.Add(request);
            if (own) seller.bread--;
            else if (store) breadStock--;
            else seller.meals--;
            if (own || store) buyer.bread++;
            else buyer.meals++;
            buyer.coins -= paid;
            if (store) storeCoins += paid;
            else seller.coins += paid;
            buyer.debt += credit;
            if (credit > 0) receivables[key] = owed+credit;
            detail = $"{from} sold {(own || store ? "bread" : "a meal")} to {to} for {price} coins ({credit} credit).";
            RecomputePrices();
            LogEvent(detail);
            return true;
        }

        public void PayWage(string id, ResidentInventory worker, int wage, Func<string,ResidentInventory> resolve)
        {
            worker.coins += wage;
            wageSource += wage;
            if (worker.debt <= 0) return;
            foreach (var pair in new List<KeyValuePair<string,int>>(receivables))
            {
                if (!pair.Key.StartsWith(id + ">",StringComparison.Ordinal)) continue;
                var lender = resolve(pair.Key.Substring(id.Length+1));
                if (lender == null || lender == worker) continue;
                int amount = Math.Min(wage,Math.Min(pair.Value,worker.debt));
                if (amount <= 0 || lender.coins > int.MaxValue-amount) continue;
                worker.coins -= amount;
                worker.debt -= amount;
                lender.coins += amount;
                wage -= amount;
                if (amount == pair.Value) receivables.Remove(pair.Key);
                else receivables[pair.Key] -= amount;
                LogEvent($"{id} repaid {amount} coins.");
                if (wage == 0) break;
            }
        }

        public void RecomputePrices()
        {
            wheatPrice = Mathf.Clamp(Mathf.RoundToInt(4f - wheatStock * 0.10f + (1f - cropHealth) * 4f), 1, 14);
            flourPrice = Mathf.Clamp(Mathf.RoundToInt(wheatPrice * 1.6f + Mathf.Max(0, 8 - flourStock) * 0.6f), 2, 20);
            breadPrice = Mathf.Clamp(Mathf.RoundToInt(flourPrice * 1.4f + Mathf.Max(0, 10 - breadStock) * 0.7f), 3, 28);
            fishPrice = Mathf.Clamp(Mathf.RoundToInt(7f - fishStock * 0.25f), 2, 16);
        }

        public void LogEvent(string msg)
        {
            if (string.IsNullOrEmpty(msg)) return;
            lastEconomyNote = msg;
            recentEvents.Add(msg);
            if (recentEvents.Count > 24) recentEvents.RemoveAt(0);
        }
    }

    public sealed partial class VillageMarket
    {
        public VillageEconomyState Economy { get; private set; } = new();
        float _economyTick;
        float _lastWeatherDamageCheck;

        void UpdateEconomy(float dt)
        {
            if (core == null) return;
            _economyTick += dt;
            if (_economyTick < 2.0f) return;
            float step = _economyTick;
            _economyTick = 0f;

            // Crop growth & weather damage (rain/hail affects harvest -> wheat -> flour -> bread!)
            float rain = core.RainIntensity;
            float hail = core.HailIntensity;
            if (rain > 0.1f && rain < 0.6f && hail < 0.1f)
                Economy.wheatGrowth = Mathf.Clamp01(Economy.wheatGrowth + step * 0.008f);
            else if (core.TimeOfDayHours >= 6f && core.TimeOfDayHours < 19f)
                Economy.wheatGrowth = Mathf.Clamp01(Economy.wheatGrowth + step * 0.004f);

            if ((hail > 0.35f || rain > 0.80f) && Time.time - _lastWeatherDamageCheck > 15f)
            {
                _lastWeatherDamageCheck = Time.time;
                float dmg = hail > 0.35f ? 0.18f : 0.09f;
                Economy.cropHealth = Mathf.Clamp01(Economy.cropHealth - dmg);
                if (Economy.wheatStock > 1) { Economy.wheatStock--; Economy.grainLost++; }
                Economy.RecomputePrices();
                Economy.LogEvent($"Storm damaged crops ({Mathf.RoundToInt(Economy.cropHealth * 100)}% health); bread now {Economy.breadPrice} coins.");
                brain?.Notify($"Severe weather damaged the valley crops! Bread price rose to {Economy.breadPrice} coins.", "economy");
            }
            else if (hail < 0.05f && rain < 0.35f && Economy.cropHealth < 1f)
            {
                Economy.cropHealth = Mathf.Clamp01(Economy.cropHealth + step * 0.002f);
                Economy.RecomputePrices();
            }
        }

        // Complete 11 human needs tick (called alongside Day(p, dt))
        void TickHumanNeeds(Resident p, float hours, float dt)
        {
            var l = p.life;
            if (l == null) return;
            // Balanced preindustrial daily rates (prevents rapid 100% starvation during 12-min sim days)
            l.thirst = Mathf.Clamp(l.thirst + hours * 2.8f, 0f, 100f);
            l.social = Mathf.Clamp(l.social - hours * (p.talkingTo != null ? -14f : 2.0f), 0f, 100f);
            float tempC = core != null ? core.AmbientTempC : 14f;
            float targetWarmth = l.inside ? 78f : Mathf.Clamp(52f + (tempC - 10f) * 2.4f - (core != null ? core.WindStrength * 14f : 0f), 12f, 95f);
            l.warmth = Mathf.MoveTowards(l.warmth, targetWarmth, dt * 1.1f);

            float threat = (l.opponent != null ? 45f : 0f) + (core != null && core.LightningFlash > 0.1f ? 30f : 0f);
            l.safety = Mathf.MoveTowards(l.safety, l.inside ? 96f : Mathf.Clamp(88f - threat, 15f, 96f), dt * 2.5f);

            float pressure = (l.hunger > 72f ? 18f : 0f) + (l.thirst > 72f ? 18f : 0f) + (l.fatigue > 78f ? 14f : 0f) +
                             (l.warmth < 30f ? 18f : 0f) + (l.safety < 50f ? 22f : 0f);
            l.stress = Mathf.MoveTowards(l.stress, Mathf.Clamp(pressure, 0f, 100f), dt * 1.0f);
            l.financialNeed = Mathf.Clamp(100f - l.coins * 14f, 0f, 100f);
            float targetHappy = Mathf.Clamp(82f - l.stress * 0.58f - (100f - l.social) * 0.20f, 12f, 100f);
            l.happiness = Mathf.MoveTowards(l.happiness, targetHappy, dt * 0.8f);
            if (l.hunger >= 95f || l.thirst >= 95f || l.warmth <= 12f)
                l.health = Mathf.Max(35f, l.health - dt * 0.12f);
            else if (l.hunger < 65f && l.thirst < 65f && l.fatigue < 70f)
                l.health = Mathf.Min(100f, l.health + dt * 0.45f);
            l.sleepNeed = Mathf.Clamp(l.fatigue * 0.85f + (core != null && (core.TimeOfDayHours < 5.5f || core.TimeOfDayHours > 21.5f) ? 18f : 0f), 0f, 100f);

            // Offline basic survival self-care so villagers never silently starve when NPCAIService is offline
            if (!(brain && brain.ResidentsOnline))
            {
                if (l.hunger >= 85f && l.Eat()) { l.hunger = Mathf.Max(15f, l.hunger - 50f); }
                if (l.thirst >= 85f) { l.thirst = Mathf.Max(10f, l.thirst - 60f); }
            }

            // Mild spoilage of excess cooked meals over long time
            l.spoilageTimer += hours;
            if (l.spoilageTimer > 18f)
            {
                l.spoilageTimer = 0f;
                if (l.meals > 3) l.meals--;
            }
        }

        // Production chain & expanded trade/leisure rewards
        void ApplyJobReward(Resident p, string job, string id)
        {
            var l = p.life;
            if (l == null) return;
            string detail = string.Empty;
            bool completed = true;
            if (!ApplyExpandedActivityReward(p, job, id, ref detail, ref completed))
            switch (job)
            {
                case "farm":
                    int amount = Economy.Harvest();
                    detail = $"Delivered {amount} wheat to the grain store.";
                    break;
                case "mill_grain":
                    if (Economy.Mill(l))
                    {
                        detail = $"Milled wheat into 2 flour (flour stock {Economy.flourStock}).";
                    }
                    else { completed = false; detail = "No wheat available to mill."; }
                    break;
                case "bake":
                    if (Economy.Bake(l))
                    {
                        Economy.LogEvent($"Fresh bread baked (stock {Economy.breadStock}, price {Economy.breadPrice}).");
                        detail = $"Baked 2 loaves of bread (price {Economy.breadPrice} coins).";
                    }
                    else { completed = false; detail = "Needed flour before baking."; }
                    break;
                case "fish":
                    bool caught = p.Range(0f, 1f) < 0.72f;
                    if (caught)
                    {
                        l.fish++;
                        Economy.RecomputePrices();
                        detail = "Caught a fresh river trout.";
                    }
                    else detail = "Waited by the river but no fish bit.";
                    break;
                case "hunt":
                    bool hit = p.Range(0f, 1f) < 0.62f;
                    if (hit) { l.meat++; detail = "Tracked and caught woodland game."; }
                    else detail = "Tracked footprints in the woods, but the hare escaped.";
                    break;
                case "cook":
                    if (l.raw > 0 || l.fish > 0 || l.meat > 0)
                    {
                        if (l.fish > 0) l.fish--;
                        else if (l.meat > 0) l.meat--;
                        else l.raw--;
                        l.meals += 2;
                        l.warmth = Mathf.Min(100f, l.warmth + 20f);
                        detail = "Cooked 2 warm meals over the fire.";
                    }
                    else { completed = false; detail = "Lit cooking fire but lacked ingredients."; }
                    break;
                case "woodcut":
                    l.wood++; Economy.woodStock++;
                    detail = "Chopped firewood for hearth and repairs.";
                    break;
                case "fetch_water":
                    l.water++; Economy.waterStock++; l.thirst = Mathf.Max(0f, l.thirst - 35f);
                    detail = "Fetched cool well water.";
                    break;
                case "forage_herbs":
                    l.herbs += 1;
                    detail = "Gathered alpine herbs.";
                    break;
                case "carpentry":
                case "blacksmith":
                case "repair":
                    Economy.PayWage(id,l,2,key => Lookup(key)?.life);
                    detail = $"Completed {job} work and earned 2 coins.";
                    break;
                case "tend_horse":
                case "guard":
                case "boat":
                    l.safety = Mathf.Min(100f, l.safety + 12f);
                    Economy.PayWage(id,l,1,key => Lookup(key)?.life);
                    detail = $"Finished {job} shift.";
                    break;
                case "sit_river":
                case "watch_sunset":
                case "campfire":
                case "play_music":
                    l.stress = Mathf.Max(0f, l.stress - 22f);
                    l.happiness = Mathf.Min(100f, l.happiness + 18f);
                    if (job == "campfire") l.warmth = Mathf.Min(100f, l.warmth + 28f);
                    detail = $"Enjoyed peaceful {job.Replace('_', ' ')}.";
                    break;
                default:
                    detail = $"Completed {job}.";
                    break;
            }
            var witnesses = GetWitnessesOf(id, p.body.position, 18f);
            string location = VillageActivityCatalog.IsExpanded(job)
                ? VillageActivityCatalog.TargetLocationFor(job)
                : job == "fish" ? "river" : "stay";
            brain?.ReportOutcome(id, job, completed ? "completed" : "blocked", detail, p.activeRequestId, null, location, 0.35f, 0.55f, witnesses);
        }

    }
}
