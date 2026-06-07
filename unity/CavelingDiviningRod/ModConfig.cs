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

        // World-unit radius from the HUD root (= player screen-anchor) to
        // where arrows sit on the ring. CK uiCamera is orthographic at
        // orthographicSize 8.4375 (16:9 → 30x16.875 world units), so 4f is
        // ≈ 1/4 of the visible height — close enough to read as "around the
        // player" without overlapping body sprite.
        public float ringWorldRadius = 4f;

        // Base scale multiplier applied to every arrow before the distance
        // lerp (cf. scaleNear/scaleFar). 1.0 = raw sprite size. Adjust if
        // you want all arrows uniformly bigger/smaller.
        public float arrowBaseScale = 1f;

        // Scan throttle: how often DigSpotScanner.Tick() re-queries the
        // ECS world for in-radius spots. Bearing/render runs every frame
        // regardless. 15 frames at 60 Hz ≈ 0.25 s.
        public int scanIntervalFrames = 15;

        // UI declutter: at most N nearest spots get an arrow. The 30-tile
        // radius can hold 15+ spots in dense cave biomes — too many arrows
        // turn the ring into visual noise. 5 keeps the player oriented to
        // the closest opportunities without over-painting the HUD.
        public int maxArrows = 5;

        private static readonly ModConfig _instance = new ModConfig();
        public static ModConfig Instance => _instance;
    }
}
