using System;
using System.Collections.Generic;
using UnityEngine;

namespace Echoverse.World
{
    /// <summary>Metadata for one resident activity so QA, prompts, and routing stay in sync.</summary>
    public sealed class VillageActivityDefinition
    {
        public string Id { get; }
        public string Label { get; }
        public string Tool { get; }
        public string TargetLocation { get; }
        public string WorkPose { get; }
        public string Description { get; }

        public VillageActivityDefinition(string id, string label, string tool, string targetLocation, string workPose, string description)
        {
            Id = id;
            Label = label;
            Tool = tool;
            TargetLocation = targetLocation;
            WorkPose = workPose;
            Description = description;
        }
    }

    /// <summary>Catalog of the expanded daily-life activities shared by scheduler/LLM choices and Unity playback.</summary>
    public static class VillageActivityCatalog
    {
        public static readonly IReadOnlyList<VillageActivityDefinition> Expanded = new List<VillageActivityDefinition>
        {
            new("tend_garden", "Tend Garden", "hoe", "garden", "hoe_soil", "Weed, water, and hoe the household vegetable beds."),
            new("pick_fruit", "Pick Fruit", "fruit_basket", "orchard", "reach_pick", "Pick ripe pears and apples into a wicker basket."),
            new("gather_mushrooms", "Gather Mushrooms", "mushroom_pouch", "woods", "crouch_gather", "Search the mossy woodland edge for mushrooms."),
            new("tend_animals", "Tend Animals", "feed_bucket", "home", "feed_strokes", "Feed, brush, and water the household animals."),
            new("brew_tea", "Brew Tea", "kettle", "fire", "stir_pour", "Brew a warm kettle of alpine herb tea over the fire."),
            new("weave_basket", "Weave Basket", "wicker_basket", "home", "weave", "Weave willow withies into a market basket."),
            new("sweep_square", "Sweep Square", "broom", "square", "sweep", "Sweep dust and straw from the market square."),
            new("carry_supplies", "Carry Supplies", "crate", "square", "carry", "Haul a crate of supplies between stall and storehouse."),
            new("wash_laundry", "Wash Laundry", "washboard", "river", "scrub", "Scrub and rinse linen at the river bank."),
            new("tell_story", "Tell Story", "story_lantern", "square", "gesture", "Tell a lively alpine tale to neighbors in the square."),
            new("skip_stones", "Skip Stones", "flat_stone", "river", "throw", "Skip flat river stones and enjoy a quiet break."),
        };

        public static readonly IReadOnlyList<string> CoreOutingActivities = new[]
        {
            "farm", "cook", "sleep", "home", "hunt", "woodcut", "fetch_water", "forage_herbs",
            "repair", "bake", "mill_grain", "carpentry", "blacksmith", "tend_horse", "guard",
            "sit_river", "watch_sunset", "campfire", "play_music", "boat",
        };

        public static bool IsExpanded(string action) => Find(action) != null;

        public static bool IsOuting(string action)
        {
            if (string.IsNullOrEmpty(action)) return false;
            if (IsExpanded(action)) return true;
            for (int i = 0; i < CoreOutingActivities.Count; i++)
                if (CoreOutingActivities[i] == action) return true;
            return false;
        }

        public static VillageActivityDefinition Find(string action)
        {
            if (string.IsNullOrEmpty(action)) return null;
            for (int i = 0; i < Expanded.Count; i++)
                if (Expanded[i].Id == action) return Expanded[i];
            return null;
        }

        public static string TargetLocationFor(string action) => action switch
        {
            "farm" or "tend_garden" => "garden",
            "pick_fruit" => "orchard",
            "gather_mushrooms" or "hunt" or "woodcut" or "forage_herbs" => "woods",
            "tend_animals" or "weave_basket" or "sleep" or "home" => "home",
            "cook" or "bake" or "campfire" or "brew_tea" => "fire",
            "sweep_square" or "carry_supplies" or "tell_story" => "square",
            "fetch_water" or "wash_laundry" or "skip_stones" or "sit_river" or "boat" => "river",
            "mill_grain" => "windmill",
            _ => "stay",
        };
    }

    public sealed partial class VillageMarket
    {
        public bool TriggerActivity(string id, string action, string partner = null) => Special(id, partner, action);

        // Deterministic QA hooks: place an active outing at its worksite after route planning,
        // and settle its reward without waiting through the full walk/rest cycle. Not called by gameplay.
        public bool QaSnapActivityToWork(string id)
        {
            var p = Lookup(id);
            if (p?.life == null || !journeys.TryGetValue(p, out var trip) || trip.job == null) return false;
            if (!trip.ready || trip.route.Count == 0) return false;
            var dest = trip.route[trip.route.Count - 1];
            p.body.position = Ground(dest.x, dest.z);
            trip.step = trip.route.Count;
            trip.blocked = 0;
            trip.returning = false;
            WorkAtSite(p, trip);
            return p.life.activity == trip.job && p.life.prop != null;
        }

        public bool QaFinishActivityNow(string id)
        {
            var p = Lookup(id);
            if (p?.life == null || !journeys.TryGetValue(p, out var trip) || trip.job == null) return false;
            trip.rest = 0;
            trip.returning = true;
            FinishJob(p, trip);
            journeys.Remove(p);
            p.body.position = p.stall;
            return trip.rewarded;
        }

        Vector3 ActivityWorkTarget(Resident p, string job)
        {
            var l = p.life;
            return job switch
            {
                "farm" or "tend_garden" => l.garden + new Vector3(1.50f, 0f, 0.73f),
                "cook" or "brew_tea" => l.fire,
                "pick_fruit" => OrchardTreeTarget(p),
                "gather_mushrooms" => l.woods + Vector3.forward * 3f,
                "tend_animals" => l.home + new Vector3(1.4f, 0f, 3.7f),
                "weave_basket" => l.home + new Vector3(2.1f, 0f, 3.0f),
                "sweep_square" or "carry_supplies" or "tell_story" => p.stop,
                "wash_laundry" or "skip_stones" => RiverBankTarget(p),
                _ => l.woods + Vector3.forward * 3f,
            };
        }

        Vector3 ActivityDestination(Resident p, Life l, string act)
        {
            switch (act)
            {
                case "farm":
                case "tend_garden": return l.garden + new Vector3(1.50f, 0f, -0.62f);
                case "cook":
                case "bake":
                case "campfire":
                case "brew_tea": return l.fire - Vector3.forward;
                case "hunt":
                case "woodcut":
                case "forage_herbs":
                case "gather_mushrooms": return l.woods;
                case "fetch_water":
                case "sit_river":
                case "boat":
                case "wash_laundry":
                case "skip_stones": return RiverBankTarget(p);
                case "mill_grain": return Ground(-122f, -159f);
                case "carpentry":
                case "blacksmith":
                case "repair":
                case "guard":
                case "play_music": return p.stall + Vector3.right * 1.5f;
                case "pick_fruit": return OrchardTreeTarget(p);
                case "tend_animals": return l.home + new Vector3(1.4f, 0f, 3.7f);
                case "weave_basket": return l.home + new Vector3(2.1f, 0f, 3.0f);
                case "sweep_square":
                case "carry_supplies":
                case "tell_story": return p.stop;
                default: return l.home + Vector3.forward * 3.3f;
            }
        }

        Vector3 RiverBankTarget(Resident p) => Ground(
            WorldTopology.GetRiverCenterX(p.body.position.z) +
            Mathf.Sign(p.stall.x) * (WorldTopology.GetRiverHalfWidth(p.body.position.z) + 2.0f),
            p.body.position.z);

        Vector3 OrchardTreeTarget(Resident p) => p.settlement switch
        {
            "Orchard End" => Ground(109.3f, -116.2f),
            "Mill Hill" => Ground(-121.7f, -151.2f),
            _ => Ground(92.4f, -87.6f),
        };

        bool BuildExpandedActivityProp(Transform prop, Resident p, string job, Vector3 target)
        {
            switch (job)
            {
                case "tend_garden":
                    // Long-handled hoe matching the garden bed furrows.
                    Part(prop, bark, new(0, -.33f, 0), new(.032f, 1.02f, .032f));
                    Part(prop, iron, new(0, -.84f, .095f), new(.21f, .055f, .20f));
                    Part(prop, iron, new(0, -.80f, .025f), new(.055f, .075f, .075f));
                    return true;
                case "pick_fruit":
                    Part(prop, bark, new(0, -.18f, 0), new(.30f, .18f, .30f), false, PrimitiveType.Cylinder);
                    Part(prop, bark, new(0, -.07f, 0), new(.032f, .18f, .032f));
                    Part(prop, bark, new(-.13f, -.09f, 0), new(.025f, .20f, .025f));
                    Part(prop, bark, new(.13f, -.09f, 0), new(.025f, .20f, .025f));
                    Part(prop, bark, new(0, .01f, 0), new(.28f, .025f, .025f));
                    Part(prop, copper, new(-.06f, -.10f, .04f), Vector3.one * .10f, false, PrimitiveType.Sphere);
                    Part(prop, copper, new(.06f, -.10f, -.03f), Vector3.one * .10f, false, PrimitiveType.Sphere);
                    return true;
                case "gather_mushrooms":
                    Part(prop, bark, new(0, -.14f, 0), new(.24f, .16f, .24f), false, PrimitiveType.Cylinder);
                    Part(prop, bark, new(0, -.04f, 0), new(.25f, .03f, .25f));
                    Part(prop, linen, new(-.05f, -.03f, .02f), new(.09f, .08f, .09f), false, PrimitiveType.Sphere);
                    Part(prop, linen, new(.06f, -.03f, -.02f), new(.10f, .07f, .10f), false, PrimitiveType.Sphere);
                    Part(prop, copper, new(-.05f, .02f, .02f), new(.11f, .025f, .11f), false, PrimitiveType.Cylinder);
                    return true;
                case "tend_animals":
                    Part(prop, bark, new(0, -.22f, 0), new(.26f, .26f, .26f), false, PrimitiveType.Cylinder);
                    Part(prop, iron, new(0, -.08f, 0), new(.28f, .022f, .022f));
                    Part(prop, grain, new(0, -.10f, 0), new(.22f, .025f, .22f), false, PrimitiveType.Cylinder);
                    Part(prop, linen, new(0, -.26f, .13f), new(.18f, .09f, .04f));
                    return true;
                case "brew_tea":
                    Part(prop, copper, new(0, -.26f, 0), new(.20f, .20f, .20f), false, PrimitiveType.Sphere);
                    Part(prop, copper, new(.11f, -.23f, .07f), new(.035f, .16f, .035f));
                    Part(prop, iron, new(-.12f, -.23f, 0), new(.03f, .13f, .10f));
                    Part(prop, iron, new(0, -.12f, 0), new(.14f, .025f, .14f), false, PrimitiveType.Cylinder);
                    Part(prop, linen, new(0, -.04f, 0), new(.022f, .055f, .022f), false, PrimitiveType.Sphere);
                    return true;
                case "weave_basket":
                    Part(prop, bark, new(0, -.24f, 0), new(.34f, .20f, .34f), false, PrimitiveType.Cylinder);
                    Part(prop, grain, new(0, -.16f, 0), new(.36f, .025f, .36f), false, PrimitiveType.Cylinder);
                    Part(prop, grain, new(0, -.30f, 0), new(.32f, .025f, .32f), false, PrimitiveType.Cylinder);
                    for (int i = -2; i <= 2; i++)
                        Part(prop, bark, new(i * .065f, -.14f, 0), new(.018f, .26f, .018f));
                    Part(prop, grain, new(.16f, -.08f, 0), new(.02f, .32f, .02f));
                    return true;
                case "sweep_square":
                    Part(prop, bark, new(0, -.34f, 0), new(.034f, 1.20f, .034f));
                    Part(prop, bark, new(0, -.92f, 0), new(.30f, .075f, .10f));
                    Part(prop, grain, new(0, -.98f, 0), new(.32f, .12f, .08f));
                    return true;
                case "carry_supplies":
                    Part(prop, bark, new(0, -.18f, 0), new(.46f, .38f, .38f));
                    Part(prop, bark, new(0, -.02f, 0), new(.50f, .045f, .42f));
                    Part(prop, iron, new(0, -.18f, .195f), new(.10f, .08f, .02f));
                    Part(prop, linen, new(0, -.34f, 0), new(.30f, .04f, .26f));
                    return true;
                case "wash_laundry":
                    Part(prop, bark, new(0, -.34f, 0), new(.30f, .52f, .045f));
                    Part(prop, linen, new(0, -.34f, .035f), new(.24f, .36f, .02f));
                    for (int i = -2; i <= 2; i++)
                        Part(prop, iron, new(i * .055f, -.34f, .062f), new(.014f, .30f, .018f));
                    Part(prop, linen, new(.15f, -.42f, .09f), new(.20f, .14f, .06f));
                    return true;
                case "tell_story":
                    Part(prop, bark, new(0, -.05f, 0), new(.032f, .62f, .032f));
                    Part(prop, iron, new(0, .20f, 0), new(.14f, .18f, .14f));
                    Part(prop, grain, new(0, .20f, 0), Vector3.one * .095f, false, PrimitiveType.Sphere);
                    Part(prop, iron, new(0, .30f, 0), new(.12f, .03f, .12f));
                    return true;
                case "skip_stones":
                    Part(prop, slate, new(0, -.04f, 0), new(.16f, .035f, .12f), false, PrimitiveType.Cylinder);
                    Part(prop, slate, new(.03f, -.05f, .02f), new(.11f, .028f, .10f), false, PrimitiveType.Cylinder);
                    return true;
            }
            return false;
        }

        bool ApplyExpandedActivityReward(Resident p, string job, string id, ref string detail, ref bool completed)
        {
            var l = p.life;
            if (l == null || !VillageActivityCatalog.IsExpanded(job)) return false;
            switch (job)
            {
                case "tend_garden":
                    Economy.wheatGrowth = Mathf.Clamp01(Economy.wheatGrowth + .06f);
                    Economy.cropHealth = Mathf.Clamp01(Economy.cropHealth + .03f);
                    l.herbs += 1;
                    l.stress = Mathf.Max(0f, l.stress - 4f);
                    l.happiness = Mathf.Min(100f, l.happiness + 4f);
                    Economy.LogEvent($"{id} tended the garden beds (crop health {Mathf.RoundToInt(Economy.cropHealth * 100f)}%).");
                    detail = "Tended the vegetable beds and gathered fresh herbs.";
                    break;
                case "pick_fruit":
                    l.raw += 2;
                    l.hunger = Mathf.Max(0f, l.hunger - 8f);
                    l.happiness = Mathf.Min(100f, l.happiness + 6f);
                    Economy.LogEvent($"{id} picked a basket of orchard fruit.");
                    detail = "Picked two baskets of ripe orchard fruit.";
                    break;
                case "gather_mushrooms":
                    l.raw += 2;
                    l.stress = Mathf.Max(0f, l.stress - 6f);
                    l.happiness = Mathf.Min(100f, l.happiness + 5f);
                    detail = "Gathered two handfuls of woodland mushrooms.";
                    break;
                case "tend_animals":
                    l.meals += 1;
                    l.social = Mathf.Min(100f, l.social + 6f);
                    l.stress = Mathf.Max(0f, l.stress - 5f);
                    Economy.LogEvent($"{id} fed and brushed the village animals.");
                    detail = "Fed and brushed the village animals, bringing fresh milk and eggs.";
                    break;
                case "brew_tea":
                    if (l.herbs > 0 || l.water > 0)
                    {
                        bool usedHerb = l.herbs > 0;
                        if (usedHerb) l.herbs--; else l.water--;
                        l.thirst = Mathf.Max(0f, l.thirst - 42f);
                        l.stress = Mathf.Max(0f, l.stress - (usedHerb ? 18f : 10f));
                        l.warmth = Mathf.Min(100f, l.warmth + 10f);
                        l.happiness = Mathf.Min(100f, l.happiness + (usedHerb ? 8f : 4f));
                        detail = usedHerb ? "Brewed a soothing pot of alpine herb tea." : "Brewed a warm pot of tea.";
                        Economy.LogEvent($"{id} brewed tea.");
                    }
                    else
                    {
                        completed = false;
                        detail = "Wanted tea but had no herbs or water.";
                    }
                    break;
                case "weave_basket":
                    Economy.PayWage(id, l, 1, key => Lookup(key)?.life);
                    l.stress = Mathf.Max(0f, l.stress - 5f);
                    l.happiness = Mathf.Min(100f, l.happiness + 5f);
                    detail = "Wove a sturdy willow basket and earned 1 coin.";
                    break;
                case "sweep_square":
                    Economy.PayWage(id, l, 1, key => Lookup(key)?.life);
                    l.safety = Mathf.Min(100f, l.safety + 4f);
                    l.happiness = Mathf.Min(100f, l.happiness + 5f);
                    Economy.LogEvent($"{id} swept the market square.");
                    detail = "Swept the market square clean and earned 1 coin.";
                    break;
                case "carry_supplies":
                    Economy.PayWage(id, l, 1, key => Lookup(key)?.life);
                    l.wood += 1;
                    l.fatigue = Mathf.Min(100f, l.fatigue + 3f);
                    detail = "Hauled supply crates across the square and earned 1 coin.";
                    break;
                case "wash_laundry":
                    l.stress = Mathf.Max(0f, l.stress - 9f);
                    l.happiness = Mathf.Min(100f, l.happiness + 7f);
                    l.social = Mathf.Min(100f, l.social + 4f);
                    detail = "Washed and wrung laundry by the river.";
                    break;
                case "tell_story":
                    l.social = Mathf.Min(100f, l.social + 15f);
                    l.happiness = Mathf.Min(100f, l.happiness + 10f);
                    l.stress = Mathf.Max(0f, l.stress - 8f);
                    for (int i = 0; i < people.Count; i++)
                    {
                        var q = people[i];
                        if (q == p || q.life == null) continue;
                        if (Vector3.Distance(q.body.position, p.body.position) < 9f)
                        {
                            q.life.social = Mathf.Min(100f, q.life.social + 10f);
                            q.life.happiness = Mathf.Min(100f, q.life.happiness + 7f);
                        }
                    }
                    detail = "Told a lively alpine tale to the square.";
                    break;
                case "skip_stones":
                    l.happiness = Mathf.Min(100f, l.happiness + 12f);
                    l.stress = Mathf.Max(0f, l.stress - 16f);
                    l.fatigue = Mathf.Min(100f, l.fatigue + 2f);
                    detail = "Skipped flat stones across the river and laughed.";
                    break;
            }
            return true;
        }
    }
}
