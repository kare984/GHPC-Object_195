using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GHPC.PhysicsHelpers;
using UnityEngine;
using DC=GHPC.Equipment.DestructibleComponent;

namespace Kare.Object195
{
    internal sealed partial class GameHitBinding
    {
        // Object-195 poses in export coordinates. Segment the actual inspection
        // surface, including the hands and the driver's reclined pose. The
        // internal markers belong to the game's existing body-part registry.
        sealed class Body
        {
            internal string role;
            internal Vector3 head,chest,hips;
            internal Vector3[] elbow,palm,knee,ankle,toe;
        }
        static Vector3 P(float x,float y,float z)=>new Vector3(x,y,z);
        // The front seats share a seated pose. Locations in the model frame,
        // incl. separate small offsets at the three individual controls.
        static Body Seated(string role,float x,float dx,float dy)
        {
            Vector3 Mid(float h,float f)=>P(x,h+dy,f+dx);
            Vector3[] Pair(float span,float h,float f)=>new[]{Mid(h,f)-Vector3.right*span,Mid(h,f)+Vector3.right*span};
            return new Body{
                role=role,head=Mid(1.474f,1.518f),chest=Mid(1.212f,1.603f),hips=Mid(.945f,1.708f),
                elbow=Pair(.239f,1.014f,1.765f),palm=Pair(.164f,1.144f,1.979f),
                knee=Pair(.088f,1.01f,2.075f),ankle=Pair(.088f,.720f,2.119f),toe=Pair(.088f,.657f,2.298f)};
        }
        static readonly Body[] poses={Seated("Driver",-.674f,0,0),Seated("Gunner",.0735f,.004f,-.002f),Seated("Commander",.705f,-.004f,.004f)};
        int crewCount;
        sealed class Segment
        {
            internal string name;
            internal Vector3 start,axis;
            internal float inv,radius;
            internal readonly List<int> indices=new List<int>();
            internal float Distance(Vector3 p)
            {
                var v=p-start;
                return (v-axis*Mathf.Clamp01(Vector3.Dot(v,axis)*inv)).magnitude-radius;
            }
        }
        void BindCrew(NativeHitMask mask,RaycastColliderGroup[] groups)
        {
            foreach(var person in poses){
                var role=person.role;
                var group=groups.Single(g=>g.name==role);
                var body=mask.Members(group).Where(c=>c&&c.name.StartsWith("hitzone ",StringComparison.Ordinal))
                    .ToDictionary(c=>c.name.Substring(8),c=>c.GetComponent<DC>());
                if(body.Count!=33||body.Values.Any(d=>!d||d.Unit!=owner))throw new InvalidDataException(role+" crew health");
                var art=view.InteriorArt[role.ToLowerInvariant()+"_xray"];
                var parent=art.transform.parent;
                var segments=new List<Segment>();
                void Surface(string name,Vector3 a,Vector3 b,float radius)
                {
                    segments.Add(new Segment{name=name,start=a,axis=b-a,inv=1f/Mathf.Max(1e-8f,(b-a).sqrMagnitude),radius=radius});
                }
                void Inside(string name,Vector3 a,Vector3 b,float radius)
                {
                    var go=Location(parent,role+" "+name);
                    go.transform.localPosition=(a+b)*.5f;
                    go.transform.localRotation=Quaternion.FromToRotation(Vector3.up,b-a);
                    var hit=go.AddComponent<CapsuleCollider>();
                    hit.radius=radius;hit.height=Vector3.Distance(a,b)+radius*2;
                    Connect(hit,body[name]);
                    crewCount++;
                }
                var head=person.head;var chest=person.chest;var hips=person.hips;
                var neck=Vector3.Lerp(head,chest,.49f);
                var waist=Vector3.Lerp(chest,hips,.55f);
                var shoulder=Vector3.Lerp(chest,neck,.47f);
                Surface("head",head,head+Vector3.up*.065f,.09f);
                Surface("jaw",head+P(0,-.072f,.065f),head+P(0,-.047f,.045f),.059f);
                Surface("neck",neck,neck+Vector3.up*.038f,.076f);
                Surface("spine2 (torso)",Vector3.Lerp(chest,neck,.22f),chest,.136f);
                Surface("spine1",Vector3.Lerp(chest,waist,.54f),waist,.136f);
                Surface("hips",Vector3.Lerp(hips,waist,.34f),hips,.141f);
                for(int i=0;i<2;i++){
                    string side=i==0?"left ":"right ";
                    float sign=i==0?-1:1;
                    var offset=Vector3.right*sign;
                    var sh=shoulder+offset*.19f;
                    var elbow=person.elbow[i];var palm=person.palm[i];
                    var hip=hips+offset*.105f;
                    var knee=person.knee[i];var ankle=person.ankle[i];var toe=person.toe[i];
                    Surface(side+"shoulder",sh,sh-Vector3.up*.034f,.088f);
                    Surface(side+"arm",sh,elbow,.068f);
                    Surface(side+"forearm",elbow,palm,.055f);
                    Surface(side+"hand",palm,palm+(palm-elbow).normalized*.054f,.062f);
                    Surface(side+"upleg",hip,knee,.102f);
                    Surface(side+"leg",knee,ankle,.078f);
                    Surface(side+"foot",ankle,toe,.079f);
                    var eye=head+offset*.031f+P(0,.013f,.069f);
                    Inside(side+"eye",eye,eye+Vector3.forward*.01f,.012f);
                    var lung=chest+offset*.069f;
                    Inside(i==0?"lung L":"lung R",lung-Vector3.up*.061f,lung+Vector3.up*.035f,.045f);
                }
                Inside("brain",head+P(0,.016f,-.015f),head+P(0,.06f,-.015f),.057f);
                Inside("brainstem",head+P(0,-.051f,-.03f),head+P(0,-.023f,-.03f),.018f);
                Inside("heart",chest+P(-.031f,-.048f,.035f),chest+P(-.019f,-.009f,.033f),.036f);
                Inside("guts",waist,Vector3.Lerp(waist,hips,.4f),.086f);
                string[] spine={"spinal 1 (spine above arms)","spinal 2","spinal 3 (spine below arms)","spinal 4","spinal 5"};
                for(int i=0;i<spine.Length;i++){
                    var z=Vector3.back*.052f;
                    Inside(spine[i],Vector3.Lerp(neck,hips,i*.2f)+z,Vector3.Lerp(neck,hips,(i+.84f)*.2f)+z,.017f);
                }
                var shape=view.Query[art.name];
                var vertices=shape.vertices;var faces=shape.triangles;
                for(int i=0;i<vertices.Length;i++)vertices[i]+=art.transform.localPosition;
                for(int i=0;i<faces.Length;i+=3){
                    int a=faces[i],b=faces[i+1],c=faces[i+2];
                    var p=(vertices[a]+vertices[b]+vertices[c])/3f;
                    Segment best=null;float least=float.PositiveInfinity;
                    foreach(var candidate in segments){
                        float f=candidate.Distance(p);
                        if(f<least){least=f;best=candidate;}
                    }
                    best.indices.Add(a);best.indices.Add(b);best.indices.Add(c);
                }
                foreach(var s in segments){
                    if(s.indices.Count==0)throw new InvalidDataException(role+" empty section "+s.name);
                    var go=Location(parent,role+" "+s.name);
                    var hit=go.AddComponent<MeshCollider>();
                    hit.sharedMesh=Section(go.name,vertices,s.indices);
                    Connect(hit,body[s.name]);crewCount++;
                }
            }
            if(crewCount!=99)throw new InvalidDataException("Incomplete Object-195 crew");
        }
    }
}
