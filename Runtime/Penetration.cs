using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using MelonLoader;
using MelonLoader.Utils;

namespace Kare.Object195
{
    // Only the RHA field on Object-195's private AmmoType copies is configurable.
    internal static class Penetration
    {
        internal const string FileName="penetration.ini";
        const string Header=
            "# Object-195   GHPC\n"+
            "# 修改等号右侧的游戏穿深数值，单位 mm RHA。保存并重启游戏。\n"+
            "# 只影响 Object-195。弹名、弹种、制导、破片和装药量不变。小数点用 .\n"+
            "# 允许大于 0 且不超过 10000。漏写、重复或格式错误的弹种沿用默认值。\n"+
            "# 仅下列七项可调。高爆弹及燃烧榴弹由模组固定，不接受覆盖。\n"+
            "# 恢复全部默认值可把此文件改名，重启时会生成一份新的默认文件。\n"+
            "# Edit only the values in mm RHA. Restart GHPC to apply. No changes to other units.\n";
        static readonly (string id,string label,float baseline)[] profiles={
            ("3BM-195","APFSDS",850f),("3BK195","HEAT",1200f),
            ("9M-195","ATGM",1400f),
            ("3UBR11","APFSDS-T",94.35f),("3UBR10","APFSDS-T",83.13f),
            ("3UBR8","APDS-T",65.28f),("3UBR6","APBC-T",51f)
        };
        static readonly Dictionary<string,float> values=new Dictionary<string,float>(StringComparer.OrdinalIgnoreCase);
        static string Print(float value)=>value.ToString("0.######",CultureInfo.InvariantCulture);
        internal static bool TryGet(string id,out float value)=>values.TryGetValue(id,out value);

        static string Template()
        {
            var text=new StringBuilder(Header);
            for(int i=0;i<profiles.Length;i++){
                if(i==0)text.Append("\n[2A83]\n");
                if(i==3)text.Append("\n[2A42]\n");
                var item=profiles[i];
                text.Append(item.id).Append(" = ").Append(Print(item.baseline))
                    .Append("    # ").Append(item.label).Append('\n');
            }
            return text.ToString();
        }
        static void Defaults()
        {
            values.Clear();
            foreach(var item in profiles)values.Add(item.id,item.baseline);
        }
        static void Read(IEnumerable<string> lines)
        {
            var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            int lineNo=0;
            foreach(var raw in lines){
                lineNo++;
                var line=raw.Split('#',';')[0].Trim();
                if(line.Length==0 || (line.StartsWith("[") && line.EndsWith("]")))continue;
                int pos=line.IndexOf('=');
                var id=pos>0?line.Substring(0,pos).Trim():"";
                if(!values.ContainsKey(id)){
                    MelonLogger.Warning("[Object-195] penetration.ini line "+lineNo+" ignored, unknown key");
                    continue;
                }
                if(!seen.Add(id)){
                    foreach(var p in profiles)
                        if(string.Equals(id,p.id,StringComparison.OrdinalIgnoreCase))values[id]=p.baseline;
                    MelonLogger.Warning("[Object-195] duplicate "+id+" in penetration.ini, using default");
                    continue;
                }
                if(!float.TryParse(line.Substring(pos+1).Trim(),NumberStyles.AllowDecimalPoint,
                    CultureInfo.InvariantCulture,out float v) || !(v>0f && v<=10000f)){
                    MelonLogger.Warning("[Object-195] invalid penetration.ini line "+lineNo+" for "+id+", using default");
                    continue;
                }
                values[id]=v;
            }
        }
        internal static void Load()
        {
            Defaults();
            try {
                string dir=Path.Combine(MelonEnvironment.UserDataDirectory,Settings.Name);
                Directory.CreateDirectory(dir);
                string path=Path.Combine(dir,FileName);
                if(!File.Exists(path)){
                    using(var stream=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                    using(var writer=new StreamWriter(stream,new UTF8Encoding(true)))writer.Write(Template());
                } else Read(File.ReadLines(path,Encoding.UTF8));
            }catch(Exception ex){
                Defaults();
                MelonLogger.Warning("[Object-195] penetration.ini unavailable, using defaults. "+ex.Message);
            }
            var summary=new StringBuilder("[Object-195] mm RHA");
            foreach(var item in profiles)summary.Append(" ").Append(item.id).Append("=").Append(Print(values[item.id]));
            MelonLogger.Msg(summary.ToString());
        }
    }
}
