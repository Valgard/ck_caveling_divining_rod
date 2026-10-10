using PugMod;
using UnityEngine;

namespace CavelingDiviningRod
{
    /// <summary>
    /// Once per process, after the database conversion: checks that the converted database holds the rod under its
    /// fixed ObjectID, alone, and only then logs <c>[CavelingDiviningRod] ObjectID CavelingDiviningRod = &lt;id&gt;</c>.
    /// Comparing that line between client and server logs is the multiplayer check.
    /// </summary>
    internal static class ObjectIdVerifier
    {
        private const float NotReadyWarningSeconds = 120f;

        private static bool _done;
        private static bool _warnedNotReady;
        private static float _firstPoll = -1f;

        /// <summary>Set by EarlyInit when the rod got a data block; nothing to verify otherwise.</summary>
        public static bool RodRegistered { get; set; }

        /// <summary>Call every frame from <c>IMod.Update</c>; does nothing once the check has run.</summary>
        public static void Poll()
        {
            if (_done)
                return;
            if (!RodRegistered)
            {
                _done = true;
                return;
            }
            if (_firstPoll < 0f)
                _firstPoll = Time.realtimeSinceStartup;

            // Not ObjectIDLookup and not GetObjectID: they hold our seed from EarlyInit on and would echo it whatever
            // the conversion did. ObjectProperties is assigned by the startup conversion (ECSManager.Init,
            // Pug.Other:2560 on 1.3.0.6), and its "name" entries sit at the index the converter actually used.
            var properties = API.Authoring.ObjectProperties;
            if (properties == null)
            {
                if (!_warnedNotReady && Time.realtimeSinceStartup - _firstPoll > NotReadyWarningSeconds)
                {
                    _warnedNotReady = true;
                    Debug.LogWarning(
                        $"[CavelingDiviningRod] Object database not ready after {NotReadyWarningSeconds:0} s; the rod's ObjectID is not verified yet, still waiting"
                    );
                }
                return;
            }
            _done = true;

            try
            {
                Verify(properties);
            }
            catch (System.Exception e)
            {
                Debug.LogError($"[CavelingDiviningRod] ObjectID verification threw; the result is unknown: {e}");
            }
        }

        private static void Verify(Pug.Properties.PropertyLookup.Enum<ObjectID> properties)
        {
            const string name = ObjectIdSeeder.RodName;
            var id = API.Authoring.GetObjectID(name);
            if (id == ObjectID.None)
            {
                Debug.LogError($"[CavelingDiviningRod] {name} has no ObjectID after the database conversion");
                return;
            }

            bool ok = true;
            if ((int)id != ObjectIdSeeder.RodObjectId)
            {
                ok = false;
                Debug.LogError(
                    $"[CavelingDiviningRod] ObjectID {name} = {(int)id}, not its fixed {ObjectIdSeeder.RodObjectId}; client and server may disagree"
                );
            }

            if (!properties.TryGetPropertyString(id, "name", out string converted))
            {
                ok = false;
                Debug.LogError($"[CavelingDiviningRod] The converted database has no object under ObjectID {(int)id}; {name} was converted elsewhere");
            }
            else if (converted != name)
            {
                ok = false;
                Debug.LogError($"[CavelingDiviningRod] The converted database holds {converted} under ObjectID {(int)id}, not {name}");
            }

            // A collision is otherwise silent: the database merges duplicate ObjectIDs.
            var lookup = ObjectIdSeeder.Lookup();
            if (lookup == null)
            {
                ok = false;
            }
            else
            {
                foreach (var pair in lookup)
                {
                    if (pair.Value == id && pair.Key != name)
                    {
                        ok = false;
                        Debug.LogError($"[CavelingDiviningRod] ObjectID {(int)id} of {name} is also held by {pair.Key}; the two objects collide");
                    }
                }
            }

            if (!VerifyRecipe(name, id))
                ok = false;

            // Logged only for an id the converted database confirms, so client and server lines can be compared.
            if (ok)
                Debug.Log($"[CavelingDiviningRod] ObjectID {name} = {(int)id}");
        }

        // The managed snapshot is built before the conversion and is what other mods (Item Browser) read.
        private static bool VerifyRecipe(string name, ObjectID id)
        {
            var info = PugDatabase.GetObjectInfo(id);
            if (info == null)
            {
                Debug.LogError($"[CavelingDiviningRod] {name} (ObjectID {(int)id}) is missing from the managed object database");
                return false;
            }
            if (info.requiredObjectsToCraft == null)
                return true;

            bool ok = true;
            foreach (var ingredient in info.requiredObjectsToCraft)
            {
                if (ingredient.objectID == ObjectID.None)
                {
                    ok = false;
                    Debug.LogError($"[CavelingDiviningRod] {name}: the managed database holds a recipe ingredient with ObjectID None");
                }
                else if (PugDatabase.GetObjectInfo(ingredient.objectID) == null)
                {
                    ok = false;
                    Debug.LogError($"[CavelingDiviningRod] {name}: recipe ingredient {ingredient.objectID} has no entry in the managed database");
                }
            }
            return ok;
        }
    }
}
