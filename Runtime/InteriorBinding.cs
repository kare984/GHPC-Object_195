using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using GHPC;
using GHPC.Effects;
using GHPC.Equipment;
using GHPC.Utility;
using GHPC.Weaponry;
using GHPC.Weapons;
using GHPC.PhysicsHelpers;
using HarmonyLib;
using MelonLoader;
using UnityEngine;
using DC=GHPC.Equipment.DestructibleComponent;

namespace Kare.Object195
{
    internal sealed partial class GameHitBinding
    {
        static readonly FieldInfo UnitField=AccessTools.Field(typeof(DC),"<Unit>k__BackingField");
        readonly List<Channel> channels=new List<Channel>();
        readonly List<Action> cleanup=new List<Action>();
        bool bound,failed;
        int frames;
        DualBelt belts;
        readonly Channel[] feeds=new Channel[2];
        readonly MeshRenderer[] ammoArt=new MeshRenderer[2];
        MeshRenderer[] linkedRounds;

        // All physical surfaces are built in Object-195 art space on the independent
        // raycast holders. LiveRound follows Parent once to the game's real
        // subsystem. No second damage pass or scripted destruction.
        sealed class Channel
        {
            internal Collider hit;
            internal DC link,target;
            internal UniformArmor lining;
            internal Unit unit;
            internal bool stock;
            Collider original;
            Unit originalUnit;
            bool primary;

            internal void Disconnect()
            {
                if(target){
                    if(link)target.Children?.Remove(link);
                    if(primary&&target.ComponentCollision==hit)target.ComponentCollision=original;
                    if(stock&&target.Unit==unit)UnitField.SetValue(target,originalUnit);
                }
                if(link)DamageParent.SetValue(link,null);
                target=null;
                if(stock&&hit)hit.enabled=false;
            }
            internal void Connect(DC value,bool ownCollision=true)
            {
                Disconnect();
                if(!value)return;
                if(value.Unit&&value.Unit!=unit)throw new InvalidDataException("Foreign hit state "+value.name);
                target=value;
                originalUnit=target.Unit;
                if(!target.Unit)UnitField.SetValue(target,unit);
                original=target.ComponentCollision;
                primary=ownCollision;
                if(primary)target.ComponentCollision=hit;
                if(target.Children==null)DamageChildren.SetValue(target,new List<DC>());
                DamageParent.SetValue(link,target);
                // Start adds a link once, after Awake. Stock connections can
                // change many times after Start. Avoid stale pooled references.
                if(stock&&link.isActiveAndEnabled&&link.ComponentCollision!=null&&!target.Children.Contains(link))
                    target.Children.Add(link);
                link.SetName(unit.FriendlyName+" "+value.Name);
                if(lining){
                    var profile=target.GetComponent<UniformArmor>();
                    if(profile){
                        lining.PrimarySabotRha=profile.SabotRha;
                        lining.PrimaryHeatRha=profile.HeatRha;
                        lining.AngleMatters=profile.AngleMatters;
                    }
                    lining.SetName(link.Name);
                    lining.Unit=unit;
                }
                hit.enabled=true;
            }
        }
        Transform InteriorParent(Transform reference)
        {
            var holder=GetHolder(reference);
            if(!holder.root.activeSelf)holder.root.SetActive(true);
            return holder.root.transform;
        }
        GameObject Location(Transform parent,string name)
        {
            var go=new GameObject(view.Rig.Variant.Key+"_Inside_"+name){layer=CodeUtils.LAYER_INDEX_RAYCAST_ONLY,tag="Penetrable"};
            go.transform.SetParent(InteriorParent(parent),false);
            return go;
        }
        DC Health(Collider c)
        {
            var value=c.gameObject.AddComponent<DC>();
            DamageChildren.SetValue(value,new List<DC>());
            UnitField.SetValue(value,owner);
            value.SetName(c.name.Replace(view.Rig.Variant.Key+"_Inside_",""));
            return value;
        }
        Channel NewChannel(Collider hit,bool stock=false)
        {
            var zone=new Channel{unit=owner,hit=hit,link=Health(hit),stock=stock};
            channels.Add(zone);
            custom.Add(hit);
            if(stock){
                hit.enabled=false;
                zone.lining=hit.gameObject.AddComponent<UniformArmor>();
                zone.lining.Unit=owner;
            }
            return zone;
        }
        Channel Connect(Collider hit,DC target,bool primary=true)
        {
            if(!target)throw new InvalidDataException("No health state for "+hit.name);
            var zone=NewChannel(hit);
            if(!hit.GetComponent<UniformArmor>()&&target.GetComponent<UniformArmor>())
                zone.lining=hit.gameObject.AddComponent<UniformArmor>();
            zone.Connect(target,primary);
            return zone;
        }
        Mesh Section(string name,Vector3[] v,IList<int> raw)
        {
            var indices=new int[raw.Count];
            var vertices=new List<Vector3>();
            var remap=new Dictionary<int,int>();
            for(int i=0;i<indices.Length;i++){
                int old=raw[i];
                if(!remap.TryGetValue(old,out int index)){
                    remap[old]=index=vertices.Count;vertices.Add(v[old]);
                }
                indices[i]=index;
            }
            var mesh=new Mesh{name=name+" (Object-195 hit)"};
            generated.Add(mesh);
            mesh.SetVertices(vertices);mesh.triangles=indices;
            mesh.RecalculateBounds();
            return mesh;
        }
        MeshCollider Shape(MeshFilter art)
        {
            var obj=Location(art.transform.parent,art.name);
            obj.transform.localPosition=art.transform.localPosition;
            obj.transform.localRotation=art.transform.localRotation;
            obj.transform.localScale=art.transform.localScale;
            var c=obj.AddComponent<MeshCollider>();
            c.sharedMesh=view.Query[art.name];
            return c;
        }
        Channel MeshZone(MeshFilter art,bool stock)=>NewChannel(Shape(art),stock);
        DC Independent(string key)
        {
            var hit=Shape(view.InteriorArt[key+"_xray"]);
            custom.Add(hit);
            cleanup.Add(()=>custom.Remove(hit));
            var value=Health(hit);
            value.ComponentCollision=hit;
            return value;
        }
        void Drive(string part,AimablePlatform platform)
        {
            var zone=Independent(part);
            var broke=(Action<IDestructible>)Delegate.CreateDelegate(typeof(Action<IDestructible>),platform,
                AccessTools.Method(typeof(AimablePlatform),"hitZoneDestroyed"));
            var fixedZone=(Action<IDestructible>)Delegate.CreateDelegate(typeof(Action<IDestructible>),platform,
                AccessTools.Method(typeof(AimablePlatform),"hitZoneRepaired"));
            // The native AimablePlatform already ran Awake before mounting.
            var old=platform.HitZones;
            platform.HitZones=(old??Array.Empty<DC>()).Concat(new[]{zone}).ToArray();
            zone.Destroyed+=broke;
            zone.Repaired+=fixedZone;
            cleanup.Add(()=>{
                if(zone){zone.Destroyed-=broke;zone.Repaired-=fixedZone;}
                if(platform)platform.HitZones=old;
            });
        }
        void InstallGear(Dictionary<string,DC> equipment)
        {
            void Bind(string part,string key,bool primary=true)
            {
                var art=view.InteriorArt.TryGetValue(part,out var a)?a:view.InteriorArt[part+"_xray"];
                var shape=Shape(art);
                Connect(shape,equipment[key],primary);
                int index=Array.IndexOf(TransportParts,art.name);
                if(index>=0)carrier[index]=new MovingPart(art,shape);
            }
            foreach(string side in new[]{"Left track","Right track"}){
                var track=equipment.Values.Single(d=>{
                    var a=d.GetComponent<VariableArmor>();
                    return a&&string.Equals(a.Name,side,StringComparison.OrdinalIgnoreCase);
                });
                Connect(shells[side],track);
            }
            Bind("engine","Engine");
            foreach(string n in new[]{"engine_aux","engine_bank_ld","engine_bank_lu","engine_bank_rd","engine_bank_ru",
                "engine_face","engine_header","radiator_l","radiator_r","fan_l","fan_r"})Bind(n,"Engine",false);
            Bind("transmission","Transmission");
            foreach(string n in new[]{"driver_controls","final_drives","transmission_side_cases"})Bind(n,"Transmission",false);
            Bind("cannon_breech","Breech");
            Bind("cannon_breech_shoe","Breech",false);
            Bind("gun_trunnion_195_main","Breech",false);
            Bind("gun_2a42_breech","PKT");
            Bind("gun_2a42_barrel","PKT",false);
            belts=owner.GetComponent<DualBelt>();
            linkedRounds=new[]{"feed_2a42_belt_xray","feed_2a42_links_xray","feed_2a42_strip_xray"}
                .Where(n=>view.InteriorArt.ContainsKey(n)).Select(n=>view.InteriorArt[n].GetComponent<MeshRenderer>()).Where(m=>m).ToArray();
            for(int i=0;i<feeds.Length;i++){
                var art=view.InteriorArt[i==0?"ammo_2a42_xray":"ammo_2a42_side_xray"];
                ammoArt[i]=art.GetComponent<MeshRenderer>();
                // Ammunition can burn without a breech hit and vice versa.
                int belt=i;
                var hit=Shape(art);
                var holder=new GameObject("Object-195 2A42 belt "+(i+1));
                holder.transform.SetParent(hit.transform,false);
                holder.transform.localPosition=hit.sharedMesh.bounds.center;
                var box=holder.AddComponent<DC>();
                DamageChildren.SetValue(box,new List<DC>());
                UnitField.SetValue(box,owner);
                box.SetName("2A42 belt "+(i+1));
                feeds[i]=Connect(hit,box);
                box.Destroyed+=_=>{
                    if(!belts||!hit||!hit.enabled)return;
                    belts.CookOff(belt);
                    CheckBelts();
                };
            }
            Bind("autoloader","Autoloader Arm");
            Bind("ammo_rack_turret","Autoloader Arm",false);
            foreach(string n in view.InteriorArt.Keys)
                if(n.StartsWith("autoloader_",StringComparison.Ordinal)&&n!="autoloader_xray")
                    Bind(n,"Autoloader Arm",false);
            Bind("fire_control_system","fire control system hit zone");
            Bind("optic_gunner","LRF hit zone");
            Connect(shells["Barrel"],equipment["Cannon"]);
            var scope=Independent("optic_panorama");
            var sosna=owner.GetComponent<SosnaFireControl>();
            scope.Destroyed+=_=>{if(sosna)sosna.HeadDamaged=true;};
            scope.Repaired+=_=>{if(sosna)sosna.HeadDamaged=false;};
            var platforms=owner.GetComponentsInChildren<AimablePlatform>(true)
                .Where(p=>p.Transform&&p.GetComponentInParent<Unit>(true)==owner).ToArray();
            Drive("drive_horizontal",platforms.Single(p=>p.Transform.name=="TURRET"));
            Drive("drive_vertical",platforms.Single(p=>p.Transform.name=="GUN"));
            var radio=owner.Radio;
            if(radio&&radio.HitZone)Connect(Shape(view.InteriorArt["radio_xray"]),radio.HitZone);
            else{
                var channel=Independent("radio");
                channel.Destroyed+=_=>{if(radio)radio.enabled=false;};
            }
            var power=owner.GetComponent<EquipmentManager>();
            var system=Independent("battery_pack");
            system.Destroyed+=_=>{if(power&&!power.Damaged)power.KillPower();};
            Connect(Shape(view.InteriorArt["electric_distribution_xray"]),system,false);
            Connect(Shape(view.InteriorArt["auxiliary_power_xray"]),system,false);
        }
        void CheckBelts()
        {
            if(!belts)return;
            bool empty=true;
            for(int i=0;i<feeds.Length;i++){
                bool hasAmmo=belts.Remaining(i)>0;
                empty&=!hasAmmo;
                if(feeds[i].hit.enabled!=hasAmmo)feeds[i].hit.enabled=hasAmmo;
                if(ammoArt[i].forceRenderingOff==hasAmmo)ammoArt[i].forceRenderingOff=!hasAmmo;
            }
            foreach(var m in linkedRounds)if(m && m.forceRenderingOff!=empty)m.forceRenderingOff=empty;
        }
        internal void StepInterior(NativeHitMask mask)
        {
            if(failed)return;
            try{
                if(!bound){
                    // The game moves the crew and equipment out of the vehicle
                    // hierarchy at startup. Resolve through this instance's groups.
                    if(++frames<3)return;
                    var groups=mask.Groups.Where(g=>g).ToArray();
                    var own=groups.FirstOrDefault(g=>g.gameObject==owner.gameObject);
                    if(!own||groups.Length<4){
                        if(frames<180)return;
                        throw new InvalidDataException("Missing crew groups");
                    }
                    var cells=mask.Members(own).Where(c=>c).Distinct().ToArray();
                    var gear=cells.Select(c=>c.GetComponent<DC>()).Where(d=>d&&d.Unit==owner)
                        .GroupBy(d=>d.name).ToDictionary(g=>g.Key,g=>g.First());
                    if(!gear.ContainsKey("Engine")&&frames<180)return;
                    magazine=owner.GetComponent<MainMagazine>();
                    if(!magazine||!magazine.Gun)throw new InvalidDataException("Object-195 magazine entry");
                    MelonLogger.Msg("[Object-195] equipment "+string.Join(", ",gear.Keys));
                    InstallGear(gear);
                    BindCrew(mask,groups);
                    BindCompartments(cells);
                    BindSeats();
                    SetUpLift();
                    bound=true;
                    MelonLogger.Msg("["+view.Rig.Variant.Key+"] [Interior] crew=3 zones="+crewCount+" gear="+gear.Count+
                        " compartments="+volumes.Count+" seats="+seats.Count+" occupied="+seats.Count(x=>x.round.hit.enabled));
                }
                CheckBelts();
                Spin();
                EndReview();
                StepLift();
                foreach(var seat in seats)seat.Align();
                foreach(var v in volumes)v.Pose();
            }catch(Exception ex){
                failed=true;
                MelonLogger.Error("["+view.Rig.Variant.Key+"] [Interior] "+ex);
            }
        }
        void ReleaseInterior()
        {
            ReleaseSeats();
            foreach(var ch in channels){custom.Remove(ch.hit);ch.Disconnect();}
            channels.Clear();
            foreach(var f in cleanup)f();
            cleanup.Clear();
            foreach(var v in volumes){custom.Remove(v.collider);v.Release();}
            volumes.Clear();
        }
    }
}
