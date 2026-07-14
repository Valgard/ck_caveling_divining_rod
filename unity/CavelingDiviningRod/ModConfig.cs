using ModSettingsMenu.Settings;

namespace CavelingDiviningRod
{
    /// <summary>
    /// Mod configuration adapter. The three player-facing knobs — `radius`,
    /// `maxArrows`, `arrowBaseScale` — are now live in-game settings, read from Mod
    /// Settings Menu `SettingHandle`s (bound once in CavelingDiviningRodMod.Init via
    /// Bind). The remaining fields (distance-lerp endpoints, ring placement, scan
    /// throttle) stay hardcoded: fine cosmetic/perf tuning, not menu material. The
    /// singleton shape (ModConfig.Instance.field) is preserved so the scanner and
    /// renderer read the same members unchanged (field -> property is source-compatible).
    /// </summary>
    internal sealed class ModConfig
    {
        // Live handles set once by CavelingDiviningRodMod.Init via Bind(); null only in the
        // brief pre-Bind window at mod load -> the hardcoded defaults below apply. Defensive:
        // the scanner/renderer run during gameplay, strictly after Bind, and the framework is
        // a hard dependency (never absent).
        private SettingHandle<bool> _enabledHandle;
        private SettingHandle<float> _radiusHandle;
        private SettingHandle<int> _maxArrowsHandle;
        private SettingHandle<float> _arrowScaleHandle;

        public void Bind(SettingHandle<bool> enabled, SettingHandle<float> radius,
            SettingHandle<int> maxArrows, SettingHandle<float> arrowScale)
        {
            _enabledHandle = enabled;
            _radiusHandle = radius;
            _maxArrowsHandle = maxArrows;
            _arrowScaleHandle = arrowScale;
        }

        // Master switch (default true). When false the radar renders nothing and the rod is not craftable.
        public bool enabled => _enabledHandle != null ? _enabledHandle.Value : true;

        // Scan radius in world tiles. ~1-2 screens; sweet-spot between
        // "redundant with line of sight" and "background noise". Slider [10..60].
        public float radius => _radiusHandle != null ? _radiusHandle.Value : 30f;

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
        // lerp (cf. scaleNear/scaleFar). 1.0 = raw sprite size. Slider [0.5..2.0].
        public float arrowBaseScale => _arrowScaleHandle != null ? _arrowScaleHandle.Value : 1f;

        // Scan throttle: how often DigSpotScanner.Tick() re-queries the
        // ECS world for in-radius spots. Bearing/render runs every frame
        // regardless. 15 frames at 60 Hz ≈ 0.25 s.
        public int scanIntervalFrames = 15;

        // UI declutter: at most N nearest spots get an arrow. The 30-tile
        // radius can hold 15+ spots in dense cave biomes — too many arrows
        // turn the ring into visual noise. 5 keeps the player oriented to
        // the closest opportunities without over-painting the HUD. Stepper [1..15].
        public int maxArrows => _maxArrowsHandle != null ? _maxArrowsHandle.Value : 5;

        private static readonly ModConfig _instance = new ModConfig();
        public static ModConfig Instance => _instance;
    }
}
