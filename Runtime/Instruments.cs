using System;
using GHPC;
using GHPC.Weapons;
using UnityEngine;
using GHPC.Player;
namespace Kare.Object195
{
    internal static partial class SosnaHud
    {
        // A: repeat a successful measurement briefly. B: keep range on glass and
        // azimuth on the tube display. C: use the narrow retaining rail.
        internal static int Layout = 2;
        internal static int ParseLayout(string value)
        {
            switch(value?.Trim().ToUpperInvariant())
            {
                case "A": return 0;
                case "B": return 1;
                default: return 2;
            }
        }
        static float rangeTime = float.NegativeInfinity;
        static int rangeSource;
        internal static void RangeEcho(int source)
        {
            rangeTime=Time.time;
            rangeSource=source;
        }
        static float Unit(int width,int height)=>Mathf.Min(width/1960f,height/1080f);
        static float ApertureHeight(int width,int height)=>height-(Layout==2?44:100)*Unit(width,height);
        // Only the opaque border changes. The in-game camera and reticle remain centred.
        internal static Rect ThermalViewport(int width,int height)
        {
            float pane=1540*Unit(width,height), h=ApertureHeight(width,height);
            return new Rect((width-pane)*.5f+pane*(20f/1500),h*(24f/940),pane*(1460f/1500),h*(882f/940));
        }
        static void Fill(Rect r, Color c) {Ink=c;Draw(r,Texture2D.whiteTexture); Ink=Color.white;}
        internal static void DrawScopeFrame(bool thermal)
        {
            var v=ThermalViewport(Width,Height);
            Fill(new Rect(0,0,Width,v.y+.7f),Color.black);
            Fill(new Rect(0,v.yMax-.7f,Width,Height-v.yMax+1),Color.black);
            Fill(new Rect(0,0,v.x+.7f,Height),Color.black);
            Fill(new Rect(v.xMax-.7f,0,v.x+1,Height),Color.black);
            float k=Unit(Width,Height),width=1540*k,h=ApertureHeight(Width,Height);
            Ink=SceneController.IsDaytime?Color.white:new Color32(173,156,130,255);
            Draw(new Rect((Width-width)*.5f,0,width,h+.45f),Texture("195_Frame"));
            Ink=Color.white;
        }

        // The TV feed has its own symbology and palette.
        static readonly Color Phosphor = new Color32(229,191,124,255), Green = new Color32(169,205,139,255);
        static readonly Color Stencil = new Color32(31,33,31,255), RedInk = new Color32(130,26,15,255);
        static readonly Color InstrumentWhite = new Color32(252,248,228,255), Amber = new Color32(255,201,80,255),
            RedLamp = new Color32(255,99,67,255);
        static Color PanelPaint => SceneController.IsDaytime ? Color.white : new Color32(163,140,116,255);
        static string T(string code,string zh,string ru,string en)=>code=="ZH"?zh:code=="RU"?ru:en;
        static void Caption(Rect r,string text,Color c,int size)
        {
            if(Preview!=null)Preview.Add(new DrawItem{Rect=r,Color=c,Text=text,Station=true,FontSize=size});
        }
        static float DialHeading(float angle,float scale) =>
            Mathf.Repeat(Mathf.Round(Mathf.Repeat(angle,360f)*scale)/scale,360f);

        internal static int DefenseLeft=-1, DefenseRight=-1, Smoke=-1;
        internal static float AlertBearing;
        internal static bool WarningOn;
        // North stays at the top of the warning compass. The existing left-hand
        // gauge continues to show the turret angle relative to the hull.
        internal static float MapHeading(Vector3 direction) =>
            Mathf.Repeat(Mathf.Atan2(direction.x,direction.z)*Mathf.Rad2Deg,360f);
        internal static float GunMapHeading(Transform hull,float azimuth)
        {
            float a=azimuth*Mathf.Deg2Rad;
            return MapHeading(hull.forward*Mathf.Cos(a)+hull.right*Mathf.Sin(a));
        }
        static string RoundCode(string lang,string name)
        {
            if(name==Settings.TvRound)return "TV";
            if(name=="3BK195")return T(lang,"破","К","HEAT");
            if(name=="3OF-195"||name.StartsWith("3UO",StringComparison.Ordinal))return T(lang,"榴","О","HE");
            if(name=="9M-195")return T(lang,"导","У","MSL");
            if(name.StartsWith("3BM",StringComparison.Ordinal)||name.StartsWith("3UBR",StringComparison.Ordinal))
                return T(lang,"穿","Б","AP");
            return name.Length>5?"—":name;
        }
        enum LoadState { Empty, Loading, Ready, Fault }
        // The weapon remembers the last shot during a reload. Only the breech
        // tells us what is actually chambered. A cycling 2A42 also has a known
        // belt while its bolt is open. Preselecting a main round must not display it.
        static LoadState ReadLoad(WeaponSystem weapon,DualBelt belts,out string name)
        {
            var feed=weapon?weapon.Feed:null;
            bool lost=belts&&belts.CookedOff;
            var round=feed&&!lost?feed.AmmoTypeInBreech:null;
            bool feeding=belts&&feed&&feed.Cycling&&!lost&&belts.Remaining(belts.Selected)>0;
            name=round?.Name??(feeding?feed.LoadedClipType?.Name:null)??"—";
            if(name!=Settings.TvRound)
            {
                int suffix=name.IndexOf(' ');
                if(suffix>0)name=name.Substring(0,suffix);
            }
            if(!feed||lost||weapon.Damaged||(feed.Damaged&&round==null))return LoadState.Fault;
            if(round!=null)return LoadState.Ready;
            return feed.Reloading||feeding||(!belts&&feed.Cycling&&!feed.WaitingOnMissile)
                ?LoadState.Loading:LoadState.Empty;
        }
        // Optical readouts stay tied to the glass, independent of reticle motion.
        static void GlassStrip(Rect glass,float k,string lang,bool commander,bool thermal,
            int mode,int metres,LoadState state,string round,bool echo)
        {
            float y=glass.yMax-53*k;
            Color letters=SceneController.IsDaytime?Color.white:new Color32(211,217,204,255);
            void Flag(float along,string key,bool alert=false)
            {
                float width=k*(12+key.Length*(lang=="ZH"&&key.Length<3?22:15));
                var rect=new Rect(glass.x+glass.width*along-width*.5f,y,width,34*k);
                Fill(rect,new Color32(4,7,9,210));
                Caption(rect,key,alert?RedLamp:letters,Mathf.Max(10,Mathf.RoundToInt(k*22)));
            }
            Flag(.065f,state==LoadState.Fault?T(lang,"故障","ОТК","FAIL"):
                state==LoadState.Ready?T(lang,"就绪","ГОТ","RDY"):
                state==LoadState.Loading?T(lang,"装填","ЗАР","LOAD"):T(lang,"空膛","ПУСТ","EMPTY"),state==LoadState.Fault);
            Flag(.354f,RoundCode(lang,round));
            if(echo)Flag(.604f,metres<0?"----":metres.ToString("0000"));
            Flag(.797f,commander?mode==1?T(lang,"接管","ДУБ","OVR"):T(lang,"周视","ПАН","OBS"):
                thermal?T(lang,"热像","ТПВ","IR"):T(lang,"白光","ОСН","DAY"));
        }

        static void Console(string lang,bool commander,bool thermal,float azimuth,float range,bool valid,
            WeaponSystem weapon,bool coax,float speed,int mode,bool stabs,bool panel,bool bearing,Transform hull)
        {
            if(!panel&&!bearing)return;
            Drozd.ReadPanel();
            var glass=ThermalViewport(Width,Height);
            float k=Unit(Width,Height), x0=Width*.5f-980*k;
            float y0=(Height-1080*k)*.5f;
            Rect R(float x,float y,float w,float h)=>new Rect(x0+x*k,y0+y*k,w*k,h*k);
            void Text(float x,float y,float width,int size,string s,Color c)=>
                Caption(R(x-width/2,y-size*.72f,width,size*1.44f),s,c,Mathf.Max(8,Mathf.RoundToInt(size*k)));
            void Led(int x,int y,string status)=>Draw(R(x-12,y-12,24,24),Texture("195_"+status));
            bool day=SceneController.IsDaytime;
            Color backlight=day?Color.white:new Color32(228,208,180,255);
            Color ivory=backlight*InstrumentWhite, amber=backlight*Amber, warning=backlight*RedLamp;
            Color print=day?new Color32(220,218,193,255):new Color32(191,166,131,255);
            float gun=hull?GunMapHeading(hull,azimuth):0;
            if(panel)
            {
                Ink=day?Color.white:new Color32(166,147,127,255);
                var rack=Texture("195_Shroud");
                // The instruments must stay round on narrow displays. Extend only
                // the unmarked cast edges to the ends of the sight housing.
                for(int side=0;side<2;++side)
                {
                    Rect body=R(side==0?0:1749.5f,0,210.5f,1080);
                    float u=.5f*side;
                    if(y0>.01f)
                    {
                        const float edge=12f/1080f;
                        DrawUv(new Rect(body.x,0,body.width,y0+.6f),rack,new Rect(u,1-edge,.5f,edge));
                        DrawUv(new Rect(body.x,body.yMax-.6f,body.width,y0+.6f),rack,new Rect(u,0,.5f,edge));
                    }
                    DrawUv(body,rack,new Rect(u,0,.5f,1));
                }
                float y=ApertureHeight(Width,Height);
                var rail=new Rect(x0+210*k,y-.5f,1540*k,Height-y+1);
                DrawUv(rail,Texture("195_Console"),Layout==2?new Rect(0,.25f,1,.25f):new Rect(0,.5f,1,.5f));
            }
            Ink=backlight;
            if(bearing)
            {
                var dial=R(26,88,158,158);
                Draw(dial,Texture("195_Bearing"));
                Rotated(dial,Texture("195_Needle"),azimuth);
            }
            else if(panel)Text(105,167,144,15,"ОБЪЕКТ  195",ivory);
            if(!panel){Ink=Color.white;return;}
            Text(105,74,119,15,T(lang,"炮塔方位","БАШНЯ","TURRET"),print);
            // Each moving readout sits in its own instrument. Keep the small tubes
            // centred on their individual sockets, including the fractional digit.
            var numbers=Texture("195_Counter");
            void Tube(int x, int y, int digit) =>
                DrawUv(R(x-9,y-14.5f,18,29),numbers,new Rect(digit/11f,0,1f/11,1));
            if(bearing)
            {
                int angle=Mathf.RoundToInt(DialHeading(azimuth,10f)*10f)%3600;
                Tube(68,281,angle/1000);
                Tube(89,281,angle/100%10);
                Tube(110,281,angle/10%10);
                Tube(134,281,angle%10);
                Fill(R(120.7f,290.2f,2.6f,2.6f),backlight*new Color32(255,149,66,255));
                Ink=backlight;
            }
            float kmh=float.IsNaN(speed)||float.IsInfinity(speed)?0f:Mathf.Abs(speed);
            var gauge=R(32,321,146,146);
            Draw(gauge,Texture("195_Speed"));
            Rotated(gauge,Texture("195_SpeedNeedle"),Mathf.Min(kmh,100f)*2.6f-130f);
            int velocity=Mathf.RoundToInt(Mathf.Min(kmh,999f));
            if(velocity>=100)Tube(59,494,velocity/100);
            Tube(80,494,velocity/10%10);
            Tube(101,494,velocity%10);

            var active=GHPC.Camera.CameraSlot.ActiveInstance;
            int step=active?active.FovIndex+1:1;
            int stops=active&&active.OtherFovs!=null?active.OtherFovs.Length+1:1;
            var belts=coax&&weapon?weapon.GetComponentInParent<DualBelt>():null;
            LoadState state=ReadLoad(weapon,belts,out string name);
            bool loaded=state==LoadState.Ready, fault=state==LoadState.Fault;
            bool lost=belts&&belts.CookedOff;
            Text(105,812,134,16,belts?"2A42   "+belts.Rate+" RPM":coax?"2A42   30 mm":"2A83   152 mm",print);
            Led(48,855,loaded?"Ready":"Off");
            Led(162,855,fault?"Hot":loaded?"Off":"Standby");
            Text(105,855,74,15,fault?T(lang,"故障","ОТКАЗ","FAULT"):
                loaded?T(lang,"已装填","ГОТОВ","READY"):
                state==LoadState.Loading?T(lang,"待装填","ЗАРЯД","LOAD"):T(lang,"空膛","ПУСТ","EMPTY"),
                fault?warning:loaded?ivory:amber);
            Text(105,belts?904:922,131,17,lost?T(lang,"弹箱损毁","БК СГОРЕЛ","AMMO LOST"):name,lost?warning:loaded?ivory:amber);
            if(belts)Text(105,938,138,14,(belts.Selected==0?"[1] ":" 1 ")+belts.Remaining(0).ToString("000")+"   "+
                (belts.Selected==1?"[2] ":" 2 ")+belts.Remaining(1).ToString("000"),print);

            // Mechanical drums. Separate numerals align with their two rotating sleeves.
            void Count(int x,int y,int value)
            {
                string code=value<0?"--":Mathf.Min(value,99).ToString("00");
                Text(x-9.5f,y,19,18,code.Substring(0,1),Stencil);
                Text(x+9.5f,y,19,18,code.Substring(1,1),Stencil);
            }
            bool protection=Settings.ActiveProtection&&DefenseLeft>=0&&DefenseRight>=0;
            Text(105,564,134,16,T(lang,"鸫 - 2","ДРОЗД-2","DROZD-2"),print);
            Count(66,605,protection?DefenseLeft:-1);
            Count(144,605,protection?DefenseRight:-1);
            Led(66,642,protection?DefenseLeft>0?"Ready":"Standby":"Off");
            Led(144,642,protection?DefenseRight>0?"Ready":"Standby":"Off");
            Text(105,642,47,13,T(lang,"左  右","Л  П","L  R"),print);
            Text(73,701,79,16,T(lang,"烟幕","ДЫМ","SMOKE"),print);
            Count(145,701,Smoke);

            var compass=R(1774,84,160,160);
            Text(1854,70,124,15,T(lang,"方位","АЗИМУТ","AZIMUTH"),print);
            if(hull)
            {
                Rotated(compass,Texture("195_CompassHull"),MapHeading(hull.forward));
                Rotated(compass,Texture("195_CompassGun"),gun);
            }
            if(WarningOn)Rotated(compass,Texture("195_CompassAlert"),AlertBearing);
            Text(1854,271,132,16,T(lang,"激光","ЛАЗЕР","LASER"),print);
            Text(1854,315,66,19,WarningOn?DialHeading(AlertBearing,1f).ToString("000")+"°":
                Settings.LaserWarning?"—":T(lang,"关","ВЫКЛ","OFF"),WarningOn?warning:ivory);
            Led(1798,315,Settings.LaserWarning?"Ready":"Off");
            Led(1910,315,WarningOn?"Hot":"Off");
            string station=commander?T(lang,"车 长","КОМАНДИР",k<.72f?"CMDR":"COMMANDER"):T(lang,"炮 手","НАВОДЧИК","GUNNER");
            string status=mode==2?T(lang,"接管受限","ОТКАЗ","BLOCKED"):mode==1?T(lang,"超越调炮","ДУБЛЬ","OVERRIDE"):
                commander?T(lang,"独立观察","ОБЗОР","OBSERVE"):stabs?T(lang,"稳定","СТАБ","STAB"):T(lang,"手动","РУЧН","MANUAL");
            Text(1854,823,121,15,station,print);
            Text(1854,876,119,17,status,mode==2?warning:ivory);
            Text(1854,943,79,14,thermal?T(lang,"热成像","ТПВ","THERMAL"):T(lang,"白光","ДЕНЬ","DAY"),thermal?amber:ivory);
            Led(1796,943,mode==2?"Hot":stabs?"Ready":"Off");
            Led(1912,943,thermal?"Standby":"Off");
            Text(1854,753,66,15,step+" / "+stops,ivory);
            Fill(R(1802+12*Mathf.Clamp(step-1,0,8),413,8,6),amber);
            if(step<stops)Fill(R(1848,507,12,2.2f),amber);
            if(step>1)Fill(R(1848,613,12,2.2f),amber);
            if(thermal)Fill(R(1848,719,12,2.2f),amber);
            int metres=valid&&range>=0&&!float.IsInfinity(range)?Mathf.Clamp(Mathf.RoundToInt(range),0,9999):-1;
            if(Layout!=2)
            {
                bool compassMode=Layout==1;
                int value=compassMode?Mathf.RoundToInt(DialHeading(gun,10f)*10f)%3600:metres;
                float sw=k*1540/1500f,sh=k*100/94f;
                Rect Base(float x,float y,float width,float height)=>
                    new Rect((Width-width*sw)*.5f+(x-750)*sw,Height-100*k+(y-height*.5f)*sh,width*sw,height*sh);
                Ink=backlight;
                for(int i=0,dec=1000;i<4;i++,dec/=10)
                {
                    int n=value<0?10:value/dec%10;
                    DrawUv(Base(687+42*i,43,36,58),numbers,new Rect(n/11f,0,1f/11,1));
                }
                if(compassMode)Fill(Base(792,65,4.5f,4.5f),new Color32(255,145,58,255));
                int small=Mathf.Max(10,Mathf.RoundToInt(16*k));
                Caption(Base(590,42,91,31),compassMode?T(lang,"炮口方位","АЗИМУТ","GUN AZ"):T(lang,"测距","ДАЛЬН.","RANGE"),Stencil,small);
                Caption(Base(910,42,92,31),compassMode?T(lang,"度  °","ГРАД  °","DEG  °"):T(lang,"米  m","МЕТРЫ","m"),Stencil,small);
            }
            Ink=Color.white;
            var own=PlayerInput.Instance?.CurrentPlayerUnit;
            float age=Time.time-rangeTime;
            bool echo=own&&rangeSource==own.GetInstanceID()&&age>=0f&&age<3f;
            GlassStrip(glass,k,lang,commander,thermal,mode,metres,state,name,Layout!=0||echo);
        }

        internal static void GunnerConsole(string lang,bool panel,bool dial,string dl,float azimuth,float range,bool valid,WeaponSystem weapon,bool coax,bool thermal)
        {
            var input=PlayerInput.Instance;
            float speed=input?.CurrentPlayerChassis?.GetActualSpeed()*3.6f??0;
            Console(lang,false,thermal,azimuth,range,valid,weapon,coax,speed,0,SystemStabilized,panel,dial,
                (input?.CurrentPlayerUnit as GHPC.Vehicle.Vehicle)?.RootTransform);
        }
        internal static bool SystemStabilized;
        internal static void Periscope(string lang,bool thermal,float range,bool valid,bool stabs,float speed,
            Transform hull,Transform turret,WeaponSystem weapon,int selector)
        {
            Console(lang,true,thermal,Azimuth(hull,turret.forward),range,valid,weapon,
                weapon?.CurrentAmmoType?.Caliber<50,speed,selector,stabs,Settings.PanelEnabled,Settings.DialEnabled,hull);
        }
    }
}
