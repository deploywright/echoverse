#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using Echoverse.World;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Echoverse.Tests.PlayMode
{
    public abstract class IsolatedVillageFixture
    {
        [SetUp]
        public void IsolateServices()
        {
            ValleyAI.IsTestRun = true;
        }

        [TearDown]
        public void RestoreServices()
        {
            ValleyAI.IsTestRun = false;
        }
    }

    public class LivingValleyTests : IsolatedVillageFixture
    {
        [UnityTest]
        public IEnumerator PorterDetoursAroundPlayerAndReturnsInRain()
        {
            const string scene="Assets/Echoverse/Scenes/ProfessionalWorld/Echoverse_ProfessionalWorld.unity";
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(
                scene,new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            yield return null;
            var core=WorldEngineHub.Instance.Core;
            core.ApplyWeatherPreset(WeatherPreset.Clear,false);
            core.SetTimeOfDay(11);
            var porter=GameObject.Find("Resident_1_BellSquare").transform;
            var player=Object.FindFirstObjectByType<Echoverse.Exploration.PlayerCharacterController>();
            var controller=player.GetComponent<CharacterController>();
            controller.enabled=false;
            player.transform.position=new Vector3(90, WorldTopology.SampleHeight(90,-76)+.04f,-76);
            controller.enabled=true;
            foreach(bool rain in new[]{false,true})
            {
                if(rain) core.ApplyWeatherPreset(WeatherPreset.HeavyRain,false);
                float deadline=Time.realtimeSinceStartup+18;
                while(rain ? porter.position.x>86.35f : porter.position.x<92)
                {
                    Assert.Less(Time.realtimeSinceStartup,deadline,"Porter stalled at "+porter.position);
                    var gap=porter.position-player.transform.position;
                    gap.y=0;
                    Assert.Greater(gap.magnitude,.87f,"Porter passed through the player");
                    yield return null;
                }
            }
        }

        [UnityTest]
        public IEnumerator CottageDoorsAndLightsFollowVillageState()
        {
            const string scene="Assets/Echoverse/Scenes/ProfessionalWorld/Echoverse_ProfessionalWorld.unity";
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(
                scene,new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            yield return null;
            var core=WorldEngineHub.Instance.Core;
            var workshop=Object.FindFirstObjectByType<CottageWorkshop>();
            Assert.AreEqual(9,workshop.Homes);
            var windows=Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None)
                .Where(r=>r.name=="Glazed bay").ToArray();
            Assert.AreEqual(9,windows.Length);
            var globes=windows.Select(r=>r.transform.parent.Find("Lantern glass").GetComponent<MeshRenderer>()).ToArray();
            Assert.IsTrue(globes.All(g=>g.sharedMaterial.mainTexture==null));
            Assert.IsTrue(windows.Any(w=>w.sharedMaterials.Length==7));
            var lights=windows.Select(r=>r.transform.parent.Find("InteriorWarmLight").GetComponent<Light>()).ToArray();
            int hinged=0;
            foreach(var window in windows)
            {
                var pivot=window.transform.parent.Find("IntegratedDoorPivot");
                if(!pivot) continue;
                Assert.IsNotNull(pivot.Find("Strap hinges"));
                Assert.IsNotNull(pivot.Find("DoorLeaf"));
                hinged++;
            }
            Assert.AreEqual(7,hinged);
            core.ApplyWeatherPreset(WeatherPreset.Clear,false);
            core.SetTimeOfDay(21);
            foreach(bool outage in new[]{false,true,false})
            {
                core.TriggerSpecialEvent(SpecialEventType.LightingOutage,outage);
                core.Step(.1f);
                yield return null;
                yield return null;
                Assert.AreEqual(!outage,core.VillageLightsOn);
                Assert.IsTrue(lights.All(l=>l.enabled==!outage));
                Assert.IsTrue(globes.All(g=>(g.sharedMaterial.GetColor("_EmissionColor").r>0)==!outage));
                foreach(var window in windows)
                    Assert.AreEqual(!outage,window.sharedMaterials[3].GetColor("_EmissionColor").r>0);
            }
            core.SetTimeOfDay(13);
            core.Step(.1f);
            yield return null;
            yield return null;
            Assert.IsTrue(lights.All(l=>!l.enabled));
        }

        [UnityTest]
        public IEnumerator MarketSheltersAndReopensAcrossWeatherChanges()
        {
            const string scene = "Assets/Echoverse/Scenes/ProfessionalWorld/Echoverse_ProfessionalWorld.unity";
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(
                scene, new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            yield return null;
            Assert.IsTrue(LivingValley.HasPass);
            foreach (float z in new[] { 181.5f, 354f, 449.9f, 450.1f, 487f, 540f })
                foreach (float x in new[] { -130f, -0.2f, 0.25f, 116.2f })
                {
                    var hits = Physics.RaycastAll(new Vector3(x,400,z), Vector3.down, 450);
                    var ground = hits.First(h => h.transform.name.StartsWith("ValleyTerrain_") ||
                                                 h.transform.name == "North Pass");
                    Assert.That(ground.point.y, Is.EqualTo(WorldTopology.SampleHeight(x,z)).Within(0.002f));
                }

            var market = Object.FindFirstObjectByType<VillageMarket>();
            var core = WorldEngineHub.Instance.Core;
            core.SetTimeOfDay(14);
            core.ApplyWeatherPreset(WeatherPreset.Clear, false);
            var anchors = market.GetResidentSummaries().Select(r => market.VoiceAnchor(r.npcId)).ToArray();
            Assert.AreEqual(12, anchors.Length);
            Assert.IsTrue(anchors.All(t => t != null));
            Assert.AreEqual(12, anchors.Distinct().Count());
            Assert.IsNull(market.VoiceAnchor("unknown"));
            var audio = market.GetComponent<ValleyAcoustics>();
            audio.EnqueueNpcLine("unknown", "Out of range");
            audio.InterruptSpeech();
            Assert.AreEqual(0, audio.QueuedLines);
            Assert.AreEqual("", audio.ActiveSpeakerId);
            Assert.IsTrue(market.HasWorkMotion);
            var samples=market.GetComponentsInChildren<Transform>().Where(t=>t.name=="Inspection apple").ToArray();
            Assert.AreEqual(4,samples.Length);
            var lifted=new bool[samples.Length];
            float workDeadline=Time.time+32;
            while(Time.time<workDeadline && lifted.Any(done=>!done))
            {
                for(int i=0;i<samples.Length;i++)
                    lifted[i]|=samples[i].localPosition.y>1.02f;
                yield return null;
            }
            Assert.IsTrue(lifted.All(done=>done),"Every vendor should lift the sample above the tray");
            core.ApplyWeatherPreset(WeatherPreset.HeavyRain, false);
            float deadline = Time.realtimeSinceStartup + 15;
            while (market.AtCover < 12 && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.AreEqual(12, market.AtCover);
            // The last arrival can coincide with a break between conversations.
            deadline=Time.realtimeSinceStartup+10;
            while(market.Conversing==0 && Time.realtimeSinceStartup<deadline) yield return null;
            Assert.GreaterOrEqual(market.Conversing,2);
            Assert.AreEqual(0,market.Conversing%2);
            foreach(var sample in samples)
                Assert.That(sample.localPosition.y,Is.EqualTo(.89f).Within(.002f));
            Assert.AreEqual(3,market.ShelteredIn("Mill Hill"));
            Assert.AreEqual(3,market.ShelteredIn("Orchard End"));
            var people = market.GetComponentsInChildren<Transform>().Where(t => t.name.StartsWith("Resident_")).ToArray();
            Assert.AreEqual(12, people.Length);
            var positions = people.Select(t => t.position).ToArray();
            core.ApplyWeatherPreset(WeatherPreset.Clear, false);
            yield return new WaitForSeconds(1.5f);
            Assert.IsFalse(market.SeekingShelter);
            Assert.AreEqual(0,market.Conversing);
            for (int i = 0; i < people.Length; i++)
                Assert.Greater(Vector3.Distance(people[i].position,positions[i]),0.5f);

            core.ApplyWeatherPreset(WeatherPreset.Windy, false);
            deadline=Time.realtimeSinceStartup+15;
            while(market.AtCover<12 && Time.realtimeSinceStartup<deadline) yield return null;
            Assert.AreEqual(12, market.AtCover, "Gale shelter");
            core.ApplyWeatherPreset(WeatherPreset.DenseFog, false);
            yield return new WaitForSeconds(1.5f);
            Assert.IsFalse(market.SeekingShelter);
            Assert.AreEqual(0,market.Conversing);
            core.SetTimeOfDay(22);
            deadline=Time.realtimeSinceStartup+15;
            while(market.AtCover<12 && Time.realtimeSinceStartup<deadline) yield return null;
            Assert.AreEqual(12,market.AtCover,"Closing time");
            Assert.AreEqual(0,market.Conversing);
        }
    }
}
#endif
