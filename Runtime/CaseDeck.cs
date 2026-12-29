using System;
using System.IO;
using System.Reflection;
using UnityEngine;
namespace Kare.Object195
{
    // A read-only, local-space tree for the 195's actual deck. The stock
    // driving colliders are coarser and cannot locate a 30 mm casing.
    // No extra colliders in projectile, visibility, wheel or damage layers.
    internal sealed class CaseDeck
    {
        struct Node { public Vector3 lo,hi; public int end,start,count; }
        struct Face { public Vector3 a,u,v,n; }
        sealed class Tree
        {
            internal readonly string name;
            internal readonly Node[] nodes;
            internal readonly Face[] faces;
            static Vector3 Read(BinaryReader r)=>new Vector3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
            public Tree(BinaryReader r)
            {
                name=r.ReadString();
                nodes=new Node[r.ReadInt32()];
                faces=new Face[r.ReadInt32()];
                for(int i=0;i<nodes.Length;i++)
                    nodes[i]=new Node{lo=Read(r),hi=Read(r),end=r.ReadInt32(),start=r.ReadInt32(),count=r.ReadInt32()};
                for(int i=0;i<faces.Length;i++)
                {
                    var f=new Face{a=Read(r),u=Read(r),v=Read(r)};
                    f.n=Vector3.Cross(f.u,f.v).normalized;
                    faces[i]=f;
                }
            }
            internal bool Test(Vector3 start,Vector3 end,float r,ref float nearest,out Vector3 normal)
            {
                var shift=Vector3.one*r;
                var min=Vector3.Min(start,end)-shift;
                var max=Vector3.Max(start,end)+shift;
                var span=end-start;
                normal=Vector3.zero;
                bool found=false;
                int i=0;
                while(i<nodes.Length)
                {
                    ref var box=ref nodes[i];
                    if(box.hi.x<min.x || box.lo.x>max.x || box.hi.z<min.z || box.lo.z>max.z || box.hi.y<min.y || box.lo.y>max.y)
                    {i=box.end;continue;}
                    i++;
                    for(int j=box.start;j<box.start+box.count;j++)
                    {
                        ref var tr=ref faces[j];
                        var n=tr.n;
                        float len=-Vector3.Dot(n,span);
                        if(Mathf.Abs(len)<1e-7f)continue;
                        if(len<0f){n=-n;len=-len;}
                        float distance=Vector3.Dot(start-tr.a,n);
                        if(distance<0 || distance-r>nearest*len)continue;
                        float f=Mathf.Max(0,(distance-r)/len);
                        var pos=start+span*f-tr.a;
                        if(Vector3.Dot(tr.n,Vector3.Cross(tr.u,pos))<0 ||
                            Vector3.Dot(tr.n,Vector3.Cross(pos,tr.v))<0 ||
                            Vector3.Dot(tr.n,Vector3.Cross(tr.v-tr.u,pos-tr.u))<0)continue;
                        normal=n;nearest=f;found=true;
                    }
                }
                return found;
            }
        }
        static Tree[] all;
        sealed class Frame
        {
            internal Transform mount;
            internal Matrix4x4 inv,from,now,last;
        }
        readonly Frame[] frames;
        float dt;
        internal CaseDeck(ExteriorRig rig)
        {
            if(all==null)
            {
                using(var r=new BinaryReader(typeof(CaseDeck).Assembly.GetManifestResourceStream("deck195.bin")))
                {
                    var trees=new Tree[r.ReadInt32()];
                    for(int i=0;i<trees.Length;i++)trees[i]=new Tree(r);
                    all=trees;
                }
            }
            frames=new Frame[all.Length];
            for(int i=0;i<frames.Length;i++)
            {
                var mount=rig[all[i].name].joint;
                frames[i]=new Frame{mount=mount,now=mount.localToWorldMatrix,inv=mount.worldToLocalMatrix};
            }
        }
        internal void Prepare(float elapsed)
        {
            dt=elapsed;
            foreach(var f in frames)
            {
                f.last=f.now;f.from=f.inv;
                f.now=f.mount.localToWorldMatrix;f.inv=f.mount.worldToLocalMatrix;
            }
        }
        internal void Cast(Vector3 a,Vector3 b,float r,ref Contact hit)
        {
            for(int j=0;j<frames.Length;j++)
            {
                var f=frames[j];
                var start=f.from.MultiplyPoint3x4(a);
                var end=f.inv.MultiplyPoint3x4(b);
                if(!all[j].Test(start,end,r,ref hit.fraction,out var normal))continue;
                hit.normal=f.now.MultiplyVector(normal).normalized;
                var at=Vector3.LerpUnclamped(start,end,hit.fraction);
                hit.velocity=(f.now.MultiplyPoint3x4(at)-f.last.MultiplyPoint3x4(at))/dt;
                hit.surface=f.mount;hit.ours=true;
            }
        }
        internal struct Contact
        {
            internal Transform surface;
            internal bool ours;
            internal float fraction;
            internal Vector3 normal,velocity;
        }
    }
}
