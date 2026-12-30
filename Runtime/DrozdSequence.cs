using System;
using GHPC;
using UnityEngine;
using MelonLoader;
using NativeShot = GHPC.Weapons.ShotInfo;

namespace Kare.Object195
{
    // Neither the effect nor the replay holds the pooled incoming LiveRound.
    internal sealed class DrozdTrace
    {
        const string Marker="Drozd-2 interception";
        internal readonly int ShotId, TubeIndex;
        internal readonly Vector3 Origin, Contact, Incoming;
        internal readonly Quaternion Rotation, PayloadRotation;
        internal readonly MeshFilter Payload;
        internal readonly AmmoType Ammo;

        internal Vector3 Axis => Rotation*Vector3.forward;
        internal Vector3 Breakup => Origin+Axis*1.8f;
        internal string Description => Marker+" ("+(TubeIndex<5?"L":"R")+(1+TubeIndex%5)+")";

        internal DrozdTrace(int shotId,int index,Drozd.Tube tube,Vector3 contact,Vector3 incoming,AmmoType ammo,NativeShot.PosRot socket=null)
        {
            ShotId=shotId;
            TubeIndex=index;
            Contact=contact;
            Incoming=incoming.sqrMagnitude>.0001f?incoming.normalized:Vector3.forward;
            Ammo=ammo;
            if(tube==null || !tube.port)return;
            Origin=socket?.Parent ? socket.Parent.TransformPoint(socket.Pos) : tube.port.position;
            Rotation=socket?.Parent ? socket.Parent.rotation*socket.Rot : tube.port.rotation;
            Payload=tube.outside;
            if(Payload)PayloadRotation=Rotation*Quaternion.Inverse(tube.port.rotation)*Payload.transform.rotation;
        }

        // Reading the active shot works across GHPC's disk round-trip and repeated
        // selection of the same shot. Never guess a tube from the tank's current yaw.
        internal static DrozdTrace Read(NativeShot shot)
        {
            string story=shot?.Story?.FinalStory;
            if(string.IsNullOrEmpty(story) || !story.Contains(Marker) || shot.AllShotFrames==null || shot.AllShotFrames.Count==0)
                return null;
            var last=shot.AllShotFrames[shot.AllShotFrames.Count-1];
            if(last==null || last.IsJet || last.HitArmor!=null)return null;
            var vehicle=last.HitVehicle as GHPC.Vehicle.Vehicle;
            var rig=vehicle?vehicle.GetComponent<Drozd>():null;
            if(!rig)return null;
            int index=-1;
            bool legacy=false;
            foreach(string line in story.Split('\n'))
            {
                var label=line.Trim();
                if(label==Marker){legacy=true;break;} // Old saves only recorded the contact.
                if(label.Length!=Marker.Length+5 || !label.StartsWith(Marker+" (",StringComparison.Ordinal) ||
                    label[label.Length-1]!=')')continue;
                char side=label[label.Length-3];
                int slot=label[label.Length-2]-'1';
                if((side!='L' && side!='R') || (uint)slot>=5)return null;
                index=slot+(side=='R'?5:0);
                break;
            }
            if(index<0 && !legacy)return null;
            NativeShot.PosRot socket=null;
            if(rig.ReviewPort && shot.MiscPoses!=null)
                socket=shot.MiscPoses.Find(p=>p.Trans==rig.ReviewPort && p.Parent==vehicle.transform);
            Vector3 contact=last.ParentTransform?last.ParentTransform.TransformPoint(last.LocalPosition):last.WorldPosition;
            return new DrozdTrace(shot.Id,index,index>=0?rig.tubes[index]:null,contact,last.InstantVector,shot.TypeInfo,socket);
        }
    }

    // The hit is settled entirely in Observe. Only the presentation spans frames.
    // Each effect has its own owner, including during simultaneous interceptions.
    internal sealed class DrozdSequence : MonoBehaviour
    {
        internal const float StrikeSeconds=.55f;
        internal DrozdTrace Trace {get;private set;}
        internal int Stage {get;private set;}
        DrozdEffects effects;
        bool replay,controlled;
        float age;
        Transform roundMesh;
        Vector3 meshStart;
        LineRenderer trail;
        readonly LineRenderer[] streaks=new LineRenderer[13];
        readonly Vector3[] offsets=new Vector3[13];

        internal static DrozdSequence Play(DrozdTrace trace,Transform parent,bool synchronized=false)
        {
            var go=new GameObject("Drozd-2 "+(parent?"review ":"live ")+trace.ShotId);
            if(parent)
            {
                go.transform.SetParent(parent,false);
                go.layer=parent.gameObject.layer;
            }
            try
            {
                var sequence=go.AddComponent<DrozdSequence>();
                sequence.replay=parent;
                sequence.controlled=synchronized;
                sequence.Trace=trace;
                sequence.effects=new DrozdEffects(go.transform);
                sequence.Advance(0f);
                return sequence;
            }
            catch {Release(go);throw;}
        }

        internal static void Release(GameObject obj)
        {
            if(!obj)return;
            obj.SetActive(false);
            Destroy(obj);
        }

        void Update()
        {
            if(AarController.InAar!=replay || !Settings.Effects)
            {
                Release(gameObject);
                return;
            }
            if(controlled)return;
            try
            {
                // Loading a busy AAR can take longer than the entire launch.
                // Don't spend the first frame's loading time on the animation.
                float delta=replay?Time.unscaledDeltaTime:Time.deltaTime;
                if(Stage<3)delta=Mathf.Min(delta,replay?.065f:.034f);
                Advance(age+delta);
                if(age>4.2f)Release(gameObject);
            }
            catch(Exception e)
            {
                Release(gameObject);
                MelonLogger.Warning("[Object-195] Drozd animation "+e.Message);
            }
        }

        internal void StrikeComplete()
        {
            Advance(StrikeSeconds);
            controlled=false;
        }

        internal void Advance(float time)
        {
            age=Mathf.Max(age,time);
            float duration=replay?StrikeSeconds:.17f;
            float t=Mathf.Clamp01(age/duration);
            if(Trace.TubeIndex>=0)
            {
                if(Stage==0)
                {
                    Stage=1;
                    roundMesh=effects.Launch(Trace);
                    if(roundMesh)meshStart=roundMesh.position;
                    trail=effects.Streak("Drozd-2 ejection",Trace.Origin,Trace.Origin,.038f,new Color(1,.73f,.27f));
                }
                if(Stage==1)
                {
                    var p=Vector3.Lerp(Trace.Origin,Trace.Breakup,t/.47f);
                    if(roundMesh)roundMesh.position=meshStart+(p-Trace.Origin);
                    if(trail)trail.SetPosition(1,p);
                    if(t<.47f)return;
                    Stage=2;
                    if(roundMesh)Release(roundMesh.gameObject);
                    if(trail)Release(trail.gameObject);
                    effects.Countermeasure(Trace.Breakup,Trace.Axis,Trace.Contact);
                    Fan();
                }
                if(Stage==2)
                {
                    float u=(t-.47f)/.53f;
                    for(int i=0;i<streaks.Length;i++)
                    {
                        var beam=streaks[i];
                        if(!beam)continue;
                        if(t>=1f){Release(beam.gameObject);continue;}
                        var end=Trace.Contact+offsets[i];
                        beam.SetPosition(0,Vector3.Lerp(Trace.Breakup,end,u-.17f));
                        beam.SetPosition(1,Vector3.Lerp(Trace.Breakup,end,u+.02f));
                    }
                }
            }
            if(t>=1f && Stage<3)
            {
                Stage=3;
                effects.Burst(Trace.Ammo,Trace.Contact,Trace.Incoming);
            }
        }

        void Fan()
        {
            Vector3 path=Trace.Contact-Trace.Breakup;
            var right=Vector3.Cross(path,Vector3.up).normalized;
            if(right.sqrMagnitude<.1f)right=Vector3.right;
            var up=Vector3.Cross(right,path).normalized;
            for(int i=0;i<streaks.Length;i++)
            {
                float angle=i*2.39996f;
                offsets[i]=(right*Mathf.Cos(angle)+up*Mathf.Sin(angle))*(i*.12f);
                streaks[i]=effects.Streak("Drozd-2 directed fragments",Trace.Breakup,Trace.Breakup,
                    i==0?.047f:.023f,new Color(1,.8f,.4f));
            }
        }
    }
}
