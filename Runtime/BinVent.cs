using System;
using GHPC;
using GHPC.Audio;
using GHPC.Camera;
using GHPC.Effects;
using MelonLoader;
using UnityEngine;

namespace Kare.Object195
{
    // Presentation only. No compartment fire, projectiles, pooled damage objects
    // or writes to the shared effects database. Mount on the fixed rim, not the lid.
    internal sealed class BinVent : MonoBehaviour
    {
        static int active,close;
        bool detailed,counted;
        GameObject burst,flames,smoke;
        float started;
        bool roof,ignited,flashed,spent,cleared;

        internal static void Begin(ExteriorRig rig,bool roof)
        {
            if(AarController.InAar)return;
            var joint=rig["bone_turret"];
            var local=(roof?new Vector3(1.064f,2.795f,-1.187f):new Vector3(.165f,2.52f,-2.231f))-joint.pivot;
            var camera=CameraManager.MainCam;
            var point=joint.joint.TransformPoint(local);
            var d2=camera?(camera.transform.position-point).sqrMagnitude:0f;
            // Reserve two close slots. Bin damage and covers never depend on the
            // camera or budget. Optical zoom still gets the distant flash.
            bool near=d2<90f*90f && close<2;
            if(!near && (active-close>=4 || d2>2200f*2200f))return;
            var marker=new GameObject(roof?"Object-195 feed vent":"Object-195 bustle vent");
            var vent=marker.AddComponent<BinVent>();
            vent.roof=roof;
            vent.counted=true;
            active++;
            vent.detailed=near;
            if(near)close++;
            vent.started=Time.time;
            marker.transform.SetParent(joint.joint,false);
            marker.transform.localPosition=local;
        }
        void OnDestroy()
        {
            if(!counted)return;
            active--;
            if(detailed)close--;
            counted=false;
        }

        // GHPC stores several sizes in a single prefab. Only instantiate the
        // requested sprite group once, never the full bank of larger fires.
        GameObject Group(GameObject library,float size,Vector3 outward,string name)
        {
            if(!library)return null;
            var bank=library.GetComponentInChildren<NonScalableParticleSystem>(true);
            if(!bank || bank.SizeIncrements==null)return null;
            NonScalableParticleSystem.ParticleScaleIncrement pick=null;
            foreach(var set in bank.SizeIncrements)
                if(set!=null && size>set.UseAboveRatio && set.ParticlePrefabs!=null && set.ParticlePrefabs.Length!=0 &&
                    (pick==null || pick.UseAboveRatio<set.UseAboveRatio))pick=set;
            if(pick==null)return null;
            var index=(GetInstanceID()&0x7fffffff)%pick.ParticlePrefabs.Length;
            var prefab=pick.ParticlePrefabs[index];
            if(!prefab)return null;
            var instance=Instantiate(prefab,transform,false);
            instance.name=name;
            bool flare=name=="First flash",feed=name=="Afterburn";
            // A whole native hatch explosion swamps the roof at this scale.
            // Rescale motion and sprites (including world-space modules).
            float extent=flare?(roof?.42f:.50f):feed?(roof?.46f:.56f):(roof?.51f:.58f);
            var anchor=instance.transform;
            anchor.localPosition=Vector3.zero;
            if(bank.Orientation==FireParticleSystemOrientation.YOut)
                anchor.localRotation=Quaternion.FromToRotation(Vector3.up,outward);
            else if(bank.Orientation==FireParticleSystemOrientation.ZOut)
                anchor.localRotation=Quaternion.FromToRotation(Vector3.forward,outward);
            var systems=instance.GetComponentsInChildren<ParticleSystem>(true);
            int remaining=detailed?(name=="First flash"?10:name=="Afterburn"?24:9):6;
            // Keep only the flash, fire, small embers and smoke. Remove all
            // dynamic lights, distortion, debris and secondary trails.
            foreach(var light in instance.GetComponentsInChildren<Light>(true))light.enabled=false;
            foreach(var ps in systems){
                // Even a single prewarmed fuel-ball sprite can cover the whole
                // turret. Clear the pooled initial size before scaling modules.
                ps.Stop(false,ParticleSystemStopBehavior.StopEmittingAndClear);
                string label=ps.name;
                bool sparks=label.Contains("Ember");
                bool omit=label.Contains("Distortion") || label.Contains("Light") || label.Contains("Debris") ||
                    label.Contains("Turbulence") || label.Contains("Trail") || (sparks&&!detailed);
                if(omit || remaining==0){
                    ps.Stop(false,ParticleSystemStopBehavior.StopEmittingAndClear);
                    var emission=ps.emission;emission.enabled=false;
                    var draw=ps.GetComponent<ParticleSystemRenderer>();
                    if(draw)draw.enabled=false;
                    continue;
                }
                var main=ps.main;
                main.startSizeMultiplier*=extent;
                if(main.startSize3D){
                    main.startSizeYMultiplier*=extent;
                    main.startSizeZMultiplier*=extent;
                }
                main.startSpeedMultiplier*=extent;
                if(flare)main.startLifetimeMultiplier*=.42f;
                else if(feed)main.startLifetimeMultiplier*=.90f;
                var shape=ps.shape;
                if(shape.enabled)shape.scale*=extent;
                if(ps.transform!=anchor)ps.transform.localPosition*=extent;
                var cap=name=="Afterburn"?(sparks?5:19):name=="First flash"?2:9;
                main.maxParticles=Mathf.Min(remaining,Mathf.Min(cap,main.maxParticles));
                remaining-=main.maxParticles;
                var collision=ps.collision;collision.enabled=false;
                var lights=ps.lights;lights.enabled=false;
                var trail=ps.trails;trail.enabled=false;
                var children=ps.subEmitters;children.enabled=false;
                var renderer=ps.GetComponent<ParticleSystemRenderer>();
                if(renderer){renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;renderer.receiveShadows=false;}
                if(!ps.isPlaying)ps.Play(false);
            }
            instance.SetActive(true);
            return instance;
        }
        void Ignite()
        {
            var outward=roof?new Vector3(.19f,1,0).normalized:new Vector3(0,.12f,-1).normalized;
            var rise=roof?outward:new Vector3(0,.66f,-1).normalized;
            var position=transform.position;
            var manager=ParticleEffectsManager.Instance;
            if(manager){
                burst=Group(manager.GetFireBurstPrefab(FlammableSourceType.CrewHatch),2f,outward,"First flash");
                if(detailed)flames=Group(manager.GetFirePrefab(FlammableSourceType.SmallHole),
                    roof?1.1f:1.25f,outward,"Afterburn");
                smoke=Group(manager.GetSmokePrefab(FlammableSourceType.SmallHole),roof?.5f:.95f,rise,"Vent smoke");
            }
            if(!burst || !smoke)DrozdEffects.Vent(position,transform.TransformDirection(outward),roof?.72f:1f,!burst,!smoke);
            if(CameraManager.MainCam && (CameraManager.MainCam.transform.position-position).sqrMagnitude<90000f &&
                FMODUnity.RuntimeManager.IsInitialized && !VehicleAudioManager.FireBurstEvent.IsNull)
                FmodGenericAudioManager.PlayOneShotWithCameraSoundDelay(VehicleAudioManager.FireBurstEvent,
                    position,(FmodParameters.CombinedFlameHeight,roof?1.1f:2.2f));
        }
        static void Finish(GameObject effect)
        {
            if(effect)foreach(var ps in effect.GetComponentsInChildren<ParticleSystem>(true))
                ps.Stop(false,ParticleSystemStopBehavior.StopEmitting);
        }
        void LateUpdate()
        {
            float age=Time.time-started;
            if(age>(detailed?7.2f:4f) || age<0 || AarController.InAar){Destroy(gameObject);return;}
            if(!ignited && age>=.035f){
                ignited=true;
                try{Ignite();}
                catch(Exception e){MelonLogger.Warning("[Object-195] external rack effect: "+e.Message);}
            }
            if(!flashed && age>(roof?.26f:.36f)){
                flashed=true;
                Finish(burst);
            }
            if(!spent && age>(roof?1.25f:1.95f)){
                spent=true;
                Finish(flames);
            }
            if(!cleared && age>(detailed?(roof?3.25f:4.45f):1.32f)){
                cleared=true;Finish(smoke);
            }
        }
    }
}
