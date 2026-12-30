using System;
using System.Collections.Generic;
using GHPC;
using GHPC.Vehicle;
using GHPC.Weapons;
using GHPC.Player;
using UnityEngine;
using HarmonyLib;
using MelonLoader;
using NativeShotInfo = GHPC.Weapons.ShotInfo;

namespace Kare.Object195
{
    // Vehicle-local game ability. Authored socket rotation is baked from
    // each tube and payload pair; never use the donor's root or camera.
    internal sealed class Drozd : MonoBehaviour
    {
        internal sealed class Tube
        {
            internal string key;
            internal Transform port;
            internal MeshFilter outside,inside;
            internal bool used;
            internal bool Ready => !used && outside && outside.gameObject.activeInHierarchy && port && port.gameObject.activeInHierarchy;
        }
        static readonly List<Drozd> mounted=new List<Drozd>();
        internal static bool Any=>mounted.Count!=0;
        static readonly AccessTools.FieldRef<LiveRound,bool> detonated=AccessTools.FieldRefAccess<LiveRound,bool>("_detonated");
        static readonly AccessTools.FieldRef<LiveRound,bool> failed=AccessTools.FieldRefAccess<LiveRound,bool>("_failedToDetonate");
        static readonly AccessTools.FieldRef<LiveRound,int> impact=AccessTools.FieldRefAccess<LiveRound,int>("_impactEffectCount");
        static readonly AccessTools.FieldRef<LiveRound,bool> otherFx=AccessTools.FieldRefAccess<LiveRound,bool>("_didNonTerrainImpactVfx");
        static readonly System.Reflection.FieldInfo wireEnd=typeof(ATGMWire).GetField("endPoint",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance);
        internal readonly Tube[] tubes=new Tube[10];
        readonly RaycastHit[] obstacles=new RaycastHit[24];
        Vehicle owner;
        Transform frame;
        internal Transform ReviewPort {get;private set;}
        Vector3 centre;
        VisualBinding skin;
        LaserWarning warning;
        bool fault;
        float lastReport=-10;
        internal int Intercepts {get;private set;}
        internal bool DemonstrationInhibited {get;set;}
        internal Vector3 Centre=>frame.TransformPoint(centre);
        internal void Mount(Vehicle vehicle,ExteriorRig rig,CompositeView view,VisualBinding visual)
        {
            owner=vehicle;frame=rig["bone_turret"].joint;
            skin=visual;
            LaserWarning.Arm(owner);
            warning=owner.GetComponent<LaserWarning>();
            centre=Vector3.zero;
            for(int i=0;i<tubes.Length;i++)
            {
                string tag=(i<5?"l_":"r_")+(1+i%5).ToString("00");
                var node=rig["emtr_aps_"+tag].joint;
                var key="aps_round_"+tag;
                tubes[i]=new Tube{key=key,port=node,outside=rig.Mesh(key).GetComponent<MeshFilter>(),inside=view.InteriorArt[key+"_xray"]};
                centre+=frame.InverseTransformPoint(node.position);
            }
            centre/=tubes.Length;
            mounted.Add(this);
            DrozdReplay.Ensure();
        }
        void OnDestroy()
        {
            mounted.Remove(this);
            if(ReviewPort)Destroy(ReviewPort.gameObject);
        }
        internal int Count(int start)
        {
            int n=0;
            for(int i=start;i<start+5;i++)if(tubes[i]!=null && tubes[i].Ready)n++;
            return n;
        }
        internal static void ReadPanel()
        {
            var unit=PlayerInput.Instance?.CurrentPlayerUnit;
            var d=unit?unit.GetComponent<Drozd>():null;
            SosnaHud.DefenseLeft=d?d.Count(0):-1;
            SosnaHud.DefenseRight=d?d.Count(5):-1;
            SosnaHud.Smoke=d && d.skin?d.skin.SmokeRemaining:-1;
            SosnaHud.WarningOn=d && d.warning && d.warning.Read(out SosnaHud.AlertBearing);
        }
        internal bool Eligible(float speed)=>Settings.ActiveProtection && speed>=Settings.Minimum && speed<=Settings.Maximum;
        internal int Select(Vector3 point)
        {
            var v=frame.InverseTransformDirection(point-Centre);
            if(v.sqrMagnitude<1e-6f)return -1;
            float yaw=Mathf.Atan2(v.x,v.z)*Mathf.Rad2Deg;
            float pitch=Mathf.Atan2(v.y,Mathf.Sqrt(v.x*v.x+v.z*v.z))*Mathf.Rad2Deg;
            float best=999f;
            float az=Settings.HalfAngle,el=Settings.Vertical;
            int id=-1;
            for(int i=0;i<tubes.Length;i++)
            {
                var t=tubes[i];
                if(!t.Ready)continue;
                var a=frame.InverseTransformDirection(t.port.forward);
                float angle=Mathf.Abs(Mathf.DeltaAngle(Mathf.Atan2(a.x,a.z)*Mathf.Rad2Deg,yaw));
                float up=Mathf.Abs(Mathf.Asin(Mathf.Clamp(a.y,-1f,1f))*Mathf.Rad2Deg-pitch);
                if(angle>az+.001f || up>el+.001f)continue;
                float score=angle+up*.1f;
                if(score>=best)continue;
                best=score;id=i;
            }
            return id;
        }
        bool Clear(Vector3 a,Vector3 b)
        {
            var delta=b-a;
            if(delta.sqrMagnitude<.0001f)return true;
            int n=Physics.RaycastNonAlloc(a,delta.normalized,obstacles,delta.magnitude,(1<<0)|(1<<14)|(1<<18)|(1<<29),QueryTriggerInteraction.Ignore);
            for(int i=0;i<n;i++)
            {
                var hit=obstacles[i].collider;
                if(hit && GHPC.Utility.CodeUtils.GetParentUnitFollowAware(hit.transform)!=owner)return false;
            }
            return true;
        }
        internal bool Observe(LiveRound round,float tick)
        {
            if(DemonstrationInhibited || fault || !owner || owner.Destroyed || owner.Neutralized || !frame || !isActiveAndEnabled ||
                ReferenceEquals(round.Shooter,owner) || ReferenceEquals(round.ShotInfo.Shooter,owner))return false;
            var ammo=round.Info;
            float speed=round.Guided?ammo.MuzzleVelocity:round.CurrentSpeed;
            if(!Eligible(speed))return false;
            // Stock standalone missiles (including 9M111) have Caliber == 0.
            // GHPC stores their size in the projectile radius, not a launcher bore.
            float caliber=ammo.GetFinalCaliber();
            if(!(caliber>0f))caliber=ammo.Radius*2000f;
            if(!(caliber>=Settings.MinCaliber) || float.IsInfinity(caliber))return false;
            var p=round.transform.position;
            Vector3 d=Centre-p;
            float radius=Settings.InterceptRadius;
            float reach=speed*tick+radius;
            if(d.sqrMagnitude>reach*reach)return false;
            Vector3 direction=round.transform.forward;
            if(round.Guided && round.GoalVector.sqrMagnitude>.001f)
                direction=Vector3.RotateTowards(direction,round.GoalVector.normalized,Mathf.Max(0f,ammo.TurnSpeed)*tick,0);
            float along=Vector3.Dot(direction,d);
            if(along<=0)return false;
            float miss=(d-direction*along).sqrMagnitude;
            if(miss>Settings.MissRadius*Settings.MissRadius || miss>=radius*radius)return false;
            float step=Mathf.Max(0,along-Mathf.Sqrt(radius*radius-miss));
            if(step>speed*tick)return false;
            Vector3 stop=p+direction*step;
            int id=Select(stop);
            if(id<0 || !Clear(p,stop) || !Clear(tubes[id].port.position,stop))return false;
            var tube=tubes[id];
            tube.used=true;
            Intercepts++;
            tube.inside.gameObject.SetActive(false);
            tube.outside.gameObject.SetActive(false);
            var trace=new DrozdTrace(round.ShotInfo.Id,id,tube,stop,direction,ammo);
            try
            {
                if(Settings.Effects)DrozdSequence.Play(trace,null);
                var player=PlayerInput.Instance;
                if(player && player.CurrentPlayerUnit==owner && Time.time-lastReport>.6f)
                {
                    lastReport=Time.time;
                    player.Alert?.AddAlertMessage("DROZD-2   "+Count(0)+"  /  "+Count(5),1.65f);
                }
            }
            catch(Exception ex){MelonLogger.Warning("[Object-195] Drozd effects "+ex.Message);}
            Finish(round,trace,owner);
            return true;
        }
        void Finish(LiveRound round,DrozdTrace trace,Vehicle vehicle)
        {
            round.transform.position=trace.Contact;
            failed(round)=true;
            impact(round)=1;
            otherFx(round)=true;
            // The intercepted projectile is released before the wire's next
            // FixedUpdate. Detach only a visual line still bound to that round.
            try
            {
                if(round.Guided && round.Shooter && wireEnd!=null)
                    foreach(var wire in round.Shooter.GetComponentsInChildren<ATGMWire>(true))
                        if(wire && wire.startPoint && (Transform)wireEnd.GetValue(wire)==round.transform)
                        {
                            wire.SetEndPoint(wire.startPoint);
                            wire.Reset();
                        }
            }
            catch(Exception ex){MelonLogger.Warning("[Object-195] Drozd wire "+ex.Message);}
            try{RecordInterception(round,trace,vehicle);}
            catch(Exception ex){MelonLogger.Warning("[Object-195] Drozd replay "+ex.Message);}
            try{round.Detonate();}
            finally{round.ForceDestroy();}
        }
        internal static void Install(HarmonyLib.Harmony h)
        {
            h.Patch(AccessTools.Method(typeof(LiveRound),"DoUpdate"),prefix:new HarmonyMethod(typeof(Drozd),nameof(BeforeRound)));
            DrozdReplay.Install(h);
        }
        static bool BeforeRound(LiveRound __instance,float __0)
        {
            if(MissileFlight.Any && __instance && __instance.Guided)MissileFlight.Prepare(__instance,__0);
            if(!Any || !Settings.ActiveProtection || !__instance || __instance.Pooled || __instance.IsDestroyed || __instance.IsSpall ||
                __instance.Info==null || __instance.ShotInfo==null || __0<=0 || Time.timeScale<=0 || AarController.InAar || detonated(__instance))return true;
            for(int i=0;i<mounted.Count;i++)
            {
                var d=mounted[i];if(!d || d.fault)continue;
                try{if(d.Observe(__instance,__0))return false;}
                catch(Exception e)
                {
                    d.fault=true;
                    MelonLogger.Error("[Object-195] Drozd-2 "+e);
                }
            }
            return true;
        }
        void RecordInterception(LiveRound round, DrozdTrace trace, Vehicle protectedVehicle)
        {
            var contact=trace.Contact;
            var shot = round.ShotInfo;
            if (shot == null)
                return;
            shot.IsHit=true;
            shot.StopPosition=contact;
            shot.Story=round.Story;
            if(shot.Story!=null)
            {
                if(shot.Story.ImpactTime<=0f)shot.Story.ImpactTime=SceneController.MissionTime;
                shot.Story.TryAddStoryEvent(trace.Description);
            }
            // An APS stops the round before penCheck creates a terminal frame. AAR needs
            // that frame and the protected unit for its hit/player filters and poses.
            // This is a non-damaging interception record, with no armor penetration.
            var parent = protectedVehicle != null ? protectedVehicle.transform : null;
            // The shot-camera replay requires an approach leg before its terminal leg.
            if (shot.AllShotFrames.Count == 0)
                shot.AllShotFrames.Add(new NativeShotInfo.ShotSubHitInfo(shot.StartPosition, shot.StartPosition, round.transform.forward, null, null, null, false));
            // Use the native serializable frame directly, without NotifyStruck: APS
            // metadata must not generate an artificial physical hit/AI damage response.
            shot.AllShotFrames.Add(new NativeShotInfo.ShotSubHitInfo(parent != null ? parent.InverseTransformPoint(contact) : contact, contact, trace.Incoming, parent, null, protectedVehicle, false));
            if (protectedVehicle != null)
            {
                shot.RegisterUnitToStatusList(protectedVehicle, false);
                if (GHPC.Player.PlayerInput.Instance != null && GHPC.Player.PlayerInput.Instance.CurrentPlayerUnit == protectedVehicle)
                {
                    shot.HitPlayerUnit = true;
                    shot.HitPlayerUnitFirst = shot.HitUnits.Count == 1;
                }
            }

            shot.Distance = Vector3.Distance(shot.StartPosition, contact);
            shot.ForceUnitPoses();
            shot.TempUnitPoses = false;
            // Use a genuine pose transform, separate from the articulated turret.
            // Replaying the socket may never reparent or move a live launcher.
            if(!ReviewPort)
            {
                ReviewPort=new GameObject("Drozd-2 review port").transform;
                ReviewPort.SetParent(parent,false);
            }
            ReviewPort.SetPositionAndRotation(trace.Origin,trace.Rotation);
            shot.MiscPoses.Add(new NativeShotInfo.PosRot(ReviewPort,ReviewPort.localPosition,ReviewPort.localRotation,parent));
            var review=DrozdReplay.Ensure();
            if(review && Settings.Effects)
            {
                var lane=RangeDefense.Current;
                if(lane && lane.Running && lane.ActiveProtection && lane.Defender==protectedVehicle && lane.Attacker==round.Shooter)
                    review.MarkDemonstration(shot.Id);
            }
        }
    }
}
