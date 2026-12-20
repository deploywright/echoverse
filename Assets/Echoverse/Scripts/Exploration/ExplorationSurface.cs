using Echoverse.World;
using UnityEngine;

namespace Echoverse.Exploration
{
    public sealed class ExplorationSurface : MonoBehaviour
    {
        public Terrain terrain;
        public float waterHeight;

        public static float GroundAt(ExplorationSurface surface, Vector3 position)
        {
            return surface != null && surface.terrain != null
                ? surface.terrain.SampleHeight(position) + surface.terrain.transform.position.y
                : WorldTopology.SampleHeight(position.x, position.z);
        }

        public static bool TryWaterAt(ExplorationSurface surface, Vector3 position, out float height)
        {
            if (surface == null || surface.terrain == null)
                return WorldTopology.IsInRiverOrLakeWater(position.x, position.z, out height);

            height = surface.waterHeight;
            Vector3 local = position - surface.terrain.transform.position;
            Vector3 size = surface.terrain.terrainData.size;
            return local.x >= 0f && local.x <= size.x && local.z >= 0f && local.z <= size.z &&
                GroundAt(surface, position) < height;
        }

        public static Vector3 ClampToGroundArea(ExplorationSurface surface, Vector3 position, float legacyMargin)
        {
            if (surface == null || surface.terrain == null)
            {
                float limit = WorldTopology.HalfSize - legacyMargin;
                position.x = Mathf.Clamp(position.x, -limit, limit);
                float north = LivingValley.HasPass ? WorldTopology.NorthLimit - legacyMargin : limit;
                position.z = Mathf.Clamp(position.z, -limit, north);
                return position;
            }

            Vector3 start = surface.terrain.transform.position;
            Vector3 end = start + surface.terrain.terrainData.size;
            position.x = Mathf.Clamp(position.x, start.x + 1f, end.x - 1f);
            position.z = Mathf.Clamp(position.z, start.z + 1f, end.z - 1f);
            return position;
        }
    }
}
