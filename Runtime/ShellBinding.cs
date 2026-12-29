using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GHPC;
using HarmonyLib;
using UnityEngine;

namespace Kare.Object195
{
    internal sealed partial class GameHitBinding
    {
        internal void AttachBelts(RunningGear left, RunningGear right)
        {
            left.AttachBelt(shells["Left track"]);
            right.AttachBelt(shells["Right track"]);
        }
        MeshCollider Art(string id,string key,float ke,float ce,bool angle=true)
        {
            var c=Plate(id,view.Rig.Mesh(key),Vector3.zero,Quaternion.identity,view.Rig.Query(key),ke,ce,angle);
            shells.Add(id,c);
            return c;
        }
        MeshCollider Inside(string id,string name,float ke,float ce,bool angle=true)
        {
            var t=view.InteriorArt[name].transform;
            var c=Plate(id,t.parent,t.localPosition,t.localRotation,view.Query[name],ke,ce,angle);
            shells.Add(id,c);
            return c;
        }
        static readonly System.Reflection.FieldInfo ArmorKind=AccessTools.Field(typeof(UniformArmor),"_armorType");
        static void ApplySteel(Collider hit,ArmorCodexScriptable kind,bool cast=false)
        {
            var armor=hit.GetComponent<UniformArmor>();
            if(ArmorKind!=null && kind && kind.ArmorType!=null){
                ArmorKind.SetValue(armor,kind);
                armor.ThicknessListed=UniformArmor.ThicknessMode.ActualThickness;
            }
            else if(cast){
                // A scenario can unload its Soviet vehicles. Do not modify any shared codex.
                armor.PrimarySabotRha*=.95f;
                armor.PrimaryHeatRha*=.95f;
            }
        }
        internal void LoseBeltLiner()
        {
            var liner=shells["Module service liner 12"];
            if(liner)liner.enabled=false;
        }
        void BuildShells()
        {
            var library=Resources.FindObjectsOfTypeAll<ArmorCodexScriptable>();
            var cast=library.FirstOrDefault(m=>m && m.name=="RU cast armor");
            var plate=library.FirstOrDefault(m=>m && m.name=="generic RHA");
            using(var input=typeof(GameHitBinding).Assembly.GetManifestResourceStream("shell195.bin"))
            using(var r=new BinaryReader(input))
            {
                if(new string(r.ReadChars(4))!="G195")throw new InvalidDataException("Object-195 shell format");
                int count=r.ReadInt32();
                for(int i=0;i<count;i++){
                    string name=r.ReadString(),frame=r.ReadString();
                    float ke=r.ReadSingle(),ce=r.ReadSingle();
                    int nv=r.ReadInt32(),ni=r.ReadInt32();
                    if(nv<3 || ni%3!=0 || nv>65535 || ni<3 || ni>500000)throw new InvalidDataException(name);
                    var v=new Vector3[nv];var f=new int[ni];
                    for(int j=0;j<nv;j++)v[j]=new Vector3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
                    for(int j=0;j<ni;j++)f[j]=r.ReadInt32();
                    var mesh=new Mesh{name=name+" (Object-195)"};
                    generated.Add(mesh);mesh.vertices=v;mesh.triangles=f;
                    var hit=Plate(name,view.Frame(frame),Vector3.zero,Quaternion.identity,mesh,ke,ce,!name.EndsWith(" track",StringComparison.Ordinal));
                    if(name.StartsWith("Cast ",StringComparison.Ordinal))ApplySteel(hit,cast,true);
                    else if(name.StartsWith("Module ",StringComparison.Ordinal))ApplySteel(hit,plate);
                    shells.Add(name,hit);
                }
                BuildLayers(r);
                if(input.Position!=input.Length)throw new InvalidDataException("Object-195 shell length");
            }
            Art("Roof plate","body_195_003_hull_cover",25,25);
            Art("Hatch","body_195_017_hull_cover",40,40);
            Art("Rear plate","body_195_006_hull_cover",33,33);
            Inside("Crew partition","crew_bulkhead_xray",100,100);
            Inside("Engine firewall","firewall_engine_xray",100,100);
            Inside("Barrel","cannon_barrel_xray",50,50,false);
            Inside("Turret ring","turret_ring_xray",40,40,false);
            Art("Front apron","era_front_apron",3,6,false);
            // Hinged and overlapping pieces follow the individual artwork.
            // The cast body and cheeks already have measured hit sections.
            ApplySteel(Art("Collar","mantlet_collar",30,30),cast,true);
            ApplySteel(Art("Shroud","gun_mask_195_001_mantlet",12,12),plate);
            ApplySteel(Art("Visor","mantlet_visor",19.4f,19.4f),plate);
            ApplySteel(Art("Rebate","mantlet_rebate",25,25),plate);
            ApplySteel(Art("Overlap","mantlet_overlap_band",20,20),plate);
            ApplySteel(Art("Lip","mantlet_rear_lip",20,20),plate);
            ApplySteel(Art("Chute","ejection_hood_195",5.2f,5.2f),plate);
            ApplySteel(Art("Door","ejection_hatch_195",24.5f,24.5f),plate);
            ApplySteel(Art("Chute floor","ejection_floor_195",4,4),plate);
            for(int i=1;i<=17;i++)Art("Skirt "+i,"body_195_"+i.ToString("000")+"_skirt",4,8,false);
            foreach(string suffix in new[]{"l","r"}){
                for(int i=1;i<=7;i++){
                    string n="wheel_"+suffix+"_"+i.ToString("00");
                    Art(n,n,50,50,false);
                }
                foreach(string key in new[]{"front","drive","top_01","top_02","top_03","top_04"}){
                    string n="wheel_"+suffix+"_"+key;
                    Art(n,n,50,50,false);
                }
            }
        }
    }
}
