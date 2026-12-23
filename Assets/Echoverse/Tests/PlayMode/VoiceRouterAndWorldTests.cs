#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Echoverse.Systems;
using Echoverse.World;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Echoverse.Tests.PlayMode
{
    public class VoiceRouterAndWorldTests : IsolatedVillageFixture
    {
        const string ScenePath = "Assets/Echoverse/Scenes/ProfessionalWorld/Echoverse_ProfessionalWorld.unity";

        [UnityTest]
        public IEnumerator VoiceRouter_MappingsSpatialOverhearingAndAcousticsPruning_WorkCleanly()
        {
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(
                ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            yield return null;

            var core = WorldEngineHub.Instance.Core;
            core.ApplyWeatherPreset(WeatherPreset.Clear, false);
            core.SetTimeOfDay(12f);

            var market = Object.FindFirstObjectByType<VillageMarket>();
            var acoustics = Object.FindFirstObjectByType<ValleyAcoustics>();
            Assert.IsNotNull(market, "VillageMarket missing.");
            Assert.IsNotNull(acoustics, "ValleyAcoustics missing.");

            var summaries = market.GetResidentSummaries();
            Assert.AreEqual(12, summaries.Count);
            foreach (var s in summaries)
                Assert.IsFalse(string.IsNullOrWhiteSpace(market.ResidentDisplayName(s.npcId)), s.npcId);

            Assert.AreEqual("Thomas Miller", market.ResidentDisplayName("bell_vendor_1"));
            Assert.AreEqual("Hannah Lindner", market.ResidentDisplayName("orchard_vendor_1"));
            Assert.AreEqual("Elsa Schwarz", market.ResidentDisplayName("mill_buyer_1"));
            Assert.AreEqual("Bell Square", market.ResidentSettlement("bell_vendor_1"));
            Assert.AreEqual("Orchard End", market.ResidentSettlement("orchard_vendor_1"));
            Assert.AreEqual("Mill Hill", market.ResidentSettlement("mill_buyer_1"));

            var nearby = new List<string>();
            market.ComputePlayerSpatial(0.016f, out _, out _, nearby, out float[] posArr, out float[] fwdArr);
            Assert.IsNotNull(posArr);
            Assert.AreEqual(3, posArr.Length);
            Assert.IsNotNull(fwdArr);
            Assert.AreEqual(3, fwdArr.Length);
            Assert.IsNotNull(nearby);

            var overheard = market.FindOverhearingResidents("bell_vendor_1", 20f);
            Assert.IsFalse(overheard.Contains("bell_vendor_1"), "Target speaker must never overhear themselves.");

            acoustics.InterruptBackgroundSpeech();
            acoustics.PruneSettlementSpeech("Bell Square");
            acoustics.PruneDistantSpeech(18f);
            Assert.AreEqual(0, acoustics.QueuedLines);
            Assert.IsFalse(acoustics.IsPlayerReplyActive);

            var ai = market.GetComponent<ValleyAI>();
            if (ai != null)
            {
                ai.EndPlayerConversation();
                Assert.IsNull(ai.ActivePlayerNpcId);
                Assert.IsNull(ai.LockedNpcId);
            }
        }

        [UnityTest]
        public IEnumerator WildlifeAndDiversity_ExpandedHerdsAndSixteenDistinctCharacters_AreActive()
        {
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(
                ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            yield return null;

            var wl = Object.FindFirstObjectByType<WildlifeSimulationController>();
            Assert.IsNotNull(wl, "WildlifeSimulationController missing.");
            Assert.GreaterOrEqual(wl.agents.Count, 28, $"Expected expanded wildlife >= 28, got {wl.agents.Count}");
            Assert.IsTrue(wl.agents.All(a => a != null && a.Transform != null), "Every wildlife agent must have a Transform.");
            foreach (var kind in new[] { WildlifeKind.Deer, WildlifeKind.Stag, WildlifeKind.Fox, WildlifeKind.Wolf, WildlifeKind.Fish, WildlifeKind.Bird })
                Assert.IsTrue(wl.agents.Any(a => a.Kind == kind), $"Missing wildlife kind: {kind}");

            var market = Object.FindFirstObjectByType<VillageMarket>();
            var travelers = Object.FindFirstObjectByType<ValleyTravelers>();
            Assert.IsNotNull(market, "VillageMarket missing.");
            Assert.IsNotNull(travelers, "ValleyTravelers missing.");
            Assert.AreEqual(12, market.Population);
            Assert.AreEqual(4, travelers.TravelerCount);

            var portraitType = typeof(VillageMarket).Assembly.GetType("Echoverse.World.ValleyPortrait");
            Assert.IsNotNull(portraitType, "ValleyPortrait type missing.");
            var usesCoif = portraitType.GetMethod("UsesCoif", BindingFlags.Public | BindingFlags.Static);
            Assert.IsNotNull(usesCoif, "ValleyPortrait.UsesCoif missing.");
            Assert.IsTrue((bool)usesCoif.Invoke(null, new object[] { 14 }), "Traveler style 14 (herbalist) should use coif.");
            Assert.IsFalse((bool)usesCoif.Invoke(null, new object[] { 1 }), "Resident style 1 (Thomas) should not use coif.");

            var travelerTransforms = market.GetComponentsInChildren<Transform>(true)
                .Where(t => t.name.StartsWith("Traveler_"))
                .ToArray();
            Assert.AreEqual(4, travelerTransforms.Length, "Expected 4 traveler roots.");
            foreach (var tr in travelerTransforms)
            {
                bool hasPack = tr.GetComponentsInChildren<Transform>(true).Any(c => c.name == "TravelerPack");
                Assert.IsTrue(hasPack, $"{tr.name} is missing TravelerPack.");
                var smr = tr.GetComponentInChildren<SkinnedMeshRenderer>(true);
                Assert.IsNotNull(smr, $"{tr.name} missing SkinnedMeshRenderer.");
                Assert.IsTrue(smr.enabled, $"{tr.name} SkinnedMeshRenderer must be enabled.");
            }
        }
    }
}
#endif
