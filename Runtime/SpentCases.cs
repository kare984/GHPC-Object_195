using System;
using System.Collections.Generic;
using GHPC;
using GHPC.Vehicle;
using GHPC.Camera;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;
using Clock=System.Diagnostics.Stopwatch;

namespace Kare.Object195
{
    // One small visual per Fired event. Swept contacts, no colliders that
    // can obstruct projectiles, trip AI, exert forces or affect suspension.
    internal sealed class SpentCases
    {
        const int Capacity=54;
        const float Lifetime=5.25f, Radius=.019f, Half=.063f;
        const int WorldMask=(1<<0)|(1<<7)|(1<<8)|(1<<12)|(1<<13)|(1<<14)|(1<<18)|(1<<19)|(1<<22)|(1<<29);
        sealed class Shell
        {
            internal Transform obj,landed;
            internal Vector3 position,velocity,spin,local;
            internal Quaternion rotation,pose;
            internal float age;
            internal int contacts;
            internal bool active,sleep,deck,world;
        }
        readonly Rigidbody body;
        readonly Transform chassis,port,receiver;
        readonly System.Random rng;
        readonly GameObject group;
        readonly CaseDeck deck;
        readonly Shell[] pool=new Shell[Capacity];
        readonly RaycastHit[] scratch=new RaycastHit[32];
        readonly Material finish;
        readonly Mesh casing;
        readonly Texture2D palette;
        int cursor,stamp;
        internal int Ejected,Recycled,Active,Peak,Forced,DeckContacts,WorldContacts,OnDeck,OnGround,Asleep,Hidden;
        internal long Ticks,Steps,Worst;
        internal bool Measure;
        internal SpentCases(Vehicle v,ExteriorRig rig)
        {
            chassis=v.transform;
            port=rig["emtr_shell_casing_secondary_195"].joint;
            receiver=rig["bone_mg_aa_v_01"].joint;
            body=v.GetComponent<Rigidbody>();
            rng=new System.Random(v.GetInstanceID());
            group=new GameObject("Object-195 • 2A42 brass");
            deck=new CaseDeck(rig);
            casing=Build(out palette);
            finish=new Material(Shader.Find("Standard")){name="Object-195 • burnished brass",mainTexture=palette,enableInstancing=true};
            finish.SetFloat("_Metallic",.47f);
            finish.SetFloat("_Glossiness",.46f);
            for(int i=0;i<Capacity;i++)
            {
                var go=new GameObject("30 mm • "+(i+1).ToString("00"));
                go.layer=19;
                go.SetActive(false);
                go.transform.SetParent(group.transform,false);
                go.AddComponent<MeshFilter>().sharedMesh=casing;
                var mr=go.AddComponent<MeshRenderer>();
                mr.sharedMaterial=finish;mr.shadowCastingMode=ShadowCastingMode.Off;
                mr.lightProbeUsage=LightProbeUsage.Off;mr.reflectionProbeUsage=ReflectionProbeUsage.Off;
                mr.motionVectorGenerationMode=MotionVectorGenerationMode.ForceNoMotion;
                pool[i]=new Shell{obj=go.transform};
            }
        }
        static Mesh Build(out Texture2D colors)
        {
            // A rolled lip, a recessed dark mouth, an extractor groove and a
            // contrasting base. All rings and end faces share a single material.
            const int sides=14;
            float[] heights={-83,-83,-82,-82,-81,-77,-76,-74,-70,-67,46,57,79,82,82,80,40,39};
            float[] radii={0,5,6,18,20.6f,20.6f,18.4f,18.4f,20,20,18.1f,16,16,15.8f,14.3f,14.3f,15,0};
            var shades=new[]{0x422915,0xb18b57,0x79532e,0xc29955,0xe0b86e,0xb18a4a,0x624322,0x674921,0xcaa565,0xb18a4a,0xb49661,0x856234,0x9e743f,0xc4a572,0x594632,0x281d13,0x1e1811,0x0c0907};
            colors=new Texture2D(1,heights.Length,TextureFormat.RGB24,false){name="Case patina",wrapMode=TextureWrapMode.Clamp};
            var pts=new List<Vector3>();var uv=new List<Vector2>();var tri=new List<int>();
            for(int k=0;k<heights.Length;k++)
            {
                int c=shades[k];colors.SetPixel(0,k,new Color32((byte)(c>>16),(byte)(c>>8),(byte)c,255));
                for(int i=0;i<sides;i++)
                {
                    float a=2*Mathf.PI*i/sides;
                    pts.Add(new Vector3(Mathf.Cos(a)*radii[k],Mathf.Sin(a)*radii[k],heights[k])*.001f);
                    uv.Add(new Vector2(.5f,(k+.5f)/heights.Length));
                    if(k==0)continue;
                    int p=(k-1)*sides+i,q=(k-1)*sides+(i+1)%sides;
                    if(k>1){tri.Add(p);tri.Add(q);tri.Add(q+sides);}
                    if(k+1<heights.Length){tri.Add(p);tri.Add(q+sides);tri.Add(p+sides);}
                }
            }
            colors.Apply(false,true);
            var mesh=new Mesh{name="2A42 • hollow case"};
            mesh.SetVertices(pts);mesh.SetUVs(0,uv);mesh.SetTriangles(tri,0);
            mesh.RecalculateNormals();mesh.RecalculateBounds();mesh.UploadMeshData(true);
            return mesh;
        }
        float Pick(float low,float high)=>(float)(low+(high-low)*rng.NextDouble());
        internal void Eject()
        {
            if(!port||!group)return;
            Ejected++;
            var s=pool[cursor];cursor=(cursor+1)%pool.Length;
            if(s.active){Forced++;Retire(s);}
            s.active=true;s.sleep=s.deck=s.world=false;
            s.landed=null;s.contacts=0;s.age=0;
            Vector3 up=port.forward,along=receiver.forward,across=receiver.right;
            s.position=port.position+up*.019f;
            s.rotation=Quaternion.AngleAxis(Pick(-11,11),up)*receiver.rotation;
            s.velocity=(body?body.GetPointVelocity(s.position):Vector3.zero)+up*Pick(3.15f,4.9f)
                +across*Pick(-2.45f,1.55f)+along*Pick(-2.0f,1.45f);
            s.spin=across*Pick(-880,880)+along*Pick(-930,930)+up*Pick(-370,370);
            s.obj.SetPositionAndRotation(s.position,s.rotation);
            s.obj.gameObject.SetActive(true);
            Active++;
            if(Active>Peak)Peak=Active;
        }
        void Retire(Shell s)
        {
            if(s.sleep)Asleep--;
            s.obj.gameObject.SetActive(false);
            s.landed=null;s.active=false;Active--;Recycled++;
        }
        void Trace(Vector3 a,Vector3 b,ref CaseDeck.Contact hit,bool close)
        {
            if(close)deck.Cast(a,b,Radius,ref hit);
            Vector3 step=b-a;
            float distance=step.magnitude;
            if(distance<.00001f)return;
            int count=Physics.SphereCastNonAlloc(a,Radius,step/distance,scratch,distance*hit.fraction,WorldMask,QueryTriggerInteraction.Ignore);
            for(int i=0;i<count;i++)
            {
                var h=scratch[i];
                if(h.distance<=0 || h.distance>distance*hit.fraction)continue;
                var t=h.collider.transform;
                if(t==chassis||t.IsChildOf(chassis))continue;
                hit.normal=h.normal;hit.fraction=h.distance/distance;
                var rb=h.rigidbody;
                hit.velocity=rb?rb.GetPointVelocity(h.point):Vector3.zero;
                hit.surface=t;hit.ours=false;
            }
        }
        void Fly(Shell s,float dt)
        {
            Vector3 g=Physics.gravity;
            var target=s.position+(s.velocity+g*(.5f*dt))*dt;
            var rot=Quaternion.Euler(s.spin*dt)*s.rotation;
            var hit=new CaseDeck.Contact{fraction=1f};
            if(s.age>.075f || Vector3.Dot(s.velocity,port.forward)<0f)
            {
                bool near=(target-chassis.position).sqrMagnitude<87;
                var a=(s.rotation*Vector3.forward)*Half;var b=(rot*Vector3.forward)*Half;
                Trace(s.position-a,target-b,ref hit,near);
                Trace(s.position+a,target+b,ref hit,near);
                Trace(s.position,target,ref hit,near);
            }
            s.velocity+=g*dt;
            if(!hit.surface)
            {
                s.position=target;s.rotation=rot;
            }
            else
            {
                if(hit.ours&&!s.deck){DeckContacts++;s.deck=true;}
                if(!hit.ours&&!s.world){WorldContacts++;s.world=true;}
                Vector3 n=hit.normal;
                float w=hit.fraction;
                s.position=Vector3.LerpUnclamped(s.position,target,w)+n*.0012f+hit.velocity*((1-w)*dt);
                s.rotation=Quaternion.SlerpUnclamped(s.rotation,rot,w);
                Vector3 relative=s.velocity-hit.velocity;
                float incoming=Vector3.Dot(n,relative);
                var along=Vector3.ProjectOnPlane(relative,n);
                float normalSpeed=Mathf.Max(-incoming,0);
                s.contacts++;
                s.velocity=hit.velocity+along*.64f+n*(normalSpeed*Pick(.16f,.31f));
                s.spin=s.spin*.53f+Vector3.Cross(n,along)*75f;
                if(n.y>.58f && (normalSpeed<1.65f || s.contacts>3))
                {
                    Vector3 axis=s.rotation*Vector3.forward;
                    Vector3 flat=Vector3.ProjectOnPlane(axis,n).normalized;
                    if(flat.sqrMagnitude<.8f)flat=Vector3.Cross(n,Vector3.right).normalized;
                    s.position-=n*(Half*Mathf.Abs(Vector3.Dot(axis,n)));
                    s.rotation=Quaternion.LookRotation(flat,n);
                    if(along.sqrMagnitude<.53f || s.contacts>5)
                    {
                        s.landed=hit.surface;
                        s.local=s.landed.InverseTransformPoint(s.position);
                        s.pose=Quaternion.Inverse(s.landed.rotation)*s.rotation;
                        s.sleep=true;Asleep++;
                        if(hit.ours)OnDeck++;else OnGround++;
                    }
                }
            }
            s.obj.SetPositionAndRotation(s.position,s.rotation);
        }
        internal void Step(bool hide)
        {
            if(!group)return;
            if(group.activeSelf==hide)group.SetActive(!hide);
            if(Active==0){stamp=0;return;}
            if(Time.deltaTime<=0f || AarController.InAar)return;
            long begin=Measure?Clock.GetTimestamp():0;
            float dt=Time.deltaTime;
            // Initialise the moving reference frame again after long quiet intervals.
            if(stamp==0)deck.Prepare(dt);
            deck.Prepare(dt);stamp=1;
            for(int i=0;i<pool.Length;i++)
            {
                var s=pool[i];
                if(!s.active)continue;
                s.age+=dt;
                if(s.age>=Lifetime){Retire(s);continue;}
                if(s.sleep)
                {
                    if(!s.landed || !s.landed.gameObject.activeInHierarchy){Retire(s);continue;}
                    s.obj.SetPositionAndRotation(s.landed.TransformPoint(s.local),s.landed.rotation*s.pose);
                }
                else Fly(s,dt);
            }
            if(Measure)
            {
                long t=Clock.GetTimestamp()-begin;Ticks+=t;Steps++;Worst=Math.Max(Worst,t);
            }
        }
        public void Release()
        {
            if(group)Object.Destroy(group);
            if(casing)Object.Destroy(casing);
            if(finish)Object.Destroy(finish);
            if(palette)Object.Destroy(palette);
        }
    }
}
