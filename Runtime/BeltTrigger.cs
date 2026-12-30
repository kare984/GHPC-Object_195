using System;
using GHPC;
using GHPC.Camera;
using GHPC.Crew;
using GHPC.Player;
using GHPC.Weapons;
using HarmonyLib;
using UnityEngine;

namespace Kare.Object195
{
    internal sealed partial class SosnaFireControl
    {
        // GHPC polls the trigger in PlayerInput.Update, before the two native
        // platforms finish compensating chassis rotation in LateUpdate. Keep
        // exactly this frame's request and give it back to the same crew once
        // both drives and the selected muzzle have their final transforms.
        int beltFrame = -1;
        WeaponSystem checkedBelt;
        internal bool CheckedBelt(WeaponSystem weapon) => checkedBelt && checkedBelt == weapon;
        internal bool BeltMotion(out Vector3 motion)
        {
            motion = lockVelocity;
            return lockVelValid && HasPlayerLock(fcs);
        }

        // Present the locked point to the ordinary drives before they move,
        // including on frames with several physics ticks or no physics ticks.
        void SampleBelt()
        {
            if (!lockedTarget || !fcs || !HasPlayerLock(fcs) || !BeltSightReady(fcs.CurrentWeaponSystem)) return;
            UpdateReferenceVelocity();
            UpdateLockTracking();
        }

        CrewBrainWeaponsModule beltCrew;
        WeaponSystem beltWeapon;
        CameraSlot beltSight;
        static readonly AccessTools.FieldRef<FireControlSystem,bool> AngleGate =
            AccessTools.FieldRefAccess<FireControlSystem,bool>("_angleGateActive");
        static readonly AccessTools.FieldRef<FireControlSystem,bool> OffAxis =
            AccessTools.FieldRefAccess<FireControlSystem,bool>("_outOfAngle");
        static readonly AccessTools.FieldRef<FireControlSystem,Action<bool>> GateChanged =
            AccessTools.FieldRefAccess<FireControlSystem,Action<bool>>("FiringBlockedChanged");

        internal static void FireFromInput(CrewBrainWeaponsModule crew, WeaponSystemRole role, IUnit target)
        {
            var input = PlayerInput.Instance;
            if (role == WeaponSystemRole.Coaxial && target == null && input != null &&
                input.CurrentPlayerUnit && input.CurrentPlayerCrewBrain?.WeaponsModule == crew &&
                input.CurrentPlayerUnit.TryGetComponent<SosnaFireControl>(out var local) &&
                local.BeltSightReady(crew.ActiveWeapon?.Weapon))
            {
                local.beltFrame = Time.frameCount;
                local.beltCrew = crew;
                local.beltWeapon = crew.ActiveWeapon.Weapon;
                local.beltSight = CameraSlot.ActiveInstance;
                return;
            }
            crew.Fire(role, target);
        }

        bool BeltSightReady(WeaponSystem weapon)
        {
            return installed && fcs && fcs.isActiveAndEnabled && !fcs.FcsFault && weapon && weapon.isActiveAndEnabled &&
                weapon.FCS == fcs && fcs.CurrentWeaponSystem == weapon && weapon.MuzzleIdentity &&
                fcs.CurrentAmmoType?.Caliber == 30 && fcs.StabsActive && !fcs.IsInManualMode &&
                fcs.CurrentStabMode == StabilizationMode.WorldPoint && fcs.SuperelevateWeapon &&
                fcs.FireGateAngle > 0 && !fcs.FireGateOverrideTransform && fcs.TurretPlatform &&
                fcs.GatedAimablePlatforms != null && fcs.GatedAimablePlatforms.Length == 2 &&
                IsFiringSightActive && !MissileFlight.Watching(PlayerInput.Instance) && UsesBeltAxes();
        }

        bool UsesBeltAxes()
        {
            var mount = MainGunPlatform;
            var yaw = fcs.TurretPlatform;
            var arms = fcs.GatedAimablePlatforms;
            return mount && ((arms[0] == yaw && arms[1] == mount) ||
                            (arms[1] == yaw && arms[0] == mount));
        }

        internal static float PreliminaryGate(FireControlSystem system)
        {
            // GHPC reads this threshold before the two drives finish moving.
            // Defer only this early check, leaving the real field untouched.
            // Otherwise its blocked/ready lamp can oscillate twice a frame.
            if (system.CurrentAmmoType?.Caliber == 30 && system.FireGateAngle > 0)
            {
                var unit = PlayerInput.Instance?.CurrentPlayerUnit;
                if (unit && unit.TryGetComponent<SosnaFireControl>(out var control) &&
                    control.fcs == system && control.BeltSightReady(system.CurrentWeaponSystem))
                    return 0f;
            }
            return system.FireGateAngle;
        }

        // The stored goal of the elevation drive is in the previous azimuth
        // frame. Reproject the same compensated point onto the final axes.
        // Use the original per-axis threshold even at very low frame rates.
        static bool Aligned(AimablePlatform axis, Vector3 point, float threshold)
        {
            if (!axis || !axis.Transform || axis.Damaged || axis.IsDetached ||
                !axis.isActiveAndEnabled || !axis.PowerEnabled || !axis.StabilizerActive ||
                axis.BallTurret || axis.SightDirectionOverride.HasValue) return false;
            var desired = Vector3.ProjectOnPlane(point - axis.Transform.position, axis.AimingPlane);
            if (!(desired.sqrMagnitude > 1e-6f)) return false;
            var actual = axis.Transform.forward;
            return Mathf.Atan2(Vector3.Cross(actual,desired).magnitude,
                Vector3.Dot(actual,desired)) * Mathf.Rad2Deg <= threshold;
        }

        internal void CompleteBeltFrame(WeaponSystem secondary)
        {
            bool requested = beltFrame == Time.frameCount && beltWeapon == secondary &&
                beltSight == CameraSlot.ActiveInstance;
            var crew = beltCrew;
            beltFrame = -1;
            beltSight = null;
            beltCrew = null;
            beltWeapon = null;
            if (!BeltSightReady(secondary)) return;
            var mount = MainGunPlatform;
            var yaw = fcs.TurretPlatform;
            var point = fcs.CompensatedWeaponAimPoint(fcs.SuperleadWeapon);
            bool blocked = !Aligned(yaw, point, fcs.FireGateAngle) ||
                           !Aligned(mount, point, fcs.FireGateAngle);
            var barrel = secondary.MuzzleIdentity;
            Vector3 ray = point - barrel.position;
            // Check the independent cradle too. An elevation stop cannot
            // silently be corrected by the launch adjustment.
            float error = Mathf.Atan2(Vector3.Cross(barrel.forward, ray).magnitude,
                                      Vector3.Dot(barrel.forward, ray)) * Mathf.Rad2Deg;
            blocked |= !(error <= fcs.FireGateAngle);
            OffAxis(fcs) = blocked;
            if (fcs.FiringBlocked != blocked)
            {
                AngleGate(fcs) = blocked;
                GateChanged(fcs)?.Invoke(blocked);
            }
            var input = PlayerInput.Instance;
            if (!requested || crew == null || input == null || !input.PlayerCanShoot ||
                input.CurrentPlayerCrewBrain?.WeaponsModule != crew || crew.ActiveWeapon?.Weapon != secondary ||
                !PermitInput(input,true) || !CanAim(input) || Time.timeScale <= 0) return;
            checkedBelt = blocked ? null : secondary;
            try { crew.Fire(WeaponSystemRole.Coaxial); }
            finally { checkedBelt = null; }
        }
    }
}
