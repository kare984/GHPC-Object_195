using System;
using System.Collections.Generic;
using GHPC.Effects;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

namespace Kare.Object195
{
    internal static partial class RoundCatalog
    {
        // Four original game meshes shared by every 195 on the map.
        // LiveRoundUtility instantiates activeSelf children of an inactive store.
        static GameObject flightStore;
        static Material[] finishes;
        static GameObject FlightModel(string id, GameObject fx)
        {
            if(!flightStore){
                flightStore=new GameObject("Object-195 flight library");
                flightStore.SetActive(false);
                assets.Add(flightStore);
                var shader=Shader.Find("Standard")??Shader.Find("Unlit/Color");
                if(!shader)throw new InvalidOperationException("Cannot load projectile shader");
                Material Finish(string label,Color32 tone,float metal,float gloss){
                    var m=new Material(shader){name="Object-195 "+label,color=tone};
                    if(m.HasProperty("_Metallic"))m.SetFloat("_Metallic",metal);
                    if(m.HasProperty("_Glossiness"))m.SetFloat("_Glossiness",gloss);
                    assets.Add(m);return m;
                }
                finishes=new[]{
                    Finish("olive paint",new Color32(87,93,61,255),.12f,.35f),
                    Finish("steel",new Color32(118,121,119,255),.54f,.47f),
                    Finish("driving band",new Color32(161,105,54,255),.68f,.42f),
                    Finish("marking",new Color32(232,194,77,255),.05f,.28f),
                    Finish("graphite",new Color32(44,49,53,255),.3f,.36f)
                };
            }
            var root=new GameObject("Object-195 "+id+" flight");
            root.transform.SetParent(flightStore.transform,false);
            var skin=new ProfileMesh();
            bool dart=id=="3BM-195", missile=id=="9M-195" || id==Settings.TvRound;
            if(dart){
                skin.Lathe((0,1,1),(89,20,1),(130,22,4),(596,22,4),(612,22,1),
                           (620,19,4),(706,19,4),(708,16,1));
                skin.Vanes(5,558,694,22,62,52,1);
            }else if(missile){
                skin.Lathe((0,6,4),(17,19,4),(91,57,4),(163,72,4),(195,76,0),
                    (241,76,3),(250,76,0),(394,76,1),(404,76,0),(838,76,4),
                    (852,76,0),(1003,76,1),(1018,70,4),(1032,51,4));
                skin.Vanes(4,411,514,74,115,27,4);
                skin.Vanes(4,821,1001,75,156,59,0);
            }else if(id=="3BK195"){
                skin.Lathe((0,10,1),(26,16,1),(84,17,4),(100,22,0),
                    (195,58,0),(248,71,0),(280,76,4),(319,76,0),
                    (507,76,2),(522,76,1),(532,75,0),(598,43,4),
                    (619,36,1),(765,36,4),(778,32,4));
                skin.Vanes(6,616,761,35,105,35,0);
            }else{
                skin.Lathe((0,14,1),(42,26,1),(59,31,4),(103,51,0),
                    (158,66,0),(209,74,0),(231,76,3),(246,76,0),
                    (479,76,2),(494,76,0),(527,73,1),(543,69,0),
                    (586,40,4),(691,40,1),(704,37,4));
                skin.Vanes(6,581,691,40,91,30,4);
            }
            var mesh=skin.Build(id);
            assets.Add(mesh);
            root.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=root.AddComponent<MeshRenderer>();
            renderer.sharedMaterials=finishes;
            renderer.shadowCastingMode=ShadowCastingMode.Off;
            renderer.receiveShadows=false;
            // Reference only built-in transient effects at runtime. Never
            // instantiate the old flying round, payload, fins or timed spawner.
            foreach(Transform item in fx.transform){
                bool tracer=item.TryGetComponent<DynamicTracer>(out _);
                if(!tracer && !(missile && (item.GetComponent<ParticleSystem>()||item.GetComponent<AudioSource>())))continue;
                var instance=Object.Instantiate(item.gameObject,root.transform,false);
                instance.name=item.name;
                var at=instance.transform.localPosition;
                at.z=mesh.bounds.min.z+(tracer?0f:.015f);
                instance.transform.localPosition=at;
            }
            return root;
        }

        // Stylized visual dimensions, in model millimetres, with the nose
        // at the LiveRound origin. Separate rings give the painted seams hard edges.
        sealed class ProfileMesh
        {
            readonly List<Vector3> vertices=new List<Vector3>();
            readonly List<int>[] triangles=new List<int>[5];
            public ProfileMesh(){for(int i=0;i<triangles.Length;i++)triangles[i]=new List<int>();}
            const int sides=20;
            static Vector3 Ring(float d,float r,int i){
                float a=i*(2*Mathf.PI/sides);
                return new Vector3(r*Mathf.Cos(a),r*Mathf.Sin(a),-d)*.001f;
            }
            internal void Lathe(params (float d,float r,int mat)[] rings){
                for(int j=0;j<=rings.Length;j++){
                    var front=j==0?(rings[0].d,0f,1):rings[j-1];
                    var back=j==rings.Length?(rings[j-1].d,0f,4):rings[j];
                    int start=vertices.Count;
                    var faces=triangles[back.Item3];
                    for(int i=0;i<sides;i++){
                        vertices.Add(Ring(front.Item1,front.Item2,i));
                        vertices.Add(Ring(back.Item1,back.Item2,i));
                        int a=start+2*i, c=start+(2*(i+1))%(sides*2);
                        if(j!=0)faces.AddRange(new[]{a,a+1,c});
                        if(j!=rings.Length)faces.AddRange(new[]{a+1,c+1,c});
                    }
                }
            }
            internal void Vanes(int count,float fore,float aft,float inner,float outer,float sweep,int slot){
                for(int k=0;k<count;k++){
                    var turn=Quaternion.AngleAxis(k*360f/count,Vector3.forward);
                    int a=vertices.Count;
                    Vector3 Point(float r,float d)=>turn*new Vector3(r,0,-d)*.001f;
                    foreach(int face in new[]{0,1}){
                        vertices.Add(Point(inner-2,fore));
                        vertices.Add(Point(outer,fore+sweep));
                        vertices.Add(Point(outer,aft));
                        vertices.Add(Point(inner-2,aft));
                    }
                    triangles[slot].AddRange(new[]{a,a+1,a+2,a,a+2,a+3,a+4,a+6,a+5,a+4,a+7,a+6});
                }
            }
            internal Mesh Build(string id){
                var mesh=new Mesh{name="Object-195 "+id+" in flight"};
                mesh.SetVertices(vertices);mesh.subMeshCount=triangles.Length;
                for(int i=0;i<triangles.Length;i++)mesh.SetTriangles(triangles[i],i,false);
                mesh.RecalculateNormals();mesh.RecalculateBounds();
                return mesh;
            }
        }
    }
}
