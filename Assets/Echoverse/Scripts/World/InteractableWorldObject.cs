using System;
using System.Collections.Generic;
using UnityEngine;

namespace Echoverse.World
{
    public enum WorldObjectCategory
    {
        Mechanical,
        Structure,
        TreeOrVegetation,
        RockfallOrTerrain,
        FireOrHearth,
        WatercraftOrProp,
        Wildlife,
        RegionAnchor
    }

    public sealed class InteractableWorldObject : MonoBehaviour
    {
        public static readonly List<InteractableWorldObject> All = new List<InteractableWorldObject>();

        [SerializeField] private string objectId;
        [SerializeField] private string displayName;
        [SerializeField] private WorldObjectCategory category;
        [SerializeField] private WorldRegionId region;
        [TextArea] [SerializeField] private string summary;

        private Func<Dictionary<string, string>> _stateProvider;
        private Func<string[]> _actionListProvider;

        public string ObjectId => string.IsNullOrEmpty(objectId) ? gameObject.name : objectId;
        public string DisplayName => string.IsNullOrEmpty(displayName) ? gameObject.name : displayName;
        public WorldObjectCategory Category => category;
        public WorldRegionId Region => region;
        public string Summary => summary;

        private void OnEnable()
        {
            if (!All.Contains(this)) All.Add(this);
        }

        private void OnDisable()
        {
            All.Remove(this);
        }

        public void Configure(
            string id,
            string title,
            WorldObjectCategory cat,
            WorldRegionId reg,
            string desc,
            Func<Dictionary<string, string>> stateProvider = null,
            Func<string[]> actionsProvider = null)
        {
            objectId = id;
            displayName = title;
            category = cat;
            region = reg;
            summary = desc;
            _stateProvider = stateProvider;
            _actionListProvider = actionsProvider;
        }

        public Dictionary<string, string> ReadLiveState()
        {
            var dict = _stateProvider != null ? _stateProvider() : new Dictionary<string, string>();
            dict["Region"] = WorldRegionCatalog.Get(region).Code + " — " + WorldRegionCatalog.Get(region).Name;
            dict["Category"] = category.ToString();
            return dict;
        }

        public string[] GetRecommendedActionIds()
        {
            if (_actionListProvider != null) return _actionListProvider();
            return Array.Empty<string>();
        }

        public static InteractableWorldObject FindById(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            for (int i = 0; i < All.Count; i++)
            {
                if (All[i] != null && string.Equals(All[i].ObjectId, id, StringComparison.OrdinalIgnoreCase))
                    return All[i];
            }
            return null;
        }
    }
}
