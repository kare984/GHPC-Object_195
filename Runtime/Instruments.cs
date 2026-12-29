using System;
using GHPC.Weapons;
using UnityEngine;
using GHPC.Player;
namespace Kare.Object195
{
    internal static partial class SosnaHud
    {
        // One rectangular glass for both sensors and both stations. The centre
        // of the reticle stays at the centre of the rendered camera.
        internal static Rect ThermalViewport(int width,int height)
        {
            float w=Mathf.Min(width*.946f,height*1.39f);
            return new Rect((width-w)*.5f,.0352f*height,w,.7685f*height);
        }
        static void Fill(Rect r, Color c) {Ink=c;Draw(r,Texture2D.whiteTexture); Ink=Color.white;}
        internal static void DrawScopeFrame(bool thermal)
        {
            var v=ThermalViewport(Width,Height);
            Fill(new Rect(0,0,Width,v.y+.7f),Color.black);
            Fill(new Rect(0,v.yMax-.7f,Width,Height-v.yMax+1),Color.black);
            Fill(new Rect(0,0,v.x+.7f,Height),Color.black);
            Fill(new Rect(v.xMax-.7f,0,v.x+1,Height),Color.black);
            float k=v.width/1500f;
            Draw(new Rect(v.x-38*k,0,1576*k,906*Height/1080f),Texture("195_Frame"));
        }
        static readonly Color Stencil = new Color32(212,214,193,255), Phosphor = new Color32(229,191,124,255),
            Green = new Color32(169,205,139,255), Warning = new Color32(247,113,74,255);
        static string T(string code,string zh,string ru,string en)=>code=="ZH"?zh:code=="RU"?ru:en;
        static void Caption(Rect r,string text,Color c,int size)
        {
            if(Preview!=null)Preview.Add(new DrawItem{Rect=r,Color=c,Text=text,Station=true,FontSize=size});
        }

        internal static int DefenseLeft=-1, DefenseRight=-1, Smoke=-1;
        internal static float AlertBearing;
        internal static bool WarningOn;
        static void Console(string lang,bool commander,bool thermal,float azimuth,float range,bool valid,
            WeaponSystem weapon,bool coax,float speed,int mode,bool stabs,bool panel,bool bearing)
        {
            if(!panel&&!bearing)return;
            Drozd.ReadPanel();
            var glass=ThermalViewport(Width,Height);
            float k=Mathf.Min(glass.width/1500f,Height/1080f);
            float start=Width*.5f-750*k,top=Height*.8375f;
            Rect R(float x,float y,float w,float h)=>new Rect(start+x*k,top+y*k,w*k,h*k);
            void Text(float x,float y,float width,int size,string s,Color c)=>
                Caption(R(x-width/2,y-size*.72f,width,size*1.44f),s,c,Mathf.Max(8,Mathf.RoundToInt(size*k)));
            void Led(int x,string status)=>Draw(R(x-7,125,14,14),Texture("195_"+status));
            Ink=Color.white;
            if(panel)Draw(R(0,0,1500,188),Texture("195_Console"));
            if(bearing)
            {
                var dial=R(52,9,168,168);
                Draw(dial,Texture("195_Bearing"));
                Rotated(dial,Texture("195_Needle"),azimuth);
            }
            else if(panel)Text(136,91,232,24,"ОБЪЕКТ  195",Stencil);
            if(!panel)return;
            int metres=valid && range>=0 && !float.IsNaN(range)?Mathf.Clamp(Mathf.RoundToInt(range),0,9999):-1;
            for(int i=0,dec=1000;i<4;i++,dec/=10)
            {
                int n=metres<0?10:metres/dec%10;
                DrawUv(R(499+i*42,56,36,58),Texture("195_Counter"),new Rect(n/11f,0,1f/11,1));
            }
            string station=commander?T(lang,"车 长","КОМАНДИР","COMMANDER"):T(lang,"炮 手","НАВОДЧИК","GUNNER");
            string status=mode==2?T(lang,"接管受限","ОТКАЗ","BLOCKED"):mode==1?T(lang,"超越调炮","ДУБЛЬ","OVERRIDE"):
                commander?T(lang,"独立观察","ОБЗОР","OBSERVE"):stabs?T(lang,"稳定","СТАБ","STAB"):T(lang,"手动","РУЧН","MANUAL");
            Text(366,30,157,18,station,Stencil);
            Text(366,83,140,22,thermal?T(lang,"热成像","ТПВ","THERMAL"):T(lang,"日光","ДЕНЬ","DAY"),Green);
            Text(365,149,152,16,status,mode==2?Warning:Stencil);
            Led(311,stabs?"Ready":"Off"); Led(413,thermal?"Standby":"Off");
            Text(580,25,160,16,T(lang,"距离   米","ДАЛЬН.  М","RANGE   m"),Stencil);
            Text(580,149,155,17,Mathf.Repeat(azimuth,360f).ToString("000.0")+"°    "+Mathf.Abs(speed).ToString("00")+" "+T(lang,"千米/时","км/ч","km/h"),Stencil);
            var belts=coax&&weapon?weapon.GetComponentInParent<DualBelt>():null;
            Text(838,30,185,18,belts?"2A42    "+belts.Rate+" RPM":coax?"2A42     30 mm":"2A83     152 mm",Stencil);
            var ammo=weapon?weapon.CurrentAmmoType:null;
            string name=ammo?.Name??"—";
            // "TV" is a loadout choice, not the common ammunition suffix.
            if(name!=Settings.TvRound)
            {
                int suffix=name.IndexOf(' ');
                if(suffix>0)name=name.Substring(0,suffix);
            }
            bool lost=belts && belts.CookedOff;
            Text(839,83,218,23,lost?T(lang,"弹箱损毁","БК СГОРЕЛ","AMMO LOST"):name,lost?Warning:Phosphor);
            bool loaded=weapon&&weapon.Feed!=null&&weapon.Feed.AmmoTypeInBreech!=null;
            Led(750,loaded?"Ready":"Off"); Led(911,loaded?"Off":"Standby");
            Text(841,146,168,16,belts?(belts.Selected==0?"[1] ":" 1 ")+belts.Remaining(0).ToString("000")+"   "+
                (belts.Selected==1?"[2] ":" 2 ")+belts.Remaining(1).ToString("000"):loaded?T(lang,"已装填","ГОТОВ","READY"):T(lang,"待装填","ЗАРЯД","LOAD"),Stencil);
            Text(1102,30,156,17,T(lang,"鸫 - 2","ДРОЗД-2","DROZD-2"),Stencil);
            Text(1102,83,142,23,Settings.ActiveProtection&&DefenseLeft>=0?
                DefenseLeft.ToString("00")+"  /  "+DefenseRight.ToString("00"):"—   —",Green);
            Led(1049,Settings.ActiveProtection&&DefenseLeft>0?"Ready":"Off");
            Led(1147,Settings.ActiveProtection&&DefenseRight>0?"Ready":"Off");
            Text(1100,149,160,15,T(lang,"左       右","Л       П","L       R"),Stencil);
            Text(1274,30,132,17,T(lang,"激光告警","ЛАЗЕР","LASER"),Stencil);
            Text(1274,83,103,23,WarningOn?Mathf.Repeat(AlertBearing,360f).ToString("000")+"°":"—",WarningOn?Warning:Green);
            Led(1236,Settings.LaserWarning?"Ready":"Off");Led(1312,WarningOn?"Hot":"Off");
            Text(1274,149,116,15,WarningOn?T(lang,"照射","ЛУЧ","ALERT"):
                Settings.LaserWarning?T(lang,"监视","КОНТР","SCAN"):T(lang,"关闭","ВЫКЛ","OFF"),WarningOn?Warning:Stencil);
            Text(1412,30,110,17,T(lang,"烟幕","ДЫМ","SMOKE"),Stencil);
            Text(1412,83,102,25,Smoke<0?"—":Smoke.ToString("00"),Phosphor);
        }
        internal static void GunnerConsole(string lang,bool panel,bool dial,string dl,float azimuth,float range,bool valid,WeaponSystem weapon,bool coax,bool thermal)
        {
            var input=PlayerInput.Instance;
            float speed=input?.CurrentPlayerChassis?.GetActualSpeed()*3.6f??0;
            Console(lang,false,thermal,azimuth,range,valid,weapon,coax,speed,0,SystemStabilized,panel,dial);
        }
        internal static bool SystemStabilized;
        internal static void Periscope(string lang,bool thermal,float range,bool valid,bool stabs,float speed,
            Transform hull,Transform turret,WeaponSystem weapon,int selector)
        {
            Console(lang,true,thermal,Azimuth(hull,turret.forward),range,valid,weapon,
                weapon?.CurrentAmmoType?.Caliber<50,speed,selector,stabs,Settings.PanelEnabled,Settings.DialEnabled);
        }
    }
}
