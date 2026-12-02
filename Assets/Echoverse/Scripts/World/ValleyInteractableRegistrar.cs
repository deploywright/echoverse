using System.Collections.Generic;
using UnityEngine;

namespace Echoverse.World
{
    /// <summary>
    /// Attaches live runtime state & action providers to all serialized InteractableWorldObjects
    /// so clicking any 3D object works seamlessly in Play Mode and Standalone Builds.
    /// </summary>
    public sealed class ValleyInteractableRegistrar : MonoBehaviour
    {
        private void Start()
        {
            var hub = WorldEngineHub.Instance;
            if (hub == null) return;

            for (int i = 0; i < InteractableWorldObject.All.Count; i++)
            {
                var io = InteractableWorldObject.All[i];
                if (io == null) continue;
                BindById(io, hub);
            }
        }

        private static void BindById(InteractableWorldObject io, WorldEngineHub hub)
        {
            string id = io.ObjectId.ToLowerInvariant();

            if (id.Contains("windmill"))
            {
                io.Configure(io.ObjectId, io.DisplayName, io.Category, io.Region, io.Summary, () =>
                    new Dictionary<string, string>
                    {
                        ["Rotor RPM"] = $"{hub.Core.WindmillRpm:0.0} RPM",
                        ["Wind Speed"] = $"{hub.Core.WindStrength:P0}",
                        ["Obstructed"] = hub.Core.WindmillObstructed ? "Yes (Jammed)" : "No"
                    });
            }
            else if (id.Contains("watermill"))
            {
                io.Configure(io.ObjectId, io.DisplayName, io.Category, io.Region, io.Summary, () =>
                    new Dictionary<string, string>
                    {
                        ["Wheel RPM"] = $"{hub.Core.WaterwheelRpm:0.0} RPM",
                        ["River Flow"] = $"{hub.Core.RiverFlow:0.00}",
                        ["Surface Ice"] = $"{hub.Core.SurfaceIceCoverage:P0}",
                        ["Obstructed"] = hub.Core.WaterwheelObstructed ? "Yes (Jammed)" : "No"
                    });
            }
            else if (id.Contains("water_gate") || id.Contains("watergate"))
            {
                io.Configure(io.ObjectId, io.DisplayName, io.Category, io.Region, io.Summary, () =>
                    new Dictionary<string, string>
                    {
                        ["Gate Opening"] = $"{hub.Core.WaterGateOpening:P0}",
                        ["Lake Level"] = $"{hub.Core.HighlandLakeLevel:P0}",
                        ["Waterfall Flow"] = $"{hub.Core.WaterfallFlow:0.00}"
                    });
            }
            else if (id.Contains("camp_exposed") || id.Contains("campfire"))
            {
                io.Configure(io.ObjectId, io.DisplayName, io.Category, io.Region, io.Summary, () =>
                    new Dictionary<string, string>
                    {
                        ["Status"] = hub.Core.ExposedCampfireLit ? "Burning" : "Extinguished",
                        ["Intensity"] = $"{hub.Core.ExposedCampfireStrength:P0}",
                        ["Shelter"] = "None (Exposed to Rain)",
                        ["Rain"] = $"{hub.Core.RainIntensity:P0}"
                    });
            }
            else if (id.Contains("camp_sheltered") || id.Contains("hearth"))
            {
                io.Configure(io.ObjectId, io.DisplayName, io.Category, io.Region, io.Summary, () =>
                    new Dictionary<string, string>
                    {
                        ["Status"] = hub.Core.ShelteredHearthLit ? "Burning" : "Extinguished",
                        ["Intensity"] = $"{hub.Core.ShelteredHearthStrength:P0}",
                        ["Shelter"] = "Gazebo Roof Protected"
                    });
            }
            else if (id.Contains("bell"))
            {
                io.Configure(io.ObjectId, io.DisplayName, io.Category, io.Region, io.Summary, () =>
                    new Dictionary<string, string>
                    {
                        ["Bell State"] = hub.Core.BellRinging ? "Ringing" : "Resting",
                        ["Village Lights"] = hub.Core.VillageLightsOn ? "On" : "Off"
                    });
            }
            else if (id.Contains("house") || id.Contains("inn") || id.Contains("blacksmith") || id.Contains("door") || id.Contains("shutter"))
            {
                io.Configure(io.ObjectId, io.DisplayName, io.Category, io.Region, io.Summary, () =>
                    new Dictionary<string, string>
                    {
                        ["Doors"] = hub.Core.DoorsOpen ? "Open" : "Closed",
                        ["Shutter Sway"] = $"{hub.Core.ShutterSwayAngle:+0.0;-0.0;0.0} deg",
                        ["Lighting"] = hub.Core.PowerOutageActive ? "Power Outage" : (hub.Core.VillageLightsOn ? "Warm Lit" : "Daytime Off")
                    });
            }
            else if (id.Contains("boat") || id.Contains("canoe") || id.Contains("raft") || id.Contains("barrel"))
            {
                io.Configure(io.ObjectId, io.DisplayName, io.Category, io.Region, io.Summary, () =>
                    new Dictionary<string, string>
                    {
                        ["Buoyancy"] = hub.Core.SurfaceIceCoverage > 0.65f ? "Locked in Surface Ice" : "Floating on Water",
                        ["Current Flow"] = $"{hub.Core.RiverFlow:0.00}",
                        ["Wind"] = $"{hub.Core.WindStrength:P0}"
                    });
            }
            else if (id.Contains("deer") || id.Contains("stag") || id.Contains("fox") || id.Contains("wolf") || id.Contains("stork") || id.Contains("fish"))
            {
                io.Configure(io.ObjectId, io.DisplayName, io.Category, io.Region, io.Summary, () =>
                    new Dictionary<string, string>
                    {
                        ["Fleeing Animals"] = hub.Core.WildlifeFleeingCount.ToString(),
                        ["Sheltered Animals"] = hub.Core.WildlifeShelteredCount.ToString(),
                        ["Time Of Day"] = $"{hub.Core.TimeOfDayHours:0.0}h"
                    });
            }
        }
    }
}
