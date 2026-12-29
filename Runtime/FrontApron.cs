using System.Collections.Generic;
using UnityEngine;
using GHPC.Vehicle;

namespace Kare.Object195
{
    // Flexible rubber below the second row of rivets. Only touch the visual
    // instance. The shell, ERA support, inspection and hit meshes stay rigid.
    internal sealed class FrontApron
    {
        readonly MeshFilter filter;
        readonly Rigidbody body;
        readonly Transform hull;
        readonly Mesh rest;
        readonly Vector3 pivot;
        Vector3[] pos, normal, work, normals;
        Vector4[] tangent, tangents;
        Mesh skin;
        struct Point
        {
            internal int index;
            internal float side, drop, weight, curve;
        }
        Point[] points;
        float lastTick=-1, clock, phase, previous, bounce, bend, twist, roll, rollSpeed;
        float drawn, drawnTwist;
        bool running;

        internal FrontApron(Vehicle vehicle,ExteriorRig rig)
        {
            body=vehicle.GetComponent<Rigidbody>();
            hull=vehicle.transform;
            var part=rig.Mesh("era_front_apron");
            filter=part.GetComponent<MeshFilter>();
            rest=filter.sharedMesh;
            pivot=part.localPosition+rig["root"].pivot;
        }

        void Bind()
        {
            pos=rest.vertices;
            normal=rest.normals;
            tangent=rest.tangents;
            work=(Vector3[])pos.Clone();
            normals=(Vector3[])normal.Clone();
            tangents=(Vector4[])tangent.Clone();
            var list=new List<Point>();
            for(int i=0;i<pos.Length;i++)
            {
                var p=pos[i]+pivot;
                float below=.927f-p.y;
                if(below<=0)continue;
                float span=Mathf.Clamp01(below/.396f);
                list.Add(new Point{index=i,drop=below,weight=span*span,curve=2f*span/.396f,
                    side=Mathf.Clamp(p.x/1.11f,-1f,1f)});
            }
            points=list.ToArray();
            skin=Object.Instantiate(rest);
            skin.name="Object-195 rubber curtain";
            skin.MarkDynamic();
            var bounds=rest.bounds;bounds.Expand(new Vector3(.04f,.18f,.36f));skin.bounds=bounds;
            filter.sharedMesh=skin;
        }

        internal void Step(bool hidden)
        {
            if(!body || !filter || hidden || !filter.gameObject.activeInHierarchy)
            {
                Rest();return;
            }
            float now=Time.fixedTime;
            if(lastTick==now)return;
            var cam=GHPC.Camera.CameraManager.MainCam;
            var centre=filter.transform.position;
            float distance=cam ? (cam.transform.position-centre).sqrMagnitude : 0f;
            if(distance>120f*120f){Rest();return;}
            var speed=hull.InverseTransformDirection(body.GetPointVelocity(centre));
            float dt=now-lastTick;
            if(lastTick<0 || dt>.20f || dt<=0){previous=speed.z;bounce=speed.y;dt=Time.fixedDeltaTime;}
            lastTick=now;
            float accel=(speed.z-previous)/dt;
            float heave=(speed.y-bounce)/dt;
            previous=speed.z;
            bounce=speed.y;
            float turn=hull.InverseTransformDirection(body.angularVelocity).y;
            float drive=Mathf.Clamp01((Mathf.Abs(speed.z)-.22f)/8f);
            if(drive==0 && Mathf.Abs(accel)<.6f && Mathf.Abs(heave)<1.85f && Mathf.Abs(turn)<.05f)
            {
                if(!running)return;
                accel=heave=turn=0f;
                speed.z=0;
            }
            else running=true;
            phase=Mathf.Repeat(phase+dt*(6.5f+Mathf.Abs(speed.z)*.56f),Mathf.PI*2);
            float target=-Mathf.Clamp(accel*.009f+heave*.0025f,-.081f,.076f)
                -Mathf.Clamp(speed.z*Mathf.Abs(speed.z)*.00016f,-.024f,.055f)
                +drive*(Mathf.Sin(phase)*.009f+Mathf.Sin(phase*3)*.003f);
            float side=Mathf.Clamp(turn*.029f,-.024f,.024f)+drive*Mathf.Cos(phase*2)*.007f;
            // Substep only two scalar springs. Keep impacts bounded at low FPS.
            for(float left=dt;left>0;left-=.0125f)
            {
                float h=Mathf.Min(left,.0125f);
                twist+=((target-bend)*290f-13.5f*twist)*h;
                bend=Mathf.Clamp(bend+twist*h,-.106f,.101f);
                rollSpeed+=((side-roll)*206f-11f*rollSpeed)*h;
                roll=Mathf.Clamp(roll+rollSpeed*h,-.033f,.033f);
            }
            if(target==0 && side==0 && Mathf.Abs(bend)+Mathf.Abs(roll)+.06f*(Mathf.Abs(twist)+Mathf.Abs(rollSpeed))<.00065f)
            {
                Rest();return;
            }
            if(!running || now<clock || Mathf.Abs(drawn-bend)+Mathf.Abs(drawnTwist-roll)<.00055f)return;
            clock=now+(distance>40f*40f?.075f:0f);
            if(!skin)Bind();
            Apply(bend,roll);
        }

        void Apply(float flex,float bank)
        {
            drawn=flex;drawnTwist=bank;
            foreach(var v in points)
            {
                int i=v.index;
                float shift=flex+bank*v.side;
                float move=v.weight*shift;
                // Bend the lower run back into its existing curved profile.
                // Originals are immutable, including the exported split normals.
                var a=pos[i];a.z+=move;
                a.y+=move*(move*.63f/v.drop-.266f);
                work[i]=a;
                float slope=-shift*v.curve;
                float c=1f/Mathf.Sqrt(1+slope*slope),s=slope*c;
                var n=normal[i];
                normals[i]=new Vector3(n.x,n.y*c-n.z*s,n.y*s+n.z*c);
                if(tangent.Length!=0)
                {
                    var t=tangent[i];
                    tangents[i]=new Vector4(t.x,t.y*c-t.z*s,t.y*s+t.z*c,t.w);
                }
            }
            skin.SetVertices(work,0,work.Length,UnityEngine.Rendering.MeshUpdateFlags.DontRecalculateBounds);
            skin.normals=normals;
            if(tangents.Length!=0)skin.tangents=tangents;
        }
        internal void Rest()
        {
            if(!running)return;
            running=false;lastTick=-1;
            bend=roll=rollSpeed=twist=0;
            if(skin && (drawn!=0 || drawnTwist!=0))Apply(0,0);
        }
        internal void Release()
        {
            if(!skin)return;
            if(filter && filter.sharedMesh==skin)filter.sharedMesh=rest;
            Object.Destroy(skin);
        }
    }
}
