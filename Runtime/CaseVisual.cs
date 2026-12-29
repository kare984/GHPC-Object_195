using System;
using System.Collections.Generic;
using GHPC.Vehicle;
using MelonLoader;
using UnityEngine;
using Feed=GHPC.Weapons.AmmoFeed;

namespace Kare.Object195
{
    // Mirror GHPC's visual animation on the supplied rigid bone. The cover and
    // the visual origin are siblings, so opening the lid cannot drag the origin.
    internal sealed class CaseVisual
    {
        readonly Vehicle owner;
        readonly ExteriorRig.Node lid;
        readonly Transform marker,model;
        readonly Dictionary<Feed.ReloadStage,Transform> stages=new Dictionary<Feed.ReloadStage,Transform>();
        readonly Dictionary<MainGun,Transform> legacy=new Dictionary<MainGun,Transform>();
        readonly List<Feed> feeds=new List<Feed>();
        readonly List<AnimatedPart> channels=new List<AnimatedPart>();
        readonly List<MainGun> oldChannels=new List<MainGun>();
        AnimatedPart source;
        readonly Dictionary<Feed.ReloadStage,GameObject> originals=new Dictionary<Feed.ReloadStage,GameObject>();
        readonly Dictionary<Feed.ReloadStage,Vector2> impulses=new Dictionary<Feed.ReloadStage,Vector2>();
        GameObject store;
        // GHPC instantiates the stage object at the marker without a parent. Keep
        // the scaled source activeSelf under an inactive, per-unit storage root.
        // Its scripts and physics only start when an actual case is instantiated.
        void ScaleCase(Feed.ReloadStage e)
        {
            if(originals.ContainsKey(e)||e.EjectedPrefab.name.IndexOf("125mm",StringComparison.OrdinalIgnoreCase)<0)return;
            if(!store)
            {
                store=new GameObject("Object-195 case source");
                store.SetActive(false);
                store.transform.SetParent(model,false);
            }
            var visual=UnityEngine.Object.Instantiate(e.EjectedPrefab,store.transform,false);
            visual.name="Object-195 spent base";
            // Match the authored charge base (180 mm across). The T-72
            // visual already has an oversized rim and a primer-end origin.
            var shape=visual.GetComponentInChildren<MeshFilter>(true);
            if(!shape||!shape.sharedMesh) { UnityEngine.Object.Destroy(visual); return; }
            var bounds=shape.sharedMesh.bounds;
            var local=shape.transform.localScale;
            float width=bounds.size.x*Mathf.Abs(local.x*visual.transform.localScale.x);
            if(width<.001f) { UnityEngine.Object.Destroy(visual);return; }
            visual.transform.localScale*=.180f/width;
            var transit=visual.AddComponent<CaseTransit>();
            transit.Outlet=marker;
            transit.Carrier=owner.GetComponentInParent<Rigidbody>();
            transit.Speed=e.EjectionVelocity;
            transit.Centre=bounds.center.z*local.z*visual.transform.localScale.z;
            impulses.Add(e,new Vector2(e.EjectionVelocity,e.Torque));
            e.EjectionVelocity=e.Torque=0f;
            visual.SetActive(true);
            originals.Add(e,e.EjectedPrefab);
            e.EjectedPrefab=visual;
        }
        int lastCount=-1;
        bool lastDriver,opened,closed;
        float peak;
        public CaseVisual(Vehicle vehicle,ExteriorRig rig)
        {
            owner=vehicle;model=rig.root;lid=rig["bone_ejection_lid"];marker=rig["emtr_shell_casing_main_195"].joint;
            if(lid.joint.parent!=marker.parent||marker.parent!=rig["bone_turret"].joint||
                rig.Mesh("ejection_hatch_195").parent!=lid.joint)
                throw new InvalidOperationException("Unexpected case visual hierarchy");
        }
        bool Owned(Component item)
        {
            return item!=null&&!item.transform.IsChildOf(model)&&item.GetComponentInParent<Vehicle>(true)==owner;
        }
        static bool Named(Transform t)
        {
            return t!=null && string.Equals(t.name,"Ejector",StringComparison.OrdinalIgnoreCase);
        }
        static bool IsCover(AnimatedPart part)
        {
            return Named(part.transform)||Named(part.Transform)||
                (part.StartTransform!=null&&Named(part.StartTransform.parent))||
                (part.EndTransform!=null&&Named(part.EndTransform.parent));
        }
        void Inspect(Feed.ReloadStage[] entries)
        {
            if(entries==null)return;
            foreach(var e in entries)
            {
                if(e==null||e.EjectedPrefab==null||e.EjectionForward==null)continue;
                if(e.EjectionForward==marker)continue;
                // Only a scene reference owned by this vehicle can be replaced.
                // Reject shared prefab assets, other vehicles and unrelated effects.
                if(!Owned(e.EjectionForward))continue;
                stages[e]=e.EjectionForward;
                e.EjectionForward=marker;
                ScaleCase(e);
            }
        }
        public void Refresh()
        {
            owner.GetComponentsInChildren<AnimatedPart>(true,channels);
            source=null;
            foreach(var p in channels)
            {
                if(!Owned(p)||!IsCover(p))continue;
                source=p;
                if(p.isActiveAndEnabled)break;
            }
            owner.GetComponentsInChildren<Feed>(true,feeds);
            foreach(var f in feeds)
            {
                if(!Owned(f))continue;
                Inspect(f.RoundCycleStages);
                Inspect(f.ClipReloadStages);
            }
            owner.GetComponentsInChildren<MainGun>(true,oldChannels);
            foreach(var p in oldChannels)
            {
                if(!Owned(p))continue;
                if(source==null&&Owned(p.EjectionHatch))source=p.EjectionHatch;
                if(p.EjectedCasePrefab==null||p.EjectedCaseSpawnPoint==marker||!Owned(p.EjectedCaseSpawnPoint))continue;
                legacy[p]=p.EjectedCaseSpawnPoint;
                p.EjectedCaseSpawnPoint=marker;
            }
            int bound=0;
            foreach(var pair in stages)if(pair.Key.EjectionForward==marker)bound++;
            foreach(var pair in legacy)if(pair.Key!=null && pair.Key.EjectedCaseSpawnPoint==marker)bound++;
            if(bound!=lastCount||lastDriver!=(source!=null))
            {
                lastCount=bound;lastDriver=source!=null;
                MelonLogger.Msg("[Object-195] case visual marker=emtr_shell_casing_main_195 origins="+bound+
                    " bone=bone_ejection_lid driver="+(source==null?"pending":source.name));
            }
        }
        public void Step()
        {
            float amount=source==null?0f:source.Openness;
            float angle=92f*Mathf.Clamp01(amount);
            lid.Pose(Quaternion.AngleAxis(angle,Vector3.forward));
            peak=Mathf.Max(peak,angle);
            if(!opened&&amount>.8f)
            {
                opened=true;
                MelonLogger.Msg("[Object-195] cover opened bone=bone_ejection_lid origins="+lastCount);
            }
            if(opened&&!closed&&amount<.001f)
            {
                closed=true;
                MelonLogger.Msg("[Object-195] cover returned to rest peak="+peak.ToString("F1"));
            }
        }
        public void Release()
        {
            foreach(var pair in stages)if(pair.Key.EjectionForward==marker)pair.Key.EjectionForward=pair.Value;
            foreach(var pair in legacy)if(pair.Key!=null&&pair.Key.EjectedCaseSpawnPoint==marker)
                pair.Key.EjectedCaseSpawnPoint=pair.Value;
            foreach(var p in originals)
                if(p.Key.EjectedPrefab!=null&&store&&p.Key.EjectedPrefab.transform.parent==store.transform)
                    p.Key.EjectedPrefab=p.Value;
            foreach(var p in impulses){
                p.Key.EjectionVelocity=p.Value.x;
                p.Key.Torque=p.Value.y;
            }
            impulses.Clear();
            if(store) UnityEngine.Object.Destroy(store);
            originals.Clear();stages.Clear();legacy.Clear();
            if(lid.joint!=null)lid.Pose(Quaternion.identity);
        }
    }
}
