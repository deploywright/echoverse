using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Echoverse.World
{
    public enum CapabilityParamType
    {
        Float,
        Bool,
        EnumString,
        TargetId
    }

    [Serializable]
    public sealed class CapabilityParameterSpec
    {
        public string Name;
        public CapabilityParamType ParamType;
        public float MinValue;
        public float MaxValue;
        public string DefaultValue;
        public string Unit;
        public string[] EnumOptions;
    }

    [Serializable]
    public sealed class WorldCapabilityDefinition
    {
        public string CapabilityId;
        public string DisplayName;
        public string SystemCategory;
        public string Description;
        public string Preconditions;
        public CapabilityParameterSpec[] Parameters;
    }

    [Serializable]
    public sealed class WorldActionRequest
    {
        public string CapabilityId;
        public string TargetId;
        public float Value;
        public float SecondaryValue;
        public bool Flag;
        public string Option;
    }

    [Serializable]
    public sealed class WorldActionResult
    {
        public bool Success;
        public string ErrorCode;
        public string Message;
        public string CausalSummary;
        public string[] AffectedSystems;
    }

    /// <summary>
    /// Data-driven registry discovering and executing all 16-system world actions cleanly.
    /// Zero AI dependencies; structured for UI, Scenarios, Tests, Developer inspection, and future intelligence layers.
    /// </summary>
    public sealed class WorldCapabilityRegistry
    {
        private readonly Dictionary<string, WorldCapabilityDefinition> _definitions = new Dictionary<string, WorldCapabilityDefinition>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, Func<WorldActionRequest, WorldActionResult>> _handlers = new Dictionary<string, Func<WorldActionRequest, WorldActionResult>>(StringComparer.OrdinalIgnoreCase);

        public IReadOnlyCollection<WorldCapabilityDefinition> Capabilities => _definitions.Values;

        public void Register(WorldCapabilityDefinition def, Func<WorldActionRequest, WorldActionResult> handler)
        {
            if (def == null || string.IsNullOrEmpty(def.CapabilityId) || handler == null) return;
            _definitions[def.CapabilityId] = def;
            _handlers[def.CapabilityId] = handler;
        }

        public bool TryGet(string capabilityId, out WorldCapabilityDefinition def)
            => _definitions.TryGetValue(capabilityId ?? string.Empty, out def);

        public WorldActionResult Execute(WorldActionRequest request)
        {
            if (request == null || string.IsNullOrEmpty(request.CapabilityId))
            {
                return Reject("INVALID_REQUEST", "WorldActionRequest or CapabilityId is null/empty.");
            }

            if (!_definitions.TryGetValue(request.CapabilityId, out var def) ||
                !_handlers.TryGetValue(request.CapabilityId, out var handler))
            {
                return Reject("UNKNOWN_CAPABILITY", $"Capability '{request.CapabilityId}' is not registered.");
            }

            // Validate enum option if defined
            var enumParam = def.Parameters?.FirstOrDefault(p => p.ParamType == CapabilityParamType.EnumString);
            if (enumParam != null && !string.IsNullOrEmpty(request.Option) && enumParam.EnumOptions != null && enumParam.EnumOptions.Length > 0)
            {
                bool matched = enumParam.EnumOptions.Any(o => string.Equals(o, request.Option, StringComparison.OrdinalIgnoreCase));
                if (!matched)
                {
                    return Reject("INVALID_OPTION", $"Invalid option '{request.Option}' for '{request.CapabilityId}'. Valid options: {string.Join(", ", enumParam.EnumOptions)}.");
                }
            }

            return handler(request);
        }

        public WorldActionResult[] ExecuteBatch(IEnumerable<WorldActionRequest> batch)
        {
            var list = new List<WorldActionResult>();
            if (batch == null) return list.ToArray();
            foreach (var r in batch) list.Add(Execute(r));
            return list.ToArray();
        }

        public string ExportSchemaJson()
        {
            var wrapper = new CapabilitySchemaCollection { Items = _definitions.Values.ToArray() };
            return JsonUtility.ToJson(wrapper, true);
        }

        public static WorldActionResult Ok(string message, string causalSummary, params string[] systems)
        {
            return new WorldActionResult
            {
                Success = true,
                ErrorCode = string.Empty,
                Message = message,
                CausalSummary = causalSummary,
                AffectedSystems = systems ?? Array.Empty<string>()
            };
        }

        public static WorldActionResult Reject(string code, string message)
        {
            return new WorldActionResult
            {
                Success = false,
                ErrorCode = code,
                Message = message,
                CausalSummary = string.Empty,
                AffectedSystems = Array.Empty<string>()
            };
        }

        [Serializable]
        private sealed class CapabilitySchemaCollection
        {
            public WorldCapabilityDefinition[] Items;
        }
    }
}
