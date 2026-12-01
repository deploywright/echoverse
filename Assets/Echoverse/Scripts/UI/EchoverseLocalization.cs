using System.Collections.Generic;

namespace Echoverse.UI
{
    public enum EchoverseLanguage
    {
        English = 0
    }

    /// <summary>
    /// Centralized localization table keeping UI strings decoupled from simulation and presentation logic.
    /// Currently serves clean English desktop copy with localization keys ready for future expansion.
    /// </summary>
    public static class EchoverseLocalization
    {
        private static readonly Dictionary<string, string> English = new Dictionary<string, string>
        {
            { "app.title", "ECHOVERSE" },
            { "app.subtitle", "Environmental Simulation Slice" },
            { "mode.sandbox", "Sandbox" },
            { "mode.scenario", "Scenario" },
            { "tab.voice", "Voice" },
            { "tab.soundscape", "Soundscape" },
            { "tab.manual", "Manual" },
            { "inspector.title", "ENVIRONMENT INSPECTOR" },
            { "causal.title", "CAUSAL EXPLANATION" },
            { "timeline.title", "EVENT TIMELINE" },
            { "presentation.enter", "Presentation" },
            { "presentation.exit", "Exit Presentation" }
        };

        public static string Get(string key)
        {
            return English.TryGetValue(key, out string value) ? value : key;
        }
    }
}
