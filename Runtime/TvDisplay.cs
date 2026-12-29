using UnityEngine;

namespace Kare.Object195
{
    internal static partial class SosnaHud
    {
        internal static void TvDisplay(bool locked,bool missed,float fov,Vector3 flight)
        {
            float k=Mathf.Min(Width/1540f,Height/900f);
            int font=Mathf.Max(12,Mathf.RoundToInt(k*19));
            string lang=Settings.PanelLanguage;
            float x=Width*.5f, y=Height*.5f;
            var white=new Color32(240,244,232,255);
            var ink=new Color32(7,15,16,186);
            Color code=locked ? Green : missed ? Phosphor : white;
            int line=Mathf.Max(1,Mathf.RoundToInt(k*1.65f));
            float gap=Height*.016f, arm=Height*.019f;

            void Tick(Rect r,Color c)
            {
                Fill(new Rect(r.x-1,r.y-1,r.width+2,r.height+2),ink);
                Fill(r,c);
            }
            void Legend(float center,float top,float wide,string txt,Color c)
            {
                var r=new Rect(center-wide*k*.5f,top,wide*k,34*k);
                Fill(r,ink);Caption(r,txt,c,font);
            }
            for(int i=-1;i<=1;i+=2)
            {
                for(int j=-1;j<=1;j+=2)
                {
                    float a=x+i*gap,b=y+j*gap;
                    Tick(new Rect(a-(i>0?arm:0),b,arm,line),code);
                    Tick(new Rect(a,b-(j>0?arm:0),line,arm),code);
                }
            }
            // A small open centre, visible on both white-hot and cold terrain.
            Tick(new Rect(x-1,y-1,line+1,line+1),white);
            float top=Height*.142f;
            Legend(x-194*k,top,168,"9M-195 TV",white);
            Legend(x,top,212,locked?T(lang,"已锁定","ЗАХВАТ","LOCKED"):
                missed?T(lang,"未锁定","НЕТ ЦЕЛИ","NO LOCK"):T(lang,"手动引导","РУЧНОЕ","MANUAL"),code);
            Legend(x+194*k,top,168,fov<13f?"IR    2×":"IR    1×",white);
            Legend(x,Height*.856f,510,locked ?
                T(lang,"X  解除锁定      退格键  返回","X  СНЯТЬ ЗАХВАТ     BACKSPACE  НАЗАД","X  UNLOCK       BACKSPACE  RETURN") :
                T(lang,"X  锁定目标      退格键  返回","X  ЗАХВАТ     BACKSPACE  НАЗАД","X  LOCK       BACKSPACE  RETURN"),white);

            // The two bars indicate the current direction of travel. Keep
            // the centre clear and clip both axes together when zoomed in.
            if(flight.z<=0f || fov<=0f)return;
            float focus=y/(Mathf.Tan(.5f*fov*Mathf.Deg2Rad)*flight.z);
            float dx=flight.x*focus, dy=-flight.y*focus;
            if(dx*dx+dy*dy<Height*Height*.046f*.046f)return;
            float edge=Mathf.Max(1f,Mathf.Max(Mathf.Abs(dx)/(Width*.46f),Mathf.Abs(dy)/(Height*.295f)));
            float cx=x+dx/edge, cy=y+dy/edge;
            var amber=new Color32(255,195,78,255);
            Tick(new Rect(cx-16*k,cy-line*.5f,11*k,line),amber);
            Tick(new Rect(cx+5*k,cy-line*.5f,11*k,line),amber);
        }
    }
}
