using System;
using System.Collections.Generic;
using System.IO;
using GHPC;
using LiveRound=GHPC.Weapons.LiveRound;
using HarmonyLib;
using UnityEngine;

namespace Kare.Object195
{
    internal sealed partial class GameHitBinding
    {
        sealed class Leaf
        {
            internal MeshCollider shape;
            internal float ke,ce;
            internal float[] grade;
        }
        static readonly string[] labels={
            "Face","Ceramic","Rubber A","Fill A","Steel","Air","Steel","Rubber B","Fill B",
            "Insert","Insert","Insert","Insert","Insert","Insert","Insert","Insert","Insert","Insert","Insert",
            "Backing","Liner"
        };
        static readonly Dictionary<UniformArmor,Leaf> layers=new Dictionary<UniformArmor,Leaf>();
        static readonly HashSet<Collider> thin=new HashSet<Collider>();
        readonly List<UniformArmor> stack=new List<UniformArmor>(22);

        internal static void Install(HarmonyLib.Harmony harmony)
        {
            InstallKontakt(harmony);
            harmony.Patch(AccessTools.Method(typeof(LiveRound),"penCheck"),
                postfix:new HarmonyMethod(typeof(GameHitBinding),nameof(KeepNextSeam)));
            harmony.Patch(AccessTools.Method(typeof(UniformArmor),"GetLosThickness"),
                postfix:new HarmonyMethod(typeof(GameHitBinding),nameof(CutLength)));
        }
        void BuildLayers(BinaryReader reader)
        {
            int count=reader.ReadInt32();
            if(count!=view.HitArt.Count)throw new InvalidDataException("Missing Object-195 layers");
            var grade=new float[46];
            for(int n=0;n<grade.Length;n++)grade[n]=reader.ReadSingle();
            if(count!=labels.Length)throw new InvalidDataException("Unexpected Object-195 layer count");
            var normals=AccessTools.Field(typeof(UniformArmor),"_normalizesHits");
            var ricochet=AccessTools.Field(typeof(UniformArmor),"_canRicochet");
            var spallKe=AccessTools.Field(typeof(UniformArmor),"_maxSpallAngleKe");
            var spallCe=AccessTools.Field(typeof(UniformArmor),"_maxSpallAngleCe");
            for(int i=1;i<=count;i++){
                string name=reader.ReadString();
                float w=reader.ReadSingle(),k=reader.ReadSingle(),c=reader.ReadSingle();
                bool graded=reader.ReadBoolean();
                var t=view.HitArt[name].transform;
                var mesh=Plate("Layer_"+name,t.parent,t.localPosition,t.localRotation,view.Query[name],w*k,w*c,true);
                var a=mesh.GetComponent<UniformArmor>();
                a.SetName("195 "+i.ToString("00")+" "+labels[i-1]);
                normals.SetValue(a,false);
                // Do not create a cascade of interior fragments at every laminate seam.
                if(!name.Contains("steel_back")){
                    spallKe.SetValue(a,0f);spallCe.SetValue(a,0f);
                }
                if(!name.Contains("steel"))ricochet.SetValue(a,false);
                stack.Add(a);thin.Add(mesh);
                layers.Add(a,new Leaf{shape=mesh,ke=k,ce=c,grade=graded?grade:null});
            }
        }
        void ReleaseLayers()
        {
            foreach(var a in stack){
                if(layers.TryGetValue(a,out var entry))thin.Remove(entry.shape);
                layers.Remove(a);
            }
            stack.Clear();
        }
        // A successful native contact advances the round 10 mm. Two of this
        // model's leaves are only 7 mm. Limit that nudge on our leaves so the
        // engine visits the next material, even at normal incidence.
        static void KeepNextSeam(LiveRound __instance,Collider __0,bool __result)
        {
            if(!__result||!thin.Contains(__0))return;
            var t=__instance.transform;
            t.position-=t.forward*.0085f;
        }
        // Quantities are per mesh. Probe the same piece from both ends, never
        // add armour across a gap between vehicles, or across adjacent layers.
        // This also handles a hit through the cut ends of a tapered insert.
        static void CutLength(UniformArmor __instance, ResistanceType __0, Vector3 __1, Vector3 __3, bool __5, ref float __result)
        {
            if(!layers.TryGetValue(__instance,out var leaf) || !leaf.shape)return;
            float factor=__5?1f:(__0==ResistanceType.KE?leaf.ke:leaf.ce);
            if(factor==0){__result=0;return;}
            var d=__3.normalized;
            if(d.sqrMagnitude<.99f)return;
            const float length=3.5f;
            var shape=leaf.shape;
            if(shape.Raycast(new Ray(__1-d*length,d),out var front,length*2f) &&
               shape.Raycast(new Ray(__1+d*length,-d),out var back,length*2f))
            {
                float mm=Vector3.Dot(back.point-front.point,d)*1000f;
                if(!__5&&__0==ResistanceType.KE&&leaf.grade!=null)
                {
                    // Per-piece midpoint in the actual hit holder (including
                    // AAR poses), not vehicle world height or impact direction.
                    float h=shape.transform.parent.InverseTransformPoint((front.point+back.point)*.5f).y;
                    float t=Mathf.Clamp((h-1f)*100f,0,leaf.grade.Length-1);
                    int lo=Mathf.Min((int)t,leaf.grade.Length-2);
                    factor*=Mathf.Lerp(leaf.grade[lo],leaf.grade[lo+1],t-lo);
                }
                __result=Mathf.Max(0,mm)*factor;
            }
        }
    }
}
