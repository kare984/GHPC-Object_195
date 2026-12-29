using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GHPC.Effects;
using UnityEngine;

namespace Kare.Object195
{
    internal sealed partial class GameHitBinding
    {
        readonly List<Room> volumes=new List<Room>();
        // Compartment's damage, fire, exits, and rack clusters already hold the
        // component identity. Replace its volume, leaving no old hull behind.
        sealed class Room
        {
            internal MeshCollider collider;
            internal MeshFilter filter;
            internal Transform frame,parent;
            internal Mesh old,oldArt,shape;
            internal Vector3 position,scale;
            internal Quaternion rotation;
            internal void Pose()
            {
                if(!frame||!collider||!parent||collider.transform.parent!=parent)return;
                var tf=collider.transform;
                tf.SetPositionAndRotation(frame.position,frame.rotation);
                var s=parent.lossyScale;var f=frame.lossyScale;
                if(Mathf.Abs(s.x*s.y*s.z)>1e-6f)tf.localScale=new Vector3(f.x/s.x,f.y/s.y,f.z/s.z);
            }
            internal void Release()
            {
                if(!collider)return;
                if(collider.sharedMesh==shape)collider.sharedMesh=old;
                if(filter&&filter.sharedMesh==shape)filter.sharedMesh=oldArt;
                var tf=collider.transform;
                if(tf.parent!=parent)return;
                tf.localPosition=position;tf.localRotation=rotation;tf.localScale=scale;
            }
        }
        // Inner sections of the Object-195 floor, rear deck, sloping nose, ring
        // and roof in the same frame as the Object-195 shell mesh.
        Mesh Volume(string name)
        {
            var rings=new List<Vector3[]>();
            void Hull(float z,float floor,float roof,float width=1.004f)
            {
                rings.Add(new[]{P(-width,floor,z),P(width,floor,z),P(width,roof,z),P(-width,roof,z)});
            }
            if(name=="Engine"){
                Hull(-4.032f,1.03f,1.445f,.974f);
                Hull(-3.34f,.61f,1.463f,1.041f);
                Hull(-1.32f,.58f,1.54f,1.05f);
            }else if(name=="Hull"){
                Hull(-1.322f,.58f,1.593f,1.05f);
                Hull(.89f,.58f,1.607f,1.05f);
                Hull(1.207f,.58f,1.668f,1.05f);
                Hull(2.352f,.58f,1.508f,1.024f);
            }else if(name=="Turret"){
                Hull(-2.21f,2.17f,2.56f,.84f);
                Hull(-1.39f,1.88f,2.602f,1.13f);
                Hull(-.93f,1.618f,2.634f,1.17f);
                Hull(.545f,1.618f,2.579f,1.09f);
                Hull(.924f,1.81f,2.475f,.71f);
            }else throw new InvalidDataException(name);
            var faces=new List<int>();
            var points=rings.SelectMany(r=>r).ToArray();
            var center=points.Aggregate(Vector3.zero,(p,q)=>p+q)/points.Length;
            void Triangle(int a,int b,int c)
            {
                var n=Vector3.Cross(points[b]-points[a],points[c]-points[a]);
                bool reverse=Vector3.Dot(n,points[a]-center)<0;
                faces.Add(a);faces.Add(reverse?c:b);faces.Add(reverse?b:c);
            }
            int count=rings[0].Length;
            for(int j=0;j<rings.Count-1;j++)
                for(int i=0;i<count;i++){
                    int a=j*count+i,b=j*count+(i+1)%count;
                    Triangle(a,b,b+count);Triangle(a,a+count,b+count);
                }
            for(int i=2;i<count;i++){
                int last=points.Length-count;
                Triangle(0,i-1,i);Triangle(last,last+i,last+i-1);
            }
            return Section("Object-195 "+name+" room",points,faces);
        }
        void BindCompartments(IEnumerable<Collider> cells)
        {
            foreach(var mc in cells.OfType<MeshCollider>().Where(c=>c.CompareTag("Compartment")&&c.GetComponent<Compartment>())){
                string name=mc.name.Split(' ')[0];
                var tf=mc.transform;var filter=mc.GetComponent<MeshFilter>();
                var frame=name=="Turret"?view.Frame("bone_turret"):view.Frame("root");
                var room=new Room{collider=mc,filter=filter,frame=frame,parent=tf.parent,
                    position=tf.localPosition,rotation=tf.localRotation,scale=tf.localScale,
                    old=mc.sharedMesh,oldArt=filter?filter.sharedMesh:null,shape=Volume(name)};
                volumes.Add(room);
                mc.sharedMesh=room.shape;
                if(filter)filter.sharedMesh=room.shape;
                room.Pose();
                custom.Add(mc);
            }
            if(volumes.Count!=3)throw new InvalidDataException("Object-195 compartment identities");
        }
    }
}
