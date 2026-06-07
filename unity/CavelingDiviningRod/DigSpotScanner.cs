using System.Collections;
using System.Collections.Generic;
using HarmonyLib;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;
using UnityEngine;

namespace CavelingDiviningRod
{
    /// <summary>
    /// Queries the local ECS world for DiggingSpot entities within
    /// ModConfig.Instance.radius of the player. Throttled to
    /// ModConfig.Instance.scanIntervalFrames (default 15) so we don't burn
    /// a full entity query every render frame. The cached List&lt;float3&gt; is
    /// read by ArrowRingRenderer every frame.
    ///
    /// Architecture per spike-3: DiggingSpotCD does not exist (verified via
    /// ILSpy + Compendium). Filter is DiggableCD archetype pre-filter +
    /// per-entity ObjectDataCD.objectID equality against the six dig-spot
    /// ObjectID values (5530, 5532–5536). Position from LocalTransform.
    /// </summary>
    internal sealed class DigSpotScanner
    {
        // Singleton — created by CavelingDiviningRodMod.EarlyInit; null until then.
        public static DigSpotScanner Instance { get; private set; }

        // EntityQuery built once in Initialize() after the ECS world is ready.
        private EntityQuery _query;
        private bool _initialized;

        // Cached result read by ArrowRingRenderer every frame.
        // Updated at most once per scanIntervalFrames.
        public IReadOnlyList<float3> NearbySpots => _nearbySpots;
        private readonly List<float3> _nearbySpots = new List<float3>();

        // Scratch buffer for the per-scan distance sort (avoids GC churn).
        private struct SpotEntry { public float3 Position; public float DistanceSq; }
        private readonly List<SpotEntry> _spotsBuffer = new List<SpotEntry>(32);

        // Frame-throttle state.
        private int _framesSinceLastScan;

        // ----------------------------------------------------------------
        // Lifecycle
        // ----------------------------------------------------------------

        public static void Create()
        {
            Instance = new DigSpotScanner();
        }

        public static void Destroy()
        {
            if (Instance != null)
            {
                Instance._initialized = false;
                Instance._nearbySpots.Clear();
                Instance = null;
            }
        }

        /// <summary>
        /// Builds the EntityQuery. Called from DigSpotScannerInitPatch once
        /// Manager.main.player != null (ECS world fully ready). Must not be
        /// called synchronously inside the Harmony postfix — races ECS world
        /// readiness. See spike-3 Layer 1 for rationale.
        /// </summary>
        // CK runs multiple ECS worlds (Client + Server). DefaultGameObjectInjectionWorld
        // can point at either. We probe World.All for the one with DiggableCD
        // entities and pin to it.
        private World _world;

        public void Initialize()
        {
            World bestWorld = null;
            int bestCount = -1;
            foreach (var w in World.All)
            {
                try
                {
                    using var probeQuery = w.EntityManager.CreateEntityQuery(
                        ComponentType.ReadOnly<DiggableCD>());
                    int n = probeQuery.CalculateEntityCount();
                    Debug.Log($"[CavelingDiviningRod] world '{w.Name}' has {n} DiggableCD entities");
                    if (n > bestCount) { bestCount = n; bestWorld = w; }
                }
                catch (System.Exception e)
                {
                    Debug.LogWarning($"[CavelingDiviningRod] world '{w.Name}' DiggableCD probe failed: {e.Message}");
                }
            }
            if (bestWorld == null)
            {
                Debug.LogWarning("[CavelingDiviningRod] No ECS world available");
                return;
            }
            PinWorld(bestWorld, bestCount, isReprobe: false);
            _initialized = true;
        }

        private void PinWorld(World w, int diggableCount, bool isReprobe)
        {
            _world = w;
            _query = w.EntityManager.CreateEntityQuery(
                ComponentType.ReadOnly<DiggableCD>(),
                ComponentType.ReadOnly<ObjectDataCD>(),
                ComponentType.ReadOnly<LocalTransform>()
            );
            int fullCount = _query.CalculateEntityCount();
            Debug.Log(
                $"[CavelingDiviningRod] {(isReprobe ? "Re-pinned" : "Initial pin")}: " +
                $"world '{w.Name}' DiggableCD={diggableCount}, triple-query={fullCount}");
        }

        private void Reprobe()
        {
            World bestWorld = null;
            int bestCount = -1;
            foreach (var w in World.All)
            {
                try
                {
                    using var q = w.EntityManager.CreateEntityQuery(
                        ComponentType.ReadOnly<DiggableCD>());
                    int n = q.CalculateEntityCount();
                    if (n > bestCount) { bestCount = n; bestWorld = w; }
                }
                catch (System.Exception) { /* ignored */ }
            }
            if (bestWorld == null || bestCount <= 0)
            {
                Debug.Log("[CavelingDiviningRod] Reprobe: no world has DiggableCD entities yet");
                return;
            }
            if (bestWorld == _world)
            {
                Debug.Log($"[CavelingDiviningRod] Reprobe: still pinned to '{_world.Name}' (DiggableCD={bestCount})");
                return;
            }
            PinWorld(bestWorld, bestCount, isReprobe: true);
        }

        // ----------------------------------------------------------------
        // Per-frame entry point (called from CavelingDiviningRodMod.Update)
        // ----------------------------------------------------------------

        /// <summary>
        /// Called every frame from CavelingDiviningRodMod.Update. Re-queries
        /// the ECS world at most once per scanIntervalFrames; in between it
        /// returns the cached list so ArrowRingRenderer always has data.
        /// </summary>
        public void Tick(float3 playerPos)
        {
            if (!_initialized) return;

            _framesSinceLastScan++;
            if (_framesSinceLastScan < ModConfig.Instance.scanIntervalFrames)
                return;

            _framesSinceLastScan = 0;
            Scan(playerPos);
        }

        // ----------------------------------------------------------------
        // ECS scan
        // ----------------------------------------------------------------

        private int _lastSpotCountLogged = -1;
        private int _lastEntityCountLogged = -1;

        private int _scansSinceLastReprobe;

        private void Scan(float3 playerPos)
        {
            if (_world == null) return;

            // Re-probe World.All every ~30 scans (= ~7.5s at 15-frame throttle)
            // if our pinned world is currently empty. The InitPatch fires on
            // OnOccupied which can happen before the world's ECS entities are
            // deserialised; we then pin to a still-empty world and need to
            // switch later.
            if (_query.CalculateEntityCount() == 0)
            {
                _scansSinceLastReprobe++;
                if (_scansSinceLastReprobe >= 30)
                {
                    _scansSinceLastReprobe = 0;
                    Reprobe();
                    if (_world == null) return;
                }
            }
            else
            {
                _scansSinceLastReprobe = 0;
            }

            var em = _world.EntityManager;
            float radiusSq = ModConfig.Instance.radius * ModConfig.Instance.radius;

            _nearbySpots.Clear();
            _spotsBuffer.Clear();
            int totalDiggingSpots = 0;

            using var entities = _query.ToEntityArray(Allocator.TempJob);
            for (int i = 0; i < entities.Length; i++)
            {
                var objectData = em.GetComponentData<ObjectDataCD>(entities[i]);
                if (!IsDiggingSpot(objectData.objectID)) continue;
                totalDiggingSpots++;

                var pos = em.GetComponentData<LocalTransform>(entities[i]).Position;
                // CK top-down is XZ plane; y is height (=0 for ground entities).
                // See memory: project-corekeeper-xz-plane-coords.
                float dx = pos.x - playerPos.x;
                float dz = pos.z - playerPos.z;
                float distSq = dx * dx + dz * dz;
                if (distSq <= radiusSq)
                {
                    _spotsBuffer.Add(new SpotEntry { Position = pos, DistanceSq = distSq });
                }
            }

            // Trim to N nearest. For small N (default 5) a sort is cheap; if
            // _spotsBuffer.Count is small enough we sort the whole thing.
            int maxArrows = ModConfig.Instance.maxArrows;
            if (_spotsBuffer.Count > maxArrows)
            {
                _spotsBuffer.Sort((a, b) => a.DistanceSq.CompareTo(b.DistanceSq));
                for (int i = 0; i < maxArrows; i++) _nearbySpots.Add(_spotsBuffer[i].Position);
            }
            else
            {
                for (int i = 0; i < _spotsBuffer.Count; i++) _nearbySpots.Add(_spotsBuffer[i].Position);
            }

            // Log on state change: query-entity-count + nearby-count.
            if (totalDiggingSpots != _lastEntityCountLogged || _nearbySpots.Count != _lastSpotCountLogged)
            {
                _lastEntityCountLogged = totalDiggingSpots;
                _lastSpotCountLogged = _nearbySpots.Count;
                UnityEngine.Debug.Log($"[CavelingDiviningRod] Scan: archetype-entities={entities.Length}, dig-spots-total={totalDiggingSpots}, in-radius={_nearbySpots.Count}");
            }
        }

        // ----------------------------------------------------------------
        // ObjectID filter — six dig-spot variants, verified spike-3 Layer 2
        // ObjectID.DiggingSpot          = 5530 (generic / default biome)
        // ObjectID.DiggingSpotNature    = 5532
        // ObjectID.DiggingSpotSea       = 5533
        // ObjectID.DiggingSpotDesert    = 5534
        // ObjectID.DiggingSpotLava      = 5535
        // ObjectID.DiggingSpotExcavation= 5536
        // ----------------------------------------------------------------

        private static bool IsDiggingSpot(ObjectID id)
        {
            return id == ObjectID.DiggingSpot
                || id == ObjectID.DiggingSpotNature
                || id == ObjectID.DiggingSpotSea
                || id == ObjectID.DiggingSpotDesert
                || id == ObjectID.DiggingSpotLava
                || id == ObjectID.DiggingSpotExcavation;
        }
    }

    // ----------------------------------------------------------------
    // Init patch — wires the scanner's Initialize() to the ECS-ready anchor.
    // Pattern from ItemChecklist ItemCatalogWorldLoadHook.cs (spike-3 Layer 1).
    // ----------------------------------------------------------------

    [HarmonyPatch(typeof(PlayerController), nameof(PlayerController.OnOccupied))]
    internal static class DigSpotScannerInitPatch
    {
        [HarmonyPostfix]
        private static void Postfix(PlayerController __instance)
        {
            if (!__instance.isLocal) return;
            if (DigSpotScanner.Instance == null) return;

            __instance.StartCoroutine(InitWhenReady());
        }

        private static IEnumerator InitWhenReady()
        {
            yield return new WaitUntil(() => Manager.main != null && Manager.main.player != null);
            DigSpotScanner.Instance?.Initialize();
        }
    }
}
