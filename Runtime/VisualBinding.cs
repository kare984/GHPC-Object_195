using System;
using System.Collections.Generic;
using System.IO;
using GHPC;
using GHPC.Vehicle;
using MelonLoader;
using NWH.WheelController3D;
using UnityEngine;

namespace Kare.Object195
{
    [DefaultExecutionOrder(1000)]
    internal sealed partial class VisualBinding : MonoBehaviour
    {
        Canopy net;
        struct Original
        {
            public Renderer value;
            public bool enabled, off;
            public void Restore()
            {
                if (value == null)
                    return;
                value.enabled = enabled;
                value.forceRenderingOff = off;
            }
        }
        readonly List<Original> hidden = new List<Original>();
        readonly List<Renderer> scan = new List<Renderer>();
        readonly HashSet<Renderer> found = new HashSet<Renderer>();
        Vehicle vehicle;
        GameObject model;
        CompositeView inspection;
        Transform nativeTurret, nativeGun;
        ExteriorRig art;
        Powerpack power;
        ConvoyLights lights;
        StationBinding stations;
        CaseVisual cases;
        FrontApron apron;
        ModelFlex skirt, innerSeal;
        Transform visor, ribs;
        readonly List<ModelFlex> feeds=new List<ModelFlex>();
        AimablePlatform elevation;
        internal ExteriorRig Rig => art;
        internal bool OutOfAction(GHPC.Weapons.WeaponSystem w) => (vehicle && vehicle.Neutralized) || (belts && belts.LostWeapon(w));
        internal float Azimuth { get; private set; }
        internal float MainPitch { get; private set; }
        internal float SecondaryPitch { get; private set; }
        internal int SmokeRemaining => smoke?.Remaining ?? 0;
        GroundFit fit;
        internal bool UsesScope(GHPC.Camera.CameraSlot slot, IUnit current) =>
            ready && vehicle && ReferenceEquals(vehicle,current) && stations!=null && stations.Uses(slot);
        SmokeTubes smoke;
        ThermalSurface surface;
        AmmoInspectionMask ammoMask;
        NativeHitMask nativeHits;
        FuelBinding fuel;
        GameHitBinding gameHits;
        DualBelt belts;
        BinCovers covers;
        RunningGear left, right;
        float started, nextScan;
        bool scheduled;
        static int lastAuditFrame = -1;
        bool TimeForReview()
        {
            if (Time.unscaledTime < nextScan) return false;
            if (Time.unscaledTime - started < 4f) return true;
            if (lastAuditFrame == Time.frameCount) return false;
            lastAuditFrame = Time.frameCount;
            return true;
        }
        bool ready, reported;
        int inspectionRendererCount = -1;
        int detachedCount = -1;
        TurretSeparation separation;

        string driver = "rig";
        public int NativeCount => hidden.Count;

        public void Initialize(Vehicle owner, GameObject root, Transform t, Transform g, ExteriorRig rig)
        {
            vehicle = owner;
            model = root;
            nativeTurret = t;
            nativeGun = g;
            inspection = root.GetComponent<CompositeView>();
            art = rig;
            covers=new BinCovers(rig,owner.GetComponent<MainMagazine>(),owner.GetComponent<DualBelt>());
            power=new Powerpack(owner,rig);
            lights=new ConvoyLights(owner,rig);
            cases=new CaseVisual(owner,rig);
            apron=new FrontApron(owner,rig);
            skirt=new ModelFlex(rig.Mesh("cannonbase_skinned").GetComponent<MeshFilter>(),"cannonbase_skinned");
            innerSeal=new ModelFlex(rig.Mesh("mantlet_flex_seal").GetComponent<MeshFilter>(),"mantlet_flex_seal");
            visor=rig.Mesh("mantlet_visor");
            ribs=rig.Mesh("mantlet_visor_ribs");
            foreach(var key in new[]{"ammo_2a42_side_xray","feed_2a42_belt_xray","feed_2a42_side_xray","feed_2a42_trim_xray","gun_2a42_side_shroud_xray"})
                feeds.Add(new ModelFlex(inspection.InteriorArt[key],key));
            surface = new ThermalSurface(owner, root.transform);
            fit = new GroundFit(owner.transform, rig.root);
            left = new RunningGear(rig, "l");
            right = new RunningGear(rig, "r");
            ammoMask = new AmmoInspectionMask(owner, root.transform);
            fuel=new FuelBinding(owner,inspection);
            MelonLogger.Msg("[" + rig.Variant.Key + "] rigid armature bones=" + rig.Count + " meshes=" + rig.Variant.MeshCount);
            started = Time.unscaledTime;
            Refresh();
            if (hidden.Count == 0)
                throw new InvalidOperationException("No native exterior found");
            HideOriginals();
            NativeInspection.Step(inspection);
            Pose(true);
            smoke = new SmokeTubes(vehicle, rig);
            stations=new StationBinding(owner,rig,this);
            belts=owner.GetComponent<DualBelt>();
            if(belts)belts.Bind(rig);
            owner.gameObject.AddComponent<Drozd>().Mount(owner,rig,inspection,this);
            gameHits=new GameHitBinding(owner,inspection);
            gameHits.AttachBelts(left,right);
            nativeHits=new NativeHitMask(owner,root.transform,ammoMask){Fuel=fuel};
            nativeHits.Refresh();
            foreach(var part in owner.GetComponentsInChildren<GHPC.Effects.DetachableParent>(true))
                if(nativeTurret && part.Transform==nativeTurret)
                {
                    separation=new TurretSeparation(owner,part,rig,inspection);
                    break;
                }
            net=new Canopy(rig);
            ready = true;
        }

        bool Owned(Transform t) => t != null && t.IsChildOf(transform) && !t.IsChildOf(model.transform)
            && t.GetComponentInParent<Vehicle>(true) == vehicle;

        bool SetDriver(Transform t, Transform g, string kind)
        {
            if (!Owned(t) || !Owned(g) || t == g)
                return false;
            nativeTurret = t;
            nativeGun = g;
            driver = kind;
            return true;
        }

        void ResolvePivots()
        {
            var scripts = transform.Find("---TURRET SCRIPTS---");
            var primary = scripts == null ? null : scripts.GetComponent<AimablePlatform>();
            if (primary != null && primary.Transform != null &&
               SetDriver(primary.Transform, primary.Transform.Find("GUN"), "primary"))
                return;
            foreach (var p in vehicle.GetComponentsInChildren<AimablePlatform>(true))
            {
                if (p == null || p.Transform == null || !p.isActiveAndEnabled)
                    continue;
                if (p.Transform.name == "TURRET" && SetDriver(p.Transform, p.Transform.Find("GUN"), "platform"))
                    return;
            }
            foreach (var s in vehicle.GetComponentsInChildren<SlewableTurret>(true))
            {
                if (s == null || s.Turret == null || s.Gun == null || s.Turret.name != "TURRET")
                    continue;
                if (SetDriver(s.Turret.transform, s.Gun.transform, "slew"))
                    return;
            }
        }

        void Refresh()
        {
            float now = Time.unscaledTime;
            nextScan = now + (now - started < 4f ? .25f : 1.5f);
            if (now - started >= 4f && !scheduled)
            {
                // Phase the periodic audit across packs and instances. Never delay
                // the initial binding, spawn events, hit or camera updates.
                scheduled = true;
                nextScan = now + .25f + .31f * 3 + (Mathf.Abs(vehicle.GetInstanceID()) % 13) * .021f;
            }
            if (!reported || nativeTurret == null || nativeGun == null || driver == "rig")
                ResolvePivots();
            if (!reported || left.SourceCount < 7 || right.SourceCount < 7)
            {
                var wheels = vehicle.GetComponentsInChildren<WheelController>(true);
                left.Bind(wheels, vehicle);
                right.Bind(wheels, vehicle);
            }
            // Reconcile delayed attachments and LOD renderers on this vehicle only.
            // Never suppress an effect renderer, world label, other unit or our own exterior.
            found.Clear();
            vehicle.GetComponentsInChildren<Renderer>(true, scan);
            foreach (var r in scan)
            {
                if (r == null || (!(r is MeshRenderer) && !(r is SkinnedMeshRenderer)) ||
                   r.gameObject.layer == 5 || !Owned(r.transform))
                    continue;
                if (r is MeshRenderer && r.GetComponent<MeshFilter>() == null)
                    continue;
                found.Add(r);
            }
            // AarVisual/AarModel can re-enable native crew markers and internal
            // components. Track their explicit renderers even on special layers.
            var interior = NativeInspection.Collect(vehicle, model.transform);
            found.UnionWith(interior);
            // Retain the masks and glass owned by the original optic slots.
            found.RemoveWhere(r => r.GetComponentInParent<GHPC.Camera.CameraSlot>(true) != null && !interior.Contains(r));
            var ammoCurrent = ammoMask?.Collect();
            if (ammoCurrent != null)
            {
                found.RemoveWhere(r => ammoCurrent.ContainsKey(r) || AmmoInspectionMask.IsAmmoHierarchy(r));
                // Transfer any already captured pooled objects to slot ownership.
                for (int i = hidden.Count - 1; i >= 0; --i)
                    if (ammoCurrent.ContainsKey(hidden[i].value) || AmmoInspectionMask.IsAmmoHierarchy(hidden[i].value))
                    {
                        hidden[i].Restore();
                        hidden.RemoveAt(i);
                    }
            }
            if (inspectionRendererCount != interior.Count)
            {
                inspectionRendererCount = interior.Count;
                MelonLogger.Msg("[Object-195] native inspection renderers tracked=" + inspectionRendererCount);
            }
            ReconcileHidden(found);
            if (ammoCurrent != null)
                ammoMask.Refresh(ammoCurrent);
            nativeHits?.Refresh();
            cases?.Refresh();
            if(!elevation||elevation.Transform!=nativeGun)
                foreach(var item in vehicle.GetComponentsInChildren<AimablePlatform>(true))
                    if(item.Transform==nativeGun){elevation=item;break;}

            scan.Clear();
            found.Clear();
        }

        void ReconcileHidden(HashSet<Renderer> current)
        {
            int detached = 0;
            for (int i = hidden.Count - 1; i >= 0; --i)
            {
                var original = hidden[i];
                if (original.value != null && current.Remove(original.value))
                    continue;
                if (NativeInspection.KeepDetached(vehicle, model.transform, original.value))
                {
                    detached++;
                    continue;
                }
                original.Restore();
                hidden.RemoveAt(i);
            }
            if (detachedCount != detached)
            {
                detachedCount = detached;
                MelonLogger.Msg("[Object-195] native detached renderers retained=" + detached);
            }
            foreach (var r in current)
                hidden.Add(new Original { value = r, enabled = r.enabled, off = r.forceRenderingOff });
        }

        void HideOriginals()
        {
            foreach (var old in hidden)
            {
                var r = old.value;
                if (r == null)
                    continue;
                NativeInspection.Suppress(r);
            }
        }

        void Pose(bool initial)
        {
            if (separation?.InFlight == true || nativeTurret == null || nativeGun == null)
                return;
            var yaw = art["bone_turret"];
            var direction=art.root.InverseTransformDirection(nativeGun.forward);
            Azimuth=Mathf.Atan2(direction.x,direction.z)*Mathf.Rad2Deg;
            yaw.Pose(Quaternion.AngleAxis(Azimuth,Vector3.up));
            var local=yaw.joint.InverseTransformDirection(nativeGun.forward);
            float pitch=Mathf.Atan2(local.y,local.z)*Mathf.Rad2Deg;
            var low=MinimumPitch(Azimuth);
            // The shared mount must obey the 2A42 cradle stop while it is selected.
            // Switching back restores the 2A83 arc, including the rear deck blend.
            if (belts && belts.IsActiveWeapon) low = Mathf.Max(low, -4f);
            if(elevation)
                elevation.LocalEulerLimits=elevation.ReverseLocalEuler ? new Vector2(low,14f) : new Vector2(-14f,-low);
            MainPitch=Mathf.Clamp(pitch,low,14f);
            if(gameHits!=null)MainPitch=gameHits.LoadingPitch(MainPitch);
            SecondaryPitch=Mathf.Clamp(pitch,-4f,40f);
            art["bone_gun"].Pitch(-MainPitch);
            PoseSecondary(yaw.joint);
            skirt.Step(MainPitch);
            innerSeal.Step(MainPitch);
            // Hinge clears the shield throughout the stock -5 to +14 sweep.
            // The old 51 degree visor pulled a tent peak into the cloth.
            float d=MainPitch;
            float lift=-Mathf.Max(0f,Mathf.Min(1.55f*d+17.6f,
                Mathf.Max(1.95f*(d-3f),Mathf.Max(4f*d-16f,6f*d-37f))));
            visor.localRotation=ribs.localRotation=Quaternion.AngleAxis(lift,Vector3.right);
            foreach(var feed in feeds)feed.Step(SecondaryPitch);
        }

        // Both weapons share the GHPC traverse drive. Preserve its current
        // pointing error and use only the selected range to converge the
        // separate 2A42 cradle. Never reference the parked 2A83 or a target
        // transform, and never accumulate corrections from a previous pose.
        void PoseSecondary(Transform turret)
        {
            var traverse = art["bone_mg_aa_h_01"];
            var cradle = art["bone_mg_aa_v_01"];
            traverse.Pose(Quaternion.identity);
            cradle.Pitch(-SecondaryPitch);
            var control = belts ? belts.SelectedControl : null;
            if (!control || !control.StabsActive || control.FcsFault || control.IsInManualMode ||
                !control.SuperelevateWeapon || !(control.CurrentRange >= 25f) ||
                control.CurrentStabMode != GHPC.Weapons.StabilizationMode.WorldPoint)
                return;
            var origin = nativeGun.position;
            var distance = Vector3.Distance(control.AimPoint, origin);
            if (!(distance >= 20f && distance <= 5200f)) return;
            // The cradle rotates about its trunnions. A muzzle-tip based
            // rotation overcorrects by the full tube length at close range.
            var offset = art["emtr_mg_aa_flame_01"].pivot - cradle.pivot;
            var line = turret.InverseTransformDirection(nativeGun.forward * distance + (origin - cradle.joint.position));
            if (line.z <= 0f) return;
            float flat = Mathf.Sqrt(line.x * line.x + line.z * line.z - offset.x * offset.x);
            float forward = Mathf.Sqrt(flat * flat + line.y * line.y - offset.y * offset.y);
            float yaw = (Mathf.Atan2(line.x, line.z) - Mathf.Atan2(offset.x,flat)) * Mathf.Rad2Deg;
            float pitch = (Mathf.Atan2(line.y, flat) - Mathf.Atan2(offset.y,forward)) * Mathf.Rad2Deg;
            traverse.Pose(Quaternion.AngleAxis(yaw, Vector3.up));
            SecondaryPitch = Mathf.Clamp(pitch, -4f, 40f);
            cradle.Pitch(-SecondaryPitch);
        }

        // Match the Blender rear-deck clearance constraint through the 128..142 degree blend.
        internal static float MinimumPitch(float heading)
        {
            float u = Mathf.Clamp01((Mathf.Cos(heading*Mathf.Deg2Rad)+.788010754f)/.172349278f);
            return -4.4f+.6f*Mathf.Cos(Mathf.PI*u);
        }

        internal void BeforeFire()
        {
            if (!ready || separation?.InFlight == true || !isActiveAndEnabled || !nativeTurret || !nativeGun || !model || !vehicle)
                return;
            Pose(false);
            stations?.Align();
        }

        void LateUpdate()
        {
            if (!ready)
                return;
            if (model == null || vehicle == null)
            {
                Destroy(this);
                return;
            }
            try
            {
                separation?.Sync();
                if (TimeForReview())
                    Refresh();
                HideOriginals();
                ammoMask?.Step();
                power?.Tick();
                NativeInspection.Step(inspection);
                separation?.ShowInterior(inspection.Inspecting || AarController.ShowXray);
                surface.Step(inspection.Inspecting);
                lights.Step(inspection.Inspecting);
                fit.Step(left, right, Time.deltaTime);
                Pose(false);
                separation?.RecordPose();
                if (separation?.InFlight != true) stations?.Step();
                nativeHits?.Step();
                fuel?.Step();
                gameHits?.StepInterior(nativeHits);
                covers.Step(gameHits);
                gameHits?.Step();
                cases?.Step();
                if(belts)belts.Cases?.Step(inspection.Inspecting || AarController.InAar);
                smoke?.Step(inspection.Inspecting || AarController.InAar);
                net?.Step(inspection.Inspecting || AarController.InAar || AarController.ShowXray,gameHits,covers,MainPitch);
                apron?.Step(inspection.Inspecting || AarController.InAar);
                if (!reported && Time.unscaledTime - started > 4f)
                {
                    reported = true;
                    MelonLogger.Msg("[" + art.Variant.Key + "] wheel controllers " + left.SourceCount + "/" + right.SourceCount + " supports " + fit.Samples + " offset " + fit.Offset + " native=" + hidden.Count);
                }
            }
            catch (Exception ex) { enabled = false; MelonLogger.Error("[Object-195] animation " + ex); }
        }

        void OnDisable(){apron?.Rest();stations?.Suspend();gameHits?.Suspend();lights?.Suspend();}
        void OnEnable(){if(ready)gameHits?.Resume();}
        void OnDestroy()
        {
            ready = false;
            net?.Release();
            stations?.Release();
            cases?.Release();
            apron?.Release();
            smoke?.Release();
            power?.Release();
            lights?.Suspend();
            skirt?.Release();
            innerSeal?.Release();
            foreach(var flex in feeds)flex.Release();
            foreach (var original in hidden)
                original.Restore();
            hidden.Clear();
            fuel?.Release();
            gameHits?.Release();
            nativeHits?.Release();
            ammoMask?.Release();

            left?.Release();
            right?.Release();
            separation?.Dispose();
            if (model != null)
                Destroy(model);
        }
    }
}
