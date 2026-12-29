using System;
using System.Linq;
using System.Reflection;
using GHPC;
using GHPC.Mission;
using UnityEngine.AddressableAssets;
using System.Collections.Generic;
using GHPC.Weapons;
using GHPC.Weaponry;
using UnityEngine;
using HarmonyLib;
using GHPC.Vehicle;
using Object=UnityEngine.Object;

namespace Kare.Object195
{
    internal static partial class RoundCatalog
    {
        // Native codices are read-only. Each new vehicle gets its own ammunition profiles.
        static readonly MethodInfo copy = typeof(object).GetMethod("MemberwiseClone", BindingFlags.Instance | BindingFlags.NonPublic);
        static readonly FieldInfo radius = typeof(AmmoType).GetField("_radius", BindingFlags.Instance | BindingFlags.NonPublic);
        // Missions without Soviet missile tanks may never load their ammo lists.
        // Only request missing codices from game ammo bundles. Do not instantiate
        // extra vehicles or depend on another mod owning those references.
        static readonly Dictionary<string, AssetReference> sources = new Dictionary<string, AssetReference>();
        // AmmoType.Equals uses the designation, not the reference. Never
        // evict stock or peer profiles when destroying an individual vehicle.
        static readonly List<AmmoType> created = new List<AmmoType>();
        internal static void Release()
        {
            foreach (var reference in sources.Values)
                if (reference.IsValid())
                    reference.ReleaseAsset();
            sources.Clear();
            var cache = BallisticComputerRepository._precalculatedComputers;
            foreach (var owned in created)
                if (cache!=null && cache.Keys.Any(key => ReferenceEquals(key, owned)))
                    cache.Remove(owned);
            created.Clear();
            foreach (var item in assets) if (item) Object.Destroy(item);
            assets.Clear();
            flightStore=null;
            finishes=null;
            inventory.Clear();
            Array.Clear(weapons,0,weapons.Length);
        }
        static void LoadList(string key)
        {
            if (sources.ContainsKey(key))
                return;
            var raw = Resources.FindObjectsOfTypeAll<UnitPrefabLookupScriptable>()
                .Where(t => t && t.AllUnits != null).SelectMany(t => t.AllUnits)
                .FirstOrDefault(m => m?.Name == key)?.BaseAmmoClipsReference;
            if (raw == null || string.IsNullOrEmpty(raw.AssetGUID))
                return;
            var handle = new AssetReference(raw.AssetGUID) { SubObjectName = raw.SubObjectName };
            try
            {
                var list = handle.LoadAssetAsync<VehicleAmmoListScriptable>().WaitForCompletion();
                if (list)
                {
                    sources.Add(key, handle);
                    return;
                }
            }
            catch (Exception e) { MelonLoader.MelonLogger.Warning("[Object-195] ammo assets " + key + " " + e.Message); }
            if (handle.IsValid())
                handle.ReleaseAsset();
        }

        static readonly List<Object> assets = new List<Object>();
        static readonly Dictionary<string,AmmoClipCodexScriptable> inventory=new Dictionary<string,AmmoClipCodexScriptable>();
        static readonly string[] Options={"3UBR11","3UBR10","3UBR8","3UBR6","3UOR6","3UOF8"};
        internal static string Belt(string choice,string fallback) =>
            Options.FirstOrDefault(v=>v==choice?.ToUpperInvariant().Replace("-","").Trim())??fallback;
        static AmmoType Template(string key)
        {
            AmmoType Find()=>Resources.FindObjectsOfTypeAll<AmmoCodexScriptable>().Where(c=>c && c.name=="ammo_"+key
                && c.AmmoType!=null && c.AmmoType.ShotVisual).OrderByDescending(c=>c.AmmoType.CachedIndex>0)
                .Select(c=>c.AmmoType).FirstOrDefault();
            var item=Find();
            if (item==null)
            {
                var choices=key.StartsWith("9M",StringComparison.Ordinal)?new[]{"T64B","T80B","T64B81"}:
                    key.StartsWith("3U",StringComparison.Ordinal)?new[]{"BMP2_SA","BMP2"}:new[]{"T72M1"};
                foreach(string source in choices)
                {
                    LoadList(source);
                    if((item=Find())!=null)break;
                }
            }
            return item;
        }
        static readonly WeaponSystemCodexScriptable[] weapons=new WeaponSystemCodexScriptable[2];
        internal static WeaponSystemCodexScriptable Identify(WeaponSystemInfo info,bool main)
        {
            int index=main?0:1;
            var entry=weapons[index];
            if(!entry)
            {
                entry=ScriptableObject.CreateInstance<WeaponSystemCodexScriptable>();
                assets.Add(entry);
                entry.FriendlyName=main?"152 mm 2A83":"30 mm 2A42";
                entry.name=main?"gun_Object195_2A83":"gun_Object195_2A42";
                entry.CaliberMm=main?152:30;
                entry.Type=main?WeaponSystemCodexScriptable.WeaponType.LargeCannon:WeaponSystemCodexScriptable.WeaponType.Autocannon;
                weapons[index]=entry;
            }
            info.Name=entry.FriendlyName;
            info.Weapon.DamageName=entry.FriendlyName;
            AccessTools.Field(typeof(WeaponSystem),"CodexEntry").SetValue(info.Weapon,entry);
            return entry;
        }
        static AmmoClipCodexScriptable Define(string id,int count,WeaponSystemCodexScriptable weapon,int channel=0)
        {
            string signature=id+"_"+count+"_"+channel;
            if (inventory.TryGetValue(signature,out var known)&&known&&known.ClipType.MinimalPattern[0].AmmoType.ShotVisual)
                return known;
            bool small=weapon.CaliberMm==30;
            string template=small?(id.StartsWith("3UBR",StringComparison.Ordinal)?"3UBR6":"3UOR6"):
                id=="3BM-195"?"3BM15":id=="3BK195"?"3BK14M":id=="3OF-195"?"3OF26":"9M112M";
            var source=Template(template)??(template=="9M112M"?Template("9M112"):null);
            if(source==null||(!small&&!source.VisualModel))throw new InvalidOperationException("Missing game template "+template);
            // Only the BMP-style feed keeps the stock 30 mm ammunition baseline.
            // The main gun has four independent definitions and in-flight meshes.
            var round=small?(AmmoType)copy.Invoke(source,null):MainRound(id,source);
            round.Caliber=weapon.CaliberMm;
            if(small)round.Name=id;
            switch(id)
            {
                case "3UBR11":round.Name+=" APFSDS-T";round.ShortName=AmmoType.AmmoShortName.Sabot;break;
                case "3UBR10":round.Name+=" APFSDS-T";round.ShortName=AmmoType.AmmoShortName.Sabot;break;
                case "3UBR8":round.Name+=" APDS-T";round.ShortName=AmmoType.AmmoShortName.Sabot;break;
                case "3UBR6":round.Name+=" APBC-T";break;
                case "3UOR6":round.Name+=" HEI-T";break;
                case "3UOF8":round.Name+=" HEI";round.TntEquivalentKg*=1.15f;break;
            }
            if(Penetration.TryGet(id==Settings.TvRound?"9M-195":id,out float rating))round.RhaPenetration=rating;
            var entry=ScriptableObject.CreateInstance<AmmoCodexScriptable>();
            entry.name="Object-195 "+signature;
            entry.AmmoType=round;
            var clip=ScriptableObject.CreateInstance<AmmoClipCodexScriptable>();
            clip.name=entry.name+" clip";
            clip.CompatibleWeaponSystems=new[]{weapon};
            clip.ClipType=new AmmoType.AmmoClip{Name=round.Name,Capacity=count,MinimalPattern=new[]{entry}};
            assets.Add(entry);assets.Add(clip);
            if(!BallisticComputerRepository._precalculatedComputers.ContainsKey(round))
            {
                BallisticComputerRepository.Instance.RegisterAmmoType(round);
                created.Add(round);
            }
            inventory[signature]=clip;
            return clip;
        }
        internal static AmmoType FlightCopy(AmmoType round) => (AmmoType)copy.Invoke(round,null);

        internal static AmmoClipCodexScriptable[] Primary(WeaponSystemInfo info)
        {
            var w=Identify(info,true);
            return new[]{"3BM-195","3BK195","3OF-195",Settings.Missile}.Select(id=>Define(id,1,w)).ToArray();
        }
        internal static AmmoType.AmmoClip[] Secondary(WeaponSystemInfo info)
        {
            var w=Identify(info,false);
            return new[]{Define(Belt(Settings.Belt1,"3UBR11"),250,w,1).ClipType,Define(Belt(Settings.Belt2,"3UOR6"),250,w,2).ClipType};
        }
    }
}
