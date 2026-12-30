using System;
using System.Collections.Generic;
using System.IO;
using GHPC;
using HarmonyLib;
using UnityEngine;
namespace Kare.Object195
{
    internal sealed partial class GameHitBinding
    {
        static readonly System.Reflection.FieldInfo eraFlag = AccessTools.Field(typeof(UniformArmor), "_isEra");
        static readonly Dictionary<UniformArmor, Block> live = new Dictionary<UniformArmor, Block>();
        readonly List<UniformArmor> blocks = new List<UniformArmor>(48);
        internal readonly List<string> SpentTiles=new List<string>();
        sealed class Block
        {
            internal string key;
            internal MeshCollider cover, insert;
            internal GameObject outer, inner, liner;
            internal GameHitBinding binding;
            internal bool holdsApron;
        }
        static void InstallKontakt(HarmonyLib.Harmony harmony)
        {
            if (eraFlag == null)
                throw new MissingFieldException("UniformArmor _isEra");
            harmony.Patch(AccessTools.Method(typeof(UniformArmor), nameof(UniformArmor.Detonate)),
                postfix: new HarmonyMethod(typeof(GameHitBinding), nameof(Retire)));
        }
        static void Retire(UniformArmor __instance)
        {
            if (!__instance || !__instance.IsDetonated || !live.TryGetValue(__instance, out var block))
                return;
            live.Remove(__instance);
            block.binding.SpentTiles.Add(block.key);
            if (block.cover)
                block.cover.enabled = false;
            if (block.insert)
                block.insert.enabled = false;
            // An X-ray toggle can re-enable a renderer. Retire the individual
            // transforms too. Never edit a mesh shared by a neighbouring vehicle.
            if (block.outer)
                block.outer.SetActive(false);
            if (block.inner)
                block.inner.SetActive(false);
            if(block.liner)block.liner.SetActive(false);
            if(block.holdsApron)block.binding.DropSupport();
        }
        int supports=6;
        void DropSupport()
        {
            if(--supports!=0)return;
            foreach(var n in new[]{"era_front_apron","era_front_retainer","era_front_bridge","era_front_underlay"}){
                var t=view.Rig.FindMesh(n);
                if(t)t.gameObject.SetActive(false);
            }
            if(shells.TryGetValue("Front apron",out var hit)&&hit)hit.enabled=false;
        }
        void BuildKontakt()
        {
            for(int i=1;i<=48;i++){
                var key="ex_era_hull_"+i.ToString("00");
                var name=key+"_xray";
                var art=view.Rig.Mesh(key);
                var part=view.InteriorArt[name];
                var frame=part.transform.parent;
                var position=frame.InverseTransformPoint(art.position);
                var rotation=Quaternion.Inverse(frame.rotation)*art.rotation;
                var skin=Plate(key+"_case",frame,position,rotation,view.Rig.Query(key),3,3.5f,true);
                skin.GetComponent<UniformArmor>().SetName("195 K5 case "+i.ToString("00"));
                var active=Plate(key,frame,part.transform.localPosition,part.transform.localRotation,view.Query[name],140,550,false);
                var armor=active.GetComponent<UniformArmor>();
                eraFlag.SetValue(armor,true);
                armor.SetName("Object-195 Kontakt-5 "+i.ToString("00"));
                armor.SecondarySabotRha=0;
                armor.SecondaryHeatRha=0;
                armor.UndetonatedObjects=new[]{art.gameObject,part.gameObject};
                armor.DetonatedObjects=Array.Empty<GameObject>();
                live.Add(armor,new Block {key=key,cover=skin,insert=active,outer=art.gameObject,inner=part.gameObject,
                    liner=i>=47?view.Rig.Mesh("ex_era_hull_"+(i+2)).gameObject:null,binding=this,holdsApron=i<=6});
                blocks.Add(armor);
            }
        }
        void ReleaseKontakt()
        {
            foreach (var a in blocks)
                live.Remove(a);
            blocks.Clear();
        }
    }
}
