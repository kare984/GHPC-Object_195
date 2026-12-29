using GHPC;
using GHPC.Weapons;
using HarmonyLib;
using UnityEngine;

namespace Kare.Object195
{
    // GHPC's elevation platform belongs to the original chassis. The 195
    // bore is higher. Aim the mount from the new bore line in point mode,
    // retaining all native limits, dispersion, guidance and stabilization.
    [HarmonyPatch(typeof(AimablePlatform),nameof(AimablePlatform.SetAimWorldPosition))]
    internal static class SightPivot
    {
        static readonly System.Collections.Generic.Dictionary<AimablePlatform,SosnaFireControl> owners=
            new System.Collections.Generic.Dictionary<AimablePlatform,SosnaFireControl>();
        internal static void Bind(SosnaFireControl control)
        {
            var axis=control.MainGunPlatform;
            if(axis)owners[axis]=control;
        }
        internal static void Unbind(SosnaFireControl control)
        {
            var axis=control.MainGunPlatform;
            if(axis && owners.TryGetValue(axis,out var old) && old==control)owners.Remove(axis);
        }
        static void Prefix(AimablePlatform __instance,ref Vector3 __0)
        {
            if(!owners.TryGetValue(__instance,out var owner)||!owner||!owner.IsInstalled)return;
            var fcs=owner.MainFireControl;
            if(!fcs||!fcs.StabsActive||fcs.CurrentStabMode!=StabilizationMode.WorldPoint||
                fcs.FcsFault||fcs.IsInManualMode||!fcs.CurrentWeaponSystem)return;
            var weapon=fcs.CurrentWeaponSystem;
            if(weapon.WeaponData?.CaliberMm!=152||!weapon.MuzzleIdentity||!__instance.Transform)return;
            var muzzle=weapon.MuzzleIdentity;
            var delta=muzzle.position-__instance.Transform.position;
            __0-=Vector3.ProjectOnPlane(delta,muzzle.forward);
        }
    }
}
