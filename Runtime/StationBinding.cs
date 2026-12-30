using System;
using System.Collections.Generic;
using GHPC;
using GHPC.Camera;
using GHPC.Equipment.AzimuthLocking;
using GHPC.Equipment.Optics;
using GHPC.Player;
using GHPC.Vehicle;
using GHPC.Weapons;
using HarmonyLib;
using MelonLoader;
using Reticle;
using UnityEngine;

namespace Kare.Object195
{
    // Rebind the native slots and keep the game's damage, night processing
    // and linked sight transitions.
    internal sealed class StationBinding
    {
        static readonly Dictionary<WeaponSystem, VisualBinding> owners = new Dictionary<WeaponSystem, VisualBinding>();
        static readonly Dictionary<WeaponAudio,StationBinding> mainAudio=new Dictionary<WeaponAudio,StationBinding>();
        static bool installed;
        internal static void Install(HarmonyLib.Harmony harmony)
        {
            if (installed)
                return;
            var method = AccessTools.Method(typeof(WeaponSystem), "Fire", new[] { typeof(IUnit) });
            if (method == null)
                throw new MissingMethodException("WeaponSystem.Fire");
            harmony.Patch(method, prefix: new HarmonyMethod(typeof(StationBinding), nameof(PrepareFire)));
            harmony.Patch(AccessTools.PropertyGetter(typeof(WeaponSystem), nameof(WeaponSystem.AbleToFire)),
                postfix:new HarmonyMethod(typeof(StationBinding),nameof(CheckUnit)));

            harmony.Patch(AccessTools.Method(typeof(WeaponAudio),nameof(WeaponAudio.StartLoop)),
                prefix:new HarmonyMethod(typeof(StationBinding),nameof(NativeReport)));
            installed = true;
        }
        // GHPC starts its sound immediately before raising Fired. Suppress only
        // this 2A83's nearby donor event when our private channel is ready.
        static bool NativeReport(WeaponAudio __instance)
        {
            if(!mainAudio.TryGetValue(__instance,out var mount)||!mount.owner||!mount.gun||
                mount.gun.WeaponSound!=__instance||mount.gun.Feed?.AmmoTypeInBreech?.Caliber!=152)
                return true;
            return !mount.report.Covers(mount.gun.MuzzleIdentity);
        }
        static void CheckUnit(WeaponSystem __instance,ref bool __result)
        {
            if(__result && owners.TryGetValue(__instance,out var visual) && visual && visual.OutOfAction(__instance))
                __result=false;
        }
        // A shot can precede LateUpdate. Never touch a weapon belonging to
        // the template or to any other vehicle.
        static void PrepareFire(WeaponSystem __instance)
        {
            if (owners.TryGetValue(__instance, out var binding) && binding)
                binding.BeforeFire();
        }

        sealed class Anchor
        {
            readonly Transform source, parent, target;
            readonly Vector3 offset, saved;
            readonly Transform direction;
            readonly Quaternion localRotation;
            internal Anchor(Transform source, Transform target, Vector3 offset, Transform direction = null)
            {
                this.source = source;
                this.target = target;
                this.offset = offset;
                parent = source.parent;
                saved = source.localPosition;
                this.direction = direction;
                localRotation = source.localRotation;
            }
            internal void Align()
            {
                if (!source || !target || source.parent != parent)
                    return;
                var position = target.TransformPoint(offset);
                if (direction)
                    source.SetPositionAndRotation(position, direction.rotation);
                else
                    source.position = position;
            }
            internal void Restore()
            {
                if (source && source.parent == parent)
                {
                    source.localPosition = saved;
                    if (direction) source.localRotation = localRotation;
                }
            }
        }
        readonly List<Anchor> anchors = new List<Anchor>();
        readonly Vehicle owner;
        readonly VisualBinding binding;
        readonly ExteriorRig rig;
        readonly List<WeaponSystem> guns = new List<WeaponSystem>();
        readonly ExteriorRig.Node barrel, tube;
        readonly Vector3 rest, tubeRest;
        float pulseStart=-1;
        readonly GunReport report;
        float recoil;
        readonly CameraSlot day, night, periscope;
        readonly Transform oldParent;
        readonly Vector3 oldPosition,oldScale;
        readonly Quaternion oldRotation;
        readonly float oldFov;
        readonly Transform eyecup;
        readonly Vector3 eyecupScale;
        float cupAspect=-1f;

        void FitPeriscope()
        {
            if(!eyecup || !periscope || CameraSlot.ActiveInstance!=periscope)return;
            var camera=CameraManager.MainCam;
            if(!camera || Mathf.Approximately(camera.aspect,cupAspect))return;
            cupAspect=camera.aspect;
            // Keep the native gasket around the frame on ultrawide displays.
            // Do not stretch the world image or change any other slot.
            var scale=eyecupScale;
            scale.x*=Mathf.Max(1f,cupAspect/(16f/9f));
            eyecup.localScale=scale;
        }
        // Front glass centre on vision_block_central. Its armoured return is
        // 30 mm proud of the glass. Keep the entrance pupil just beyond that lip.
        static readonly Vector3 window=new Vector3(.039039f,1.73877f,1.661f);
        readonly SosnaFireControl sosna;
        readonly Anchor head;
        readonly List<PostMeshComp> original = new List<PostMeshComp>();
        readonly List<bool> enabled = new List<bool>();
        readonly List<Canvas> indicators = new List<Canvas>();
        readonly List<bool> visible = new List<bool>();
        void Remember(CameraSlot slot)
        {
            if (!slot)
                return;
            foreach (var pass in slot.GetComponentsInChildren<PostMeshComp>(true))
            {
                if (!pass || original.Contains(pass))
                    continue;
                original.Add(pass);
                enabled.Add(pass.enabled);
            }
            foreach (var c in slot.GetComponentsInChildren<Canvas>(true))
            {
                if (!c || indicators.Contains(c))
                    continue;
                indicators.Add(c);
                visible.Add(c.enabled);
            }
        }
        WeaponSystem gun, secondary;
        ReloadAzimuthLock reload;
        AzimuthLock originalLock, sharedLock;

        // The donor locks the entire elevation drive for its coaxial MG. The
        // separate 2A83 cradle already follows the feed in LoadingPitch. Keep
        // the original feed stages, pause, delay and all native fire gates.
        void SeparateCradles()
        {
            if (sharedLock != null || !gun || !secondary || !gun.FCS || gun.FCS != secondary.FCS)
                return;
            reload = gun.GetComponent<ReloadAzimuthLock>();
            if (!reload || reload.Lock == null || reload.Lock.PitchLockType != AzimuthLock.LockType.MoveToValue ||
                reload.Lock.YawLockType != AzimuthLock.LockType.None || reload.Lock.RollLockType != AzimuthLock.LockType.None)
                return;
            originalLock = reload.Lock;
            sharedLock = new AzimuthLock();
            reload.Lock = sharedLock;
            if (ReferenceEquals(gun.FCS.CurrentLock, originalLock))
                gun.FCS.SetLock(sharedLock);
        }
        internal bool Uses(CameraSlot slot) => slot && (slot == periscope || slot == day || slot == night || (sosna && sosna.IsScopeRendering));
        internal StationBinding(Vehicle v, ExteriorRig model, VisualBinding link)
        {
            owner = v;
            report = new GunReport(v);
            rig = model;
            binding = link;
            barrel = rig["bone_gun_barrel"];
            rest = barrel.joint.localPosition;
            tube=rig["bone_mg_aa_barrel_01"];
            tubeRest=tube.joint.localPosition;
            var commander = rig["commander_head_195"];
            foreach (var slot in owner.GetComponentsInChildren<CameraSlot>(true))
            {
                if (slot.GetComponentInParent<Vehicle>(true) != v)
                    continue;
                if (slot.name.StartsWith("TPD-K1", StringComparison.Ordinal))
                    day = slot;
                if(slot.name=="Gunner's Periscope Camera" && !slot.IsExterior)
                {
                    // Retain the original cycle, optic mask and damage links.
                    // The viewing block belongs to the hull, never to the turret.
                    var eye=slot.transform;
                    oldParent=eye.parent;
                    oldPosition=eye.localPosition;
                    oldRotation=eye.localRotation;
                    oldScale=eye.localScale;
                    oldFov=slot.DefaultFov;
                    periscope=slot;
                    rig["root"].Mount(eye,window);
                    eye.localRotation=Quaternion.Euler(1.5f,0,0);
                    slot.DefaultFov=30f;
                    eyecup=eye.Find("peri_basic");
                    if(eyecup)eyecupScale=eyecup.localScale;
                    FitPeriscope();
                    if(CameraSlot.ActiveInstance==slot)slot.ForceUpdateFov();
                }
                if (slot.name == "commander head")
                    head = new Anchor(slot.transform, commander.joint, Vector3.zero);
            }
            if (day)
            {
                night = day.LinkedNightSight;
                Remember(day);
                Remember(night);
                sosna = SosnaFireControl.Arm(owner, rig);
            }
            Register();
        }
        void Register()
        {
            if (!owner.WeaponsManager || owner.WeaponsManager.Weapons == null)
                return;
            foreach (var info in owner.WeaponsManager.Weapons)
            {
                if (info == null)
                    continue;
                var weapon = info.Weapon;
                if (!weapon || !weapon.MuzzleIdentity || owners.ContainsKey(weapon))
                    continue;
                bool main = info.Role == WeaponSystemRole.MainGun;
                if (!main && info.Role != WeaponSystemRole.Coaxial)
                    continue;
                var target = rig[main ? "emtr_gun_flame" : "emtr_mg_aa_flame_01"].joint;
                // The barrel and the 30 mm tube may now be at different elevations.
                var direction = rig[main ? "bone_gun" : "bone_mg_aa_v_01"].joint;
                anchors.Add(new Anchor(weapon.MuzzleIdentity, target, Vector3.zero, direction));
                owners.Add(weapon, binding);
                guns.Add(weapon);
                if (main)
                {
                    gun = weapon;
                    if(gun.WeaponSound)mainAudio[gun.WeaponSound]=this;
                    weapon.Fired += Recoil;
                }
                else
                {
                    secondary = weapon;
                    secondary.Fired += Pulse;
                }
            }
            SeparateCradles();
        }
        // Driven by the actual shot, including AI and the last round on a belt.
        // The bore, X-ray tube and muzzle socket share this slide. The receiver
        // and ejection port stay on the elevating mount.
        void Pulse(AmmoType round,LiveRound shot)
        {
            if(round==null || round.Caliber!=30 || !secondary || !tube.joint)return;
            if (sosna && sosna.IsInstalled && sosna.IsFiringSightActive &&
                sosna.MainFireControl && sosna.MainFireControl.CurrentWeaponSystem == secondary &&
                sosna.MainFireControl.CurrentRange <= BeltFlight.Near && sosna.MainFireControl.StabsActive)
                BeltFlight.Track(shot);
            pulseStart=Time.time;
        }
        void Slide(bool drawing)
        {
            if(pulseStart<0 || !tube.joint)return;
            float elapsed=Time.time-pulseStart;
            // Sample the first rendered frame close to its midpoint so a short
            // impulse is still visible at low frame rates. No per-frame drift.
            if(drawing && elapsed<=0)elapsed=Mathf.Min(.024f,Time.deltaTime*.5f);
            if(elapsed>=.101f || elapsed<0)
            {
                tube.joint.localPosition=tubeRest;
                pulseStart=-1;
                return;
            }
            float fraction=elapsed<=.026f?Mathf.Sin(elapsed*(Mathf.PI*.5f/.026f)):
                Mathf.SmoothStep(1f,0f,(elapsed-.026f)/.075f);
            tube.joint.localPosition=tubeRest-tube.axis*(.046f*fraction);
        }
        void Recoil(AmmoType round, LiveRound shot)
        {
            if(!gun || round==null || round.Caliber!=152 || !gun.MuzzleIdentity)return;
            if (shot && shot.Guided) MissileFlight.Launch(owner, shot, sosna);
            recoil = .34f;
            report.Fire(gun.MuzzleIdentity,round.Guidance!=AmmoType.GuidanceType.Unguided);
        }
        internal void Align(bool drawing=false)
        {
            Slide(drawing);
            if (sosna && sosna.UsingCommander)
                sosna.AlignCommander();
            else
                head?.Align();
            foreach (var a in anchors)
                a.Align();
        }
        internal void Step()
        {

            FitPeriscope();
            report.Step();
            if (guns.Count < 2)
                Register();
            if (recoil > 0)
            {
                float t = .34f - recoil;
                float value = t < .047f ? Mathf.Sin(Mathf.PI * .5f * t / .047f) : Mathf.SmoothStep(1, 0, (t - .047f) / .293f);
                recoil = Mathf.Max(0, recoil - Time.deltaTime);
                barrel.joint.localPosition = rest - barrel.axis * (recoil > 0 ? value * .23f : 0);
            }
            if(sosna)sosna.ScanHead();
            Align(true);
            if (sosna && sosna.IsInstalled)
            {
                if (secondary) sosna.CompleteBeltFrame(secondary);
                sosna.AlignPupils();
                if(sosna.IsGunnerOpticActive)HideTemplate();
            }
        }
        void HideTemplate()
        {
            foreach (var c in indicators)
                if (c && c.enabled)
                    c.enabled = false;
            foreach (var pass in original)
                if (pass && pass.enabled)
                {
                    pass.enabled = false;
                    NativeInspection.Suppress(pass.GetComponent<Renderer>());
                }
        }
        internal void Suspend()
        {
            MissileFlight.Leave(owner);
            report.Stop();
            pulseStart=-1;
            if(tube.joint)tube.joint.localPosition=tubeRest;
        }
        internal void Release()
        {
            if (reload && sharedLock != null && ReferenceEquals(reload.Lock, sharedLock))
            {
                reload.Lock = originalLock;
                if (gun && gun.FCS && ReferenceEquals(gun.FCS.CurrentLock, sharedLock))
                    gun.FCS.SetLock(originalLock);
            }
            if(gun && gun.WeaponSound)mainAudio.Remove(gun.WeaponSound);
            if(secondary)secondary.Fired-=Pulse;
            MissileFlight.Leave(owner);
            report.Release();
            for (int i = 0; i < original.Count; i++)
                if (original[i])
                    original[i].enabled = enabled[i];
            for (int i = 0; i < indicators.Count; i++)
                if (indicators[i])
                    indicators[i].enabled = visible[i];
            if (sosna)
                UnityEngine.Object.Destroy(sosna);
            head?.Restore();
            if(periscope && oldParent)
            {
                var eye=periscope.transform;
                eye.SetParent(oldParent,false);
                eye.localPosition=oldPosition;
                eye.localRotation=oldRotation;
                eye.localScale=oldScale;
                if(eyecup)eyecup.localScale=eyecupScale;
                periscope.DefaultFov=oldFov;
                if(CameraSlot.ActiveInstance==periscope)periscope.ForceUpdateFov();
            }
            foreach (var a in anchors)
                a.Restore();
            foreach (var weapon in guns)
            {
                owners.Remove(weapon);
                if (weapon)
                    weapon.Fired -= Recoil;
            }
        }
    }
}
