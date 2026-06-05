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
        public void Initialize()
        {
            var world = World.DefaultGameObjectInjectionWorld;
            if (world == null)
            {
                Debug.LogWarning("[CavelingDiviningRod] DigSpotScanner.Initialize: DefaultGameObjectInjectionWorld is null");
                return;
            }

            // DiggableCD: cheap archetype pre-filter (eliminates non-diggable
            // entities before any per-entity work).
            // ObjectDataCD: carries objectID for the six DiggingSpot* variants.
            // LocalTransform: standard DOTS position (float3).
            // See spike-3 Layer 4 for component choice rationale.
            _query = world.EntityManager.CreateEntityQuery(
                ComponentType.ReadOnly<DiggableCD>(),
                ComponentType.ReadOnly<ObjectDataCD>(),
                ComponentType.ReadOnly<LocalTransform>()
            );

            _initialized = true;
            Debug.Log("[CavelingDiviningRod] DigSpotScanner initialized");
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

        private void Scan(float3 playerPos)
        {
            var world = World.DefaultGameObjectInjectionWorld;
            if (world == null) return;

            var em = world.EntityManager;
            float radiusSq = ModConfig.Instance.radius * ModConfig.Instance.radius;

            _nearbySpots.Clear();

            using var entities = _query.ToEntityArray(Allocator.TempJob);
            for (int i = 0; i < entities.Length; i++)
            {
                var objectData = em.GetComponentData<ObjectDataCD>(entities[i]);
                if (!IsDiggingSpot(objectData.objectID)) continue;

                var pos = em.GetComponentData<LocalTransform>(entities[i]).Position;
                float dx = pos.x - playerPos.x;
                float dy = pos.y - playerPos.y;
                if (dx * dx + dy * dy <= radiusSq)
                {
                    _nearbySpots.Add(pos);
                }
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
