using System.Runtime.CompilerServices;
using GHPC.Weapons;
using HarmonyLib;
using UnityEngine;

namespace Kare.Object195
{
    // GHPC sweeps a straight segment between consecutive LiveRound samples.
    // The first rendered frame after a new ammo type spawns can cover an
    // entire nearby target. Subdivide just the initial long segments, using
    // the original update, collision masks, ammo, velocity and elapsed time.
    // Leave the game's live and newborn queues intact. Other mods wrap the
    // native calls there for collection, collision sync and failure isolation.
    [HarmonyPatch(typeof(LiveRound), nameof(LiveRound.DoUpdate), new[] { typeof(float) })]
    internal static class BeltFlight
    {
        const float Step = .024f;
        internal const float Near = 80f;
        const float Start = .08f;
        static readonly ConditionalWeakTable<GHPC.Weapons.ShotInfo, object> shots =
            new ConditionalWeakTable<GHPC.Weapons.ShotInfo, object>();
        static readonly object token = new object();

        internal static void Track(LiveRound round)
        {
            if (round && round.ShotInfo != null && round.ShotInfo.IsPlayerShot &&
                !round.IsSpall && !round.Guided && !round.ParentRound)
                shots.GetValue(round.ShotInfo, _ => token);
        }

        internal static float Interval(float dt) => dt / Mathf.Clamp(Mathf.CeilToInt(dt / Step), 1, 16);

        [System.ThreadStatic] static bool dividing;

        // All substeps are ordinary DoUpdate calls. The outer call runs the
        // last slice, so other per-round prefixes/postfixes see each slice once.
        [HarmonyPrefix, HarmonyPriority(Priority.First)]
        static bool StepNearBelt(LiveRound __instance, ref float __0)
        {
            if (dividing || !(__0 > Step) || !__instance || __instance.TimeTraveled >= Start ||
                __instance.IsSpall || __instance.Guided || __instance.Pooled || __instance.IsDestroyed)
                return true;
            var info = __instance.ShotInfo;
            if (info == null || !shots.TryGetValue(info, out _) || info.Distance >= 0f) return true;

            float slice = Interval(__0);
            dividing = true;
            try
            {
                while (__0 > slice + .00001f)
                {
                    float prior = __instance.TimeTraveled;
                    __instance.DoUpdate(slice);
                    if (!__instance || __instance.Pooled || __instance.IsDestroyed || __instance.Exploded ||
                        __instance.ShotInfo != info || __instance.TimeTraveled <= prior) return false;
                    __0 -= slice;
                    if (__instance.TimeTraveled >= Start || info.Distance >= 0f) break;
                }
                return true;
            }
            finally { dividing = false; }
        }
    }
}
