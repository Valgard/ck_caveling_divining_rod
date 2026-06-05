namespace CavelingDiviningRod
{
    /// <summary>
    /// Mod configuration. V1 ships with hardcoded values because Pugstorm's
    /// RoslynCSharp sandbox blocks System.IO by default. The singleton API
    /// shape (ModConfig.Instance.radius, .alphaNear, etc.) is preserved so
    /// a future file-backed or CoreLib-config-menu loader can drop in
    /// without changing consumers.
    /// </summary>
    internal sealed class ModConfig
    {
        // Scan radius in world tiles. ~1–2 screens; sweet-spot between
        // "redundant with line of sight" and "background noise".
        public float radius = 30f;

        // Distance encoding: linear lerp from "near" to "far" on both
        // alpha (visibility) and scale (size). Linear (not inverse-square)
        // keeps far-edge arrows still visible.
        public float alphaNear = 1.0f;
        public float alphaFar = 0.4f;
        public float scaleNear = 1.0f;
        public float scaleFar = 0.6f;

        // Scan throttle: how often DigSpotScanner.Tick() re-queries the
        // ECS world for in-radius spots. Bearing/render runs every frame
        // regardless. 15 frames at 60 Hz ≈ 0.25 s.
        public int scanIntervalFrames = 15;

        private static readonly ModConfig _instance = new ModConfig();
        public static ModConfig Instance => _instance;
    }
}
