using UnityEngine;

namespace RicochetReaper
{
    /// <summary>
    /// Fast analytical height sampler matching Citadel_CoreArena (y=0),
    /// 4 smooth ramps (N/E/S/W), and elevated outer terrace ring (y=3.2m)!
    /// </summary>
    public static class ArenaHeightSampler
    {
        public const float CoreRadius = 18.2f;
        public const float TerraceHeight = 3.2f;
        public const float RampHalfWidth = 3.65f;
        public const float RampEndRadius = 23.6f;

        public static float SampleFloorHeight(Vector3 pos)
        {
            float r = Mathf.Sqrt(pos.x * pos.x + pos.z * pos.z);
            if (r <= 17.5f) return 0f;
            if (r >= RampEndRadius) return TerraceHeight;

            float ax = Mathf.Abs(pos.x), az = Mathf.Abs(pos.z);
            bool onNS = ax <= RampHalfWidth && az >= 17.5f && az <= RampEndRadius;
            bool onEW = az <= RampHalfWidth && ax >= 17.5f && ax <= RampEndRadius;
            if (onNS || onEW)
            {
                float d = onNS ? az : ax;
                float t = Mathf.Clamp01((d - 17.5f) / (RampEndRadius - 17.5f));
                return t * TerraceHeight;
            }
            return r > CoreRadius ? TerraceHeight : 0f;
        }
    }
}
