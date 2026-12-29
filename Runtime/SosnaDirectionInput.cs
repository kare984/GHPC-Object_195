using System.Collections.Generic;
using System.Reflection;
using GHPC.Player;
using GHPC.Weapons;
using HarmonyLib;
using UnityEngine;

namespace Kare.Object195
{
    // PlayerInput also dispatches zero deltas. When that happens before
    // Update, WorldPoint input consumes the previous frame's world position.
    [HarmonyPatch]
    internal static class SosnaDirectionInput
    {
        static readonly AccessTools.FieldRef<FireControlSystem, Vector3> Point = AccessTools.FieldRefAccess<FireControlSystem, Vector3>("<AimPoint>k__BackingField");
        static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(FireControlSystem), nameof(FireControlSystem.AdjustAimByRatio));
            yield return AccessTools.Method(typeof(FireControlSystem), nameof(FireControlSystem.AdjustAimByDegrees));
        }

        static void Prefix(FireControlSystem __instance, float __1)
        {
            var system = __instance;
            bool pitching = Mathf.Abs(__1) > .000001f;
            if (!system.StabsActive || (system.ActiveDeltaD && !pitching) || system.IsOverridingNow ||
                system.CurrentStabMode != StabilizationMode.WorldPoint || system.ReferenceTransform == null ||
                !(system.CurrentRange > 0f) || system.AimWorldVector.sqrMagnitude < .5f)
                return;
            var player = PlayerInput.Instance?.CurrentPlayerUnit;
            var control = player != null ? player.GetComponent<SosnaFireControl>() : null;
            if (control == null || !control.IsInstalled || control.MainFireControl != system)
                return;
            if (pitching)
                control.BeginPitchInput();
            if (system.ActiveDeltaD)
                return;
            // Match the game's fixed-range Update before it processes the
            // input. Leave the original deltas and the active Delta-D mode alone.
            Point(system) = system.ReferenceTransform.position + system.CurrentAimWorldVectorScaled;
        }
    }
}
