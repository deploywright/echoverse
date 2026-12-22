using System;
using System.Collections.Generic;
using UnityEngine;

namespace Echoverse.World
{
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
                if (Economy.wheatStock > 1) Economy.wheatStock = Mathf.Max(0, Economy.wheatStock - 1);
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
                if (l.hunger >= 85f && l.meals > 0) { l.meals--; l.hunger = Mathf.Max(15f, l.hunger - 50f); }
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
            string detail;
            switch (job)
            {
                case "farm":
                    int yield = Economy.cropHealth > 0.55f ? 2 : 1;
                    l.wheat += yield;
                    l.raw += 1;
                    Economy.wheatStock += yield;
                    Economy.wheatGrowth = Mathf.Max(0.15f, Economy.wheatGrowth - 0.35f);
                    Economy.RecomputePrices();
                    detail = $"Harvested {yield} wheat from garden (wheat price {Economy.wheatPrice}).";
                    break;
                case "mill_grain":
                    if (Economy.wheatStock >= 1 || l.wheat >= 1)
                    {
                        if (l.wheat >= 1) l.wheat--;
                        else Economy.wheatStock--;
                        l.flour += 2;
                        Economy.flourStock += 2;
                        Economy.RecomputePrices();
                        detail = $"Milled wheat into 2 flour (flour stock {Economy.flourStock}).";
                    }
                    else detail = "No wheat available to mill.";
                    break;
                case "bake":
                    if (l.flour >= 1 || Economy.flourStock >= 1)
                    {
                        if (l.flour >= 1) l.flour--;
                        else Economy.flourStock--;
                        l.bread += 2;
                        l.meals += 1;
                        Economy.breadStock += 2;
                        Economy.RecomputePrices();
                        Economy.LogEvent($"Fresh bread baked (stock {Economy.breadStock}, price {Economy.breadPrice}).");
                        detail = $"Baked 2 loaves of bread (price {Economy.breadPrice} coins).";
                    }
                    else detail = "Needed flour before baking.";
                    break;
                case "fish":
                    bool caught = p.Range(0f, 1f) < 0.72f;
                    if (caught)
                    {
                        l.fish++; l.raw++; Economy.fishStock++;
                        Economy.RecomputePrices();
                        detail = "Caught a fresh river trout.";
                    }
                    else detail = "Waited by the river but no fish bit.";
                    break;
                case "hunt":
                    bool hit = p.Range(0f, 1f) < 0.62f;
                    if (hit) { l.meat++; l.raw++; detail = "Tracked and caught woodland game."; }
                    else detail = "Tracked footprints in the woods, but the hare escaped.";
                    break;
                case "cook":
                    if (l.raw > 0 || l.fish > 0 || l.meat > 0)
                    {
                        if (l.fish > 0) l.fish--;
                        else if (l.meat > 0) l.meat--;
                        if (l.raw > 0) l.raw--;
                        l.meals += 2;
                        l.warmth = Mathf.Min(100f, l.warmth + 20f);
                        detail = "Cooked 2 warm meals over the fire.";
                    }
                    else detail = "Lit cooking fire but lacked ingredients.";
                    break;
                case "woodcut":
                    l.wood += 2; Economy.woodStock += 2;
                    detail = "Chopped firewood for hearth and repairs.";
                    break;
                case "fetch_water":
                    l.water += 2; Economy.waterStock += 2; l.thirst = Mathf.Max(0f, l.thirst - 35f);
                    detail = "Fetched cool well water.";
                    break;
                case "forage_herbs":
                    l.herbs += 1;
                    detail = "Gathered alpine herbs.";
                    break;
                case "carpentry":
                case "blacksmith":
                case "repair":
                    l.coins += 2;
                    detail = $"Completed {job} work and earned 2 coins.";
                    break;
                case "tend_horse":
                case "guard":
                case "boat":
                    l.safety = Mathf.Min(100f, l.safety + 12f);
                    l.coins += 1;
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
            brain?.ReportOutcome(id, job, "completed", detail, p.activeRequestId, null, job == "fish" ? "river" : "stay", 0.35f, 0.55f, witnesses);
        }

        // Trade bread/meals at real dynamic supply/demand price
        bool TryBuyBread(Resident buyer, Resident seller)
        {
            if (buyer?.life == null || seller?.life == null) return false;
            int price = Economy.breadPrice;
            if (seller.life.bread <= 0 && seller.life.meals <= 0) return false;
            if (buyer.life.coins < price)
            {
                // Allow neighborly debt if seller trusts them (recorded explicitly)
                if (seller.life.coins < 8 && buyer.life.debt > 12) return false;
                buyer.life.debt += price;
            }
            else
            {
                buyer.life.coins -= price;
                seller.life.coins += price;
            }
            if (seller.life.bread > 0) { seller.life.bread--; buyer.life.bread++; buyer.life.meals++; Economy.breadStock = Mathf.Max(0, Economy.breadStock - 1); }
            else { seller.life.meals--; buyer.life.meals++; }
            Economy.RecomputePrices();
            Economy.LogEvent($"Bread sold for {price} coins.");
            return true;
        }
    }
}
