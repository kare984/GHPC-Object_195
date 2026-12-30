using System;
using System.IO;
using System.Collections.Generic;
using System.Reflection;
using GHPC.World;
using MelonLoader;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Kare.Object195
{
    // Per variant. Menus can instantiate a display unit before Weather.Awake.
    // Poll once for the whole pack and rebind just the affected shared maps.
    internal sealed class Wardrobe
    {
        internal static readonly Dictionary<string,Wardrobe> All = new Dictionary<string,Wardrobe>();
        static readonly int snowLevel=Shader.PropertyToID("_Global_SnowLevel");
        static readonly FieldInfo weatherTVE=typeof(Weather).GetField("_tveManager",BindingFlags.NonPublic|BindingFlags.Instance);
        static readonly FieldInfo seasonControl=weatherTVE?.FieldType.GetField("seasonControl",BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.Instance);
        static int climate;
        static float next;
        readonly MelonPreferences_Entry<string> season;
        readonly MelonPreferences_Entry<bool> summer,autumn,winter,white,barrel;
        readonly MelonPreferences_Entry<string> scheme;
        readonly MelonPreferences_Entry<bool> paradeNet;
        internal int Dye {get;private set;}
        internal int Coat {get;private set;}
        internal bool Visible {get;private set;}
        internal bool Tube {get;private set;}
        internal static void Register(string key,MelonPreferences_Category settings,string prefix="")
        {
            All[key]=new Wardrobe(settings,prefix);
        }
        Wardrobe(MelonPreferences_Category settings,string prefix)
        {
            season=settings.CreateEntry(prefix+"Appearance Season","Auto",description:"外观季节。Auto 跟随场景，Summer 春夏，Autumn 深秋，Winter 雪地。");
            summer=settings.CreateEntry(prefix+"Summer Camouflage Net",true,description:"春夏季绿色伪装网。");
            autumn=settings.CreateEntry(prefix+"Autumn Camouflage Net",true,description:"秋季枯叶伪装网。");
            winter=settings.CreateEntry(prefix+"Winter Camouflage Net",true,description:"冬季雪地伪装网。");
            white=settings.CreateEntry(prefix+"Winter Paint",true,description:"雪地使用磨损白色涂装。关闭后雪地仍可单独挂网。");
            barrel=settings.CreateEntry(prefix+"Barrel Net",true,description:"挂网时同时安装主炮炮管网套。");
            scheme=settings.CreateEntry("Paint Scheme","Armata",description:"车体涂装。Armata 阿玛塔色调，Parade 阅兵版，Original 原色。阅兵版全年保留星徽和饰带。");
            paradeNet=settings.CreateEntry("Parade Camouflage Net",false,description:"阅兵版默认不挂网。启用后按当前季节的伪装网开关显示。");
            Resolve();
        }
        static bool Is(string a,string b) => string.Equals(a,b,StringComparison.OrdinalIgnoreCase);
        void Resolve()
        {
            string s=season.Value?.Trim();
            Dye=Is(s,"Winter")?2:Is(s,"Autumn")?1:Is(s,"Summer")?0:climate;
            Visible=(Dye==2?winter:Dye==1?autumn:summer).Value;
            Tube=barrel.Value;
            Coat=Dye==2 && white.Value?3:0;
            var selected=scheme.Value?.Trim();
            if(Is(selected,"Parade")) { Coat=2; Visible &= paradeNet.Value; }
            else if(Coat==0 && !Is(selected,"Original")) Coat=1;
        }
        static int Read()
        {
            var w=Weather.Instance;
            float level=Shader.GetGlobalFloat(snowLevel);
            if((w&&w.IsWinter)||level>(climate==2?.62f:.72f)) return 2;
            if(w && seasonControl!=null) {
                var tve=weatherTVE.GetValue(w) as Object;
                if(tve && seasonControl.GetValue(tve) is float t && t>=2.58f && t<3.48f)return 1;
            }
            return 0;
        }
        internal static bool Check(float now)
        {
            if(now<next)return false;
            next=now+.42f;
            try {climate=Read();}
            catch {climate=Shader.GetGlobalFloat(snowLevel)>.72f?2:0;}
            foreach(var v in All.Values)v.Resolve();
            return true;
        }
    }

    internal sealed partial class AssetSet
    {
        readonly Dictionary<Material,string> paints=new Dictionary<Material,string>();
        readonly Dictionary<string,Texture2D> applied=new Dictionary<string,Texture2D>();
        readonly HashSet<string> missing=new HashSet<string>();
        int coat=-1;
        Wardrobe Style => Wardrobe.All[variant.Key];
        static bool Painted(Mat m) => !string.IsNullOrEmpty(m.albedo) && (m.name.StartsWith("paint_",StringComparison.Ordinal)&&m.name!="paint_08"&&m.name!="paint_10");
        readonly Dictionary<string,string> glossKeys=new Dictionary<string,string>();
        void TrackCoat(Mat m,Material mat)
        {
            if(!Painted(m))return;
            paints[mat]=m.albedo;
            if(!string.IsNullOrEmpty(m.metallic))glossKeys[m.albedo]=m.metallic;
        }
        Texture2D BodyColor(Mat m)
        {
            if(!Painted(m))return LoadTexture(m.albedo,false);
            if(coat<0)coat=Style.Coat;
            return Finish(m.albedo);
        }
        Texture2D Finish(string key)
        {
            if(applied.TryGetValue(key,out var t))return t;
            var detail=Details(key);
            if(coat==0&&detail==null)return applied[key]=LoadTexture(key,false);
            string token=coat+"#"+key;
            if(!missing.Contains(token)) {
                try {
                    var path=Path.Combine(directory,"Seasonal","Snow_"+key+".bc");
                    if(coat<3)path=coat==2&&key=="05c.bc"?Path.Combine(directory,"Seasonal","Parade_"+key):Path.Combine(directory,"Paint",key);
                    using(var f=new BinaryReader(File.OpenRead(path))) {
                        int w=f.ReadInt32(),h=f.ReadInt32(),encoding=f.ReadInt32(),mips=f.ReadInt32();
                        if(w<1||h<1||w>4096||h>4096||encoding!=1||mips<1||mips>13)throw new InvalidDataException(key);
                        int bytes=0;
                        for(int i=0;i<mips;i++)bytes+=((Math.Max(1,w>>i)+3)>>2)*((Math.Max(1,h>>i)+3)>>2)*8;
                        if(f.BaseStream.Length!=16L+bytes)throw new InvalidDataException(path);
                        byte[] data=f.ReadBytes(bytes);
                        bool recolor=coat==1||(coat==2&&key!="05c.bc");
                        if(detail!=null&&w==4096&&h==4096&&mips==13)
                            detail.Colour(data,coat,recolor?Tint(coat==2):null);
                        else if(recolor)Repaint(data,coat==2);
                        t=new Texture2D(w,h,TextureFormat.DXT1,mips,false);
                        t.name=variant.Key+" coat "+coat+" "+key;
                        t.ignoreMipmapLimit=true;
                        t.filterMode=FilterMode.Trilinear;t.anisoLevel=12;t.wrapMode=TextureWrapMode.Repeat;
                        t.mipMapBias=-.1f;
                        t.LoadRawTextureData(data);
                        t.Apply(false,true);
                        return applied[key]=t;
                    }
                }catch(Exception e){
                    if(t)Object.Destroy(t);
                    missing.Add(token);
                    MelonLogger.Warning("["+variant.Key+"] original finish retained for "+key+" ("+e.Message+")");
                }
            }
            return applied[key]=LoadTexture(key,false);
        }
        void FreeCoat()
        {
            foreach(var item in applied)
                if(item.Value&&(!textures.TryGetValue(item.Key,out var original)||original!=item.Value))
                    Object.Destroy(item.Value);
            applied.Clear();
        }
        internal void CheckCoat()
        {
            int selected=Style.Coat;
            if(coat==selected||coat<0)return;
            FreeCoat();coat=selected;
            foreach(var p in paints){
                var m=p.Key;if(!m)continue;
                var t=Finish(p.Value);
                var detail=Details(p.Value);
                if(detail!=null&&glossKeys.TryGetValue(p.Value,out var key)&&textures.TryGetValue(key,out var prior)){
                    // Smoothness is coat-dependent. Keep one resident texture
                    // per sheet and transfer ownership only after rebinding.
                    textures.Remove(key);
                    Texture2D next=null;
                    try {
                        next=LoadTexture(key,true,detail);
                        m.SetTexture(m.HasProperty("_Smoothness")?"_Smoothness":"_MetallicGlossMap",next);
                        if(prior)Object.Destroy(prior);
                    }catch(Exception ex){
                        if(next)Object.Destroy(next);
                        textures[key]=prior;
                        MelonLogger.Warning("[Object-195] Existing gloss retained for "+key+" ("+ex.Message+")");
                    }
                }
                if(m.HasProperty("_Albedo")){
                    m.SetTexture("_Albedo",t);
                    if(m.HasProperty("_CamoLayer"))m.SetTexture("_CamoLayer",t);
                }else m.mainTexture=t;
            }
        }

        static ushort[] fieldMap, paradeMap;
        static ushort[] Tint(bool parade)
        {
            if(fieldMap==null) {
                using(var f=typeof(AssetSet).Assembly.GetManifestResourceStream("armata.bin"))
                using(var s=new BinaryReader(f)){
                    var lookup=s.ReadBytes(262144);
                    if(lookup.Length!=262144)throw new InvalidDataException("armata");
                    var first=new ushort[65536];var second=new ushort[65536];
                    Buffer.BlockCopy(lookup,0,first,0,131072);
                    Buffer.BlockCopy(lookup,131072,second,0,131072);
                    fieldMap=first;paradeMap=second;
                }
            }
            return parade?paradeMap:fieldMap;
        }
        static void Repaint(byte[] data,bool parade)
        {
            ushort[] map=Tint(parade);
            // DXT1 endpoint order selects the interpolation mode. Preserve
            // all four selectors when swapping, collapse a constant block.
            for(int i=0;i<data.Length;i+=8){
                ushort a=map[data[i]|(data[i+1]<<8)],b=map[data[i+2]|(data[i+3]<<8)];
                if(a<b) {
                    ushort tmp=a;a=b;b=tmp;
                    data[i+4]^=85;data[i+5]^=85;data[i+6]^=85;data[i+7]^=85;
                }else if(a==b)data[i+4]=data[i+5]=data[i+6]=data[i+7]=0;
                data[i]=(byte)a;data[i+1]=(byte)(a>>8);
                data[i+2]=(byte)b;data[i+3]=(byte)(b>>8);
            }
        }
    }
}
