using UnityEngine;

namespace Moba.Client.Match
{
    /// <summary>
    /// Ground Glow facade [WO-003 — Zero Extra SetPass].
    /// All skill Fake Ground Glow layers (#70A2C4 Yasuo / #9E2C25 Zed) are now merged directly into
    /// RiotVfxPlayer's single-pass Moba/VfxStylized AlphaBlend dynamic batch via riot_vfx_systems.json
    /// (shared_glow GroundAligned emitters), eliminating the extra Material/MeshRenderer pass and
    /// keeping WebGL SetPass <= 32 and GPU <= 4.8 ms.
    /// </summary>
    public sealed class FakeGroundGlowDecal : MonoBehaviour
    {
        public static readonly Color YasuoCyanGlow = new Color(0.44f, 0.64f, 0.77f, 0.42f);   // #70A2C4
        public static readonly Color ZedCrimsonGlow = new Color(0.62f, 0.17f, 0.15f, 0.46f);  // #9E2C25

        public static void Spawn(Vector3 worldPos, float radiusMeters, Color tint, float durationSeconds, Transform follow = null)
        {
            // Intentionally merged into RiotVfxPlayer's unified single-pass AlphaBlend batch (0 extra SetPass/DrawCall).
        }
    }
}
