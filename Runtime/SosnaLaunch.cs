using System.Collections.Generic;
using System.Reflection.Emit;
using GHPC.PhysicsHelpers;
using GHPC.Player;
using GHPC.Weapons;
using GHPC.World;
using HarmonyLib;
using UnityEngine;

namespace Kare.Object195
{
    [HarmonyPatch(typeof(WeaponSystem), "Fire")]
    internal static class SosnaLaunch
    {
        static bool IsOwnStation(WeaponSystem weapon) => weapon != null && weapon.FCS != null && weapon.FCS.GetComponentInParent<SosnaFireControl>(true) != null;

        // Let the T-72 and T-80 modules install their own paths first.
        // Their Harmony IDs can include assembly-qualified Melon names.
        [HarmonyPriority(Priority.Last)]
        [HarmonyAfter("T-72B3A")]
        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, ILGenerator generator)
        {
            var add = AccessTools.Method(typeof(Vector3), "op_Addition");
            var multiply = AccessTools.Method(typeof(Vector3), "op_Multiply", new[] { typeof(float), typeof(Vector3) });
            var forward = AccessTools.PropertyGetter(typeof(Transform), nameof(Transform.forward));
            var muzzle = AccessTools.PropertyGetter(typeof(WeaponSystem), nameof(WeaponSystem.MuzzleIdentity));
            var code = new List<CodeInstruction>(instructions);
            bool patched=false;
            // In mixed missions a peer may already split this call into two
            // mutually exclusive branches. Wrap each existing leaf once.
            // Only the sum constructed from the muzzle's forward vector is
            // the shot velocity. Keep all unrelated vector arithmetic intact.
            for (int i = 4; i < code.Count; ++i)
            {
                if (code[i].operand is System.Reflection.MethodInfo wrapper &&
                    (wrapper.DeclaringType?.FullName == "Kare.BV.SosnaLaunch" || wrapper.DeclaringType?.FullName == "B3AMod.SosnaLaunch") && wrapper.Name == nameof(LaunchVelocity))
                {
                    var other = generator.DefineLabel();
                    var done = generator.DefineLabel();
                    var first = new CodeInstruction(OpCodes.Ldarg_0);
                    first.labels.AddRange(code[i].labels);
                    code[i].labels.Clear();
                    code[i].labels.Add(other);
                    var end = new CodeInstruction(OpCodes.Nop);
                    end.labels.Add(done);
                    code.Insert(i + 1, end);
                    code.InsertRange(i, new[] { first,
                        new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(SosnaLaunch), nameof(IsOwnStation))),
                        new CodeInstruction(OpCodes.Brfalse, other),
                        new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(SosnaLaunch), nameof(LaunchVelocity))),
                        new CodeInstruction(OpCodes.Br, done) });
                    patched=true;
                    i+=5; // inserted four instructions and a join
                    continue;
                }
                if (!code[i].Calls(add) || !code[i - 1].IsLdloc() || !code[i - 2].Calls(multiply) || !code[i - 3].Calls(forward) || !code[i - 4].Calls(muzzle))
                    continue;
                var weapon = new CodeInstruction(OpCodes.Ldarg_0);
                weapon.labels.AddRange(code[i].labels);
                weapon.blocks.AddRange(code[i].blocks);
                code[i] = weapon;
                code.Insert(i + 1, new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(SosnaLaunch), nameof(LaunchVelocity))));
                return code;
            }

            if(!patched)MelonLoader.MelonLogger.Msg("[SOSNA_SHOT] native launch pattern unavailable, keeping GHPC defaults");
            return code;
        }

        static Vector3 LaunchVelocity(Vector3 boreVelocity, Vector3 chassisVelocity, WeaponSystem weapon)
        {
            var native = boreVelocity + chassisVelocity;
            if (!IsOwnStation(weapon) || weapon.FCS == null || weapon.Feed == null)
                return native;
            var player = PlayerInput.Instance?.CurrentPlayerUnit;
            var control = player != null ? player.GetComponent<SosnaFireControl>() : null;
            if (control == null || !control.IsInstalled || control.MainFireControl != weapon.FCS || !control.IsFiringSightActive || weapon.FCS.FiringBlocked || weapon.FCS.FcsFault || weapon.MuzzleIdentity == null)
                return native;
            var system = weapon.FCS;
            var ammo = weapon.Feed.AmmoTypeInBreech;
            // The shared FCS also supplies the active 2A42 belt. Use the
            // measured range from its actual socket only while it is selected.
            // Retain the game's firing gate and post-solution random spread.
            bool secondary = ammo != null && ammo.Caliber == 30 && weapon == system.CurrentWeaponSystem &&
                             ammo == system.CurrentAmmoType;
            if (ammo == null || (ammo.Caliber < 100 && !secondary) || ammo.Guidance != AmmoType.GuidanceType.Unguided || !system.StabsActive || system.CurrentStabMode != StabilizationMode.WorldPoint || !system.SuperelevateWeapon || system.IsInManualMode)
                return native;
            var gun = control.MainGunPlatform;
            // During a hull turn the pitch drive still reports the old
            // parent azimuth. Only the same-frame, two-axis check on the
            // selected 2A42 may replace that stale preliminary reading.
            bool finalBelt = secondary && control.CheckedBelt(weapon);
            if (gun == null || (!finalBelt && gun.DegreesOffset > .15f))
                return native;
            var muzzle = weapon.MuzzleIdentity.position;
            var solution = system.CompensatedWeaponAimPoint(system.SuperleadWeapon);
            if (Vector3.Angle(boreVelocity, solution - muzzle) > .25f)
                return native;
            // Remove the table's drop from the native world-point solution.
            // Its remaining offset carries the native tracking correction.
            // Inertial compensation is solved directly with launch velocity.
            var target = solution - Vector3.up * system.GetFallOfShotDistance();
            Vector3 drift = Vector3.zero;
            if (system.SuperleadWeapon && system.CurrentAmmoType != null && !system.CurrentAmmoType.NoLeadCompensation)
            {
                // The lock hook supplies a relative offset even when GHPC's
                // InertialCompensation flag is off. Undo just its own-motion
                // term before Solve accounts for the game's inherited velocity.
                if (finalBelt && control.BeltMotion(out drift))
                    target = system.AimPoint;
                else if (control.TryGetLockMotion(out var motion))
                    target += motion;
                else if (system.InertialCompensation && system.Chassis != null)
                    target += system.Chassis.Velocity * BallisticComputerRepository.Instance.GetFlightTime(system.CurrentAmmoType, system.CurrentRange);
            }

            return Solve(ammo, muzzle, target, boreVelocity, chassisVelocity, secondary && system.CurrentRange >= 25f ? 20f : 25f, drift);
        }

        internal static Vector3 Solve(AmmoType ammo, Vector3 muzzle, Vector3 target, Vector3 boreVelocity, Vector3 chassisVelocity, float minimum = 25f, Vector3 drift = default)
        {
            var native = boreVelocity + chassisVelocity;
            var offset = target - muzzle;
            if (offset.sqrMagnitude < minimum * minimum || offset.sqrMagnitude > 5100f * 5100f)
                return native;
            float speed = boreVelocity.magnitude;
            if (speed < 100f)
                return native;
            float temperature = 1f + .0004f * (WorldEnvironmentManager.AmmoTempFahrenheit - 70f);
            // GHPC advances LiveRound once per rendered frame. At very close
            // range a 30 mm round can cross the entire interval in one frame.
            // Predict that interval from recent render frames without using
            // a single stalled frame as the nominal step for a whole burst.
            float step = ammo.Caliber == 30 && Time.smoothDeltaTime > 0f
                ? Time.smoothDeltaTime : Time.fixedDeltaTime;
            float dt = Mathf.Clamp(step, .002f, .05f);
            if (ammo.Caliber == 30 && offset.sqrMagnitude <= BeltFlight.Near * BeltFlight.Near)
                dt = BeltFlight.Interval(dt);
            var axis = offset.normalized;
            var direction = boreVelocity / speed;
            for (int pass = 0; pass < 3; pass++)
            {
                var state = new MotionState
                {
                    position = Vector3.zero,
                    velocity = (direction * speed + chassisVelocity) * temperature
                };
                float remaining = offset.magnitude;
                // The 30 mm table omits the difference between range
                // from the sight and the moving round's simulated time.
                // Advance the test plane by the same GHPC time steps.
                bool reached = false;
                for (float elapsed = 0; elapsed < 12f; elapsed += dt)
                {
                    var next = ammo.UseErrorCorrection ? BallisticEvaluatorRK4.EvaluateTimestep(state, dt, ammo) : BallisticEvaluatorNonCorrected.EvaluateTimestep(state, dt, ammo);
                    float advance = Vector3.Dot(next.position - state.position - drift * dt, axis);
                    if (!(advance > .001f))
                        return native;
                    if (advance >= remaining)
                    {
                        float u = remaining / advance;
                        var miss = offset + drift * (elapsed + dt * u) - Vector3.Lerp(state.position, next.position, u);
                        direction = (direction + miss / offset.magnitude).normalized;
                        reached = true;
                        break;
                    }

                    remaining -= advance;
                    state = next;
                }

                if (!reached)
                    return native;
            }

            return Vector3.Angle(direction, boreVelocity) <= 2f ? direction * speed + chassisVelocity : native;
        }
    }
}
