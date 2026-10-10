using System;
using System.Collections.Generic;
using PugMod;
using UnityEngine;

namespace CavelingDiviningRod
{
    /// <summary>
    /// Gives the rod the same ObjectID in every process by putting a fixed id into the game's name-to-ObjectID lookup
    /// before the database conversion, and gives its data block a fixed address.
    /// </summary>
    /// <remarks>
    /// The conversion numbers modded objects with a counter in database order, and the order follows data-block
    /// addresses, which CoreLib's workbench blocks draw at random per process. A client and a dedicated server could
    /// therefore number the rod differently, and a craft, which sends the ObjectID, was refused. An id already in
    /// <c>ModAPIAuthoring.ObjectIDLookup</c> becomes the object's preferred index and bypasses the counter; the
    /// converter only TryAdds. Mechanism and measurement: Complete Tools, ADR 001, whose seeder this follows.
    /// </remarks>
    internal static class ObjectIdSeeder
    {
        public const string RodName = "CavelingDiviningRod";

        /// <summary>
        /// The rod's ObjectID. Above Complete Tools' reserved 50000–59999 and far above the counter, which starts at
        /// 32768 and grows by one per modded object. Never change it: client and server of different mod versions
        /// would disagree. Saved rods are not affected by the move from a counter id, because saves remap modded
        /// objects by name.
        /// </summary>
        public const int RodObjectId = 60001;

        /// <summary>The game's lookup, or null (logged) if the authoring API is not the expected type.</summary>
        public static Dictionary<string, ObjectID> Lookup()
        {
            var lookup = (API.Authoring as ModAPIAuthoring)?.ObjectIDLookup;
            if (lookup == null)
                Debug.LogError(
                    "[CavelingDiviningRod] API.Authoring is not a ModAPIAuthoring; the rod's ObjectID cannot be fixed and may differ between client and server"
                );
            return lookup;
        }

        /// <summary>
        /// A stable, non-empty data-block address: two FNV-1a 64-bit hashes of <c>"CavelingDiviningRod/" + name</c>
        /// with different offset bases. The random-address overload would also shift every other mod's counter ids.
        /// </summary>
        public static DataBlockAddress AddressFor(string objectName)
        {
            string key = "CavelingDiviningRod/" + objectName;
            return new DataBlockAddress(Fnv1a(key, unchecked((long)14695981039346656037UL)), Fnv1a(key, 0x5bd1e9955bd1e995L));
        }

        /// <summary>Call from <c>IMod.EarlyInit</c>, after the rod's data block is registered.</summary>
        public static void SeedRod(ObjectAuthoring rod)
        {
            var lookup = Lookup();
            if (lookup == null)
                return;

            var id = (ObjectID)RodObjectId;
            if (lookup.TryGetValue(RodName, out var existing))
            {
                if (existing != id)
                    Debug.LogError(
                        $"[CavelingDiviningRod] {RodName} is already mapped to ObjectID {(int)existing}, not its fixed {RodObjectId}; client and server may disagree"
                    );
            }
            else
            {
                // Only other mods' seeds are in the lookup this early. Seeding a taken id would merge both objects in
                // the database and break the other mod's item too; left to the counter, the rod keeps working and
                // risks a client/server mismatch only, which ObjectIdVerifier reports.
                string holder = null;
                foreach (var pair in lookup)
                {
                    if (pair.Value == id)
                    {
                        holder = pair.Key;
                        break;
                    }
                }
                if (holder != null)
                    Debug.LogError(
                        $"[CavelingDiviningRod] ObjectID {RodObjectId} is already seeded for {holder}; not seeding it, so the game numbers the rod and client and server may disagree"
                    );
                else
                    lookup[RodName] = id;
            }

            SeedIngredients(lookup, rod);
        }

        /// <summary>
        /// Maps the vanilla ingredient names of the rod's recipe to their ObjectIDs. The game snapshots each block
        /// prefab's managed ObjectInfo before the conversion has added vanilla names to the lookup and resolves
        /// ingredients by name there, so a seeded item would otherwise carry ObjectID.None ingredients in the managed
        /// database (Item Browser threw on exactly that). The value is the one the converter adds later.
        /// </summary>
        private static void SeedIngredients(Dictionary<string, ObjectID> lookup, ObjectAuthoring rod)
        {
            var item = rod.GetComponent<InventoryItemAuthoring>();
            if (item == null || item.requiredObjectsToCraft == null)
                return;

            foreach (var ingredient in item.requiredObjectsToCraft)
            {
                string name = ingredient.objectName;
                if (string.IsNullOrEmpty(name))
                {
                    Debug.LogError($"[CavelingDiviningRod] A recipe ingredient of {RodName} has no object name; the recipe would be unresolved");
                    continue;
                }
                if (lookup.ContainsKey(name))
                    continue;
                if (Enum.TryParse(name, out ObjectID id) && id != ObjectID.None)
                    lookup.Add(name, id);
                else
                    Debug.LogError($"[CavelingDiviningRod] Ingredient {name} of {RodName} is not a known ObjectID; the recipe would be unresolved");
            }
        }

        private static long Fnv1a(string text, long offsetBasis)
        {
            const long prime = 0x100000001b3L;
            long hash = offsetBasis;
            foreach (char c in text)
            {
                hash ^= c;
                hash = unchecked(hash * prime);
            }
            return hash;
        }
    }
}
