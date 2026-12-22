using System;
using System.IO;
using UnityEngine;
using Echoverse.Tools;

namespace AgentInspect
{
    public static class RegisterArchive
    {
        public static string RegisterPreFixBugs()
        {
            var items = new (string src, string sub, string name, string cat, string desc)[]
            {
                ("Screenshots/ProfessionalWorld/04_PreFixInspection/15_ValleyOverview.png", "02_VisualBugs",
                 "20261208_010920_VISUAL_ORIGINAL_GorgeWallSlabsBlockingLakeAndValley_7b77a40.png", "VISUAL",
                 "Pre-fix ValleyOverview capture showing colossal jagged GorgeWall rock slabs sprawling across central valley, overlapping Highland Lake and Campsite, with bare conifer sticks."),
                ("Screenshots/ProfessionalWorld/04_PreFixInspection/05_HighlandLakeDock.png", "02_VisualBugs",
                 "20261208_010920_VISUAL_ORIGINAL_HighlandLakeShatteredGorgeClip_7b77a40.png", "VISUAL",
                 "Pre-fix Highland Lake dock capture showing giant backface-culled GorgeWall slab protruding across the lake and floating rock shards."),
                ("Screenshots/ProfessionalWorld/04_PreFixInspection/17_InnCloseUp.png", "03_PhysicsFails",
                 "20261208_011013_PHYSICS_ORIGINAL_HorseSpawnedInsideInnWall_7b77a40.png", "PHYSICS",
                 "Pre-fix Settlement capture showing Horse_Rideable spawned inside Building_Inn porch/wall at (83,-64), causing roof-snap Y=21.503 and 0.0f unmounted walk speed."),
                ("Screenshots/ProfessionalWorld/04_PreFixInspection/01_Settlement3P.png", "04_AnimationFails",
                 "20261208_010920_ANIMATION_ORIGINAL_HikerIdleAPose_7b77a40.png", "ANIMATION",
                 "Pre-fix Settlement 3P capture showing Explorer idle stance stuck in wide A-pose arms and patchy dark grass clumps."),
                ("Screenshots/ProfessionalWorld/04_PreFixInspection/10_WaterfallGorge.png", "02_VisualBugs",
                 "20261208_010941_VISUAL_ORIGINAL_WaterfallStoneBlockAndGorgeShells_7b77a40.png", "VISUAL",
                 "Pre-fix Waterfall Gorge capture showing blocky stone abutment sitting on waterfall crest, backface-culled cliff shells, and unassigned waterfallImpactPool.")
            };

            var rec = DevFootageRecorder.EnsureInstance();
            foreach (var it in items)
            {
                string dstDir = Path.Combine("DevelopmentFootage", it.sub);
                Directory.CreateDirectory(dstDir);
                string dst = Path.Combine(dstDir, it.name);
                if (!File.Exists(dst))
                {
                    File.Copy(it.src, dst, false);
                    rec.AppendIndexRow(dst, it.cat, "ORIGINAL", it.desc,
                        durationText: "N/A (Still)", resolutionText: "1920x1080", frameRateText: "N/A (Still)");
                }
            }
            if (Application.isEditor && !Application.isPlaying)
                UnityEngine.Object.DestroyImmediate(rec.gameObject);
            return "Registered 5 pre-fix captures";
        }
    }
}
