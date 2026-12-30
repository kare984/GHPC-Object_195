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
        static readonly (string id,string label,float baseline)[] profiles={
            ("3BM-195","APFSDS",850f),("3BK195","HEAT",1200f),
            ("9M-195","ATGM",1400f),
            ("3UBR11","APFSDS-T",94.35f),("3UBR10","APFSDS-T",83.13f),
            ("3UBR8","APDS-T",65.28f),("3UBR6","APBC-T",51f)
        };
        static readonly Dictionary<string,float> values=new Dictionary<string,float>(StringComparer.OrdinalIgnoreCase);
        static string Print(float value)=>value.ToString("0.######",CultureInfo.InvariantCulture);
        internal static bool TryGet(string id,out float value)=>values.TryGetValue(id,out value);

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
        // Earlier installs wrote seven values to a separate INI. Offer them as
        // the initial values only for missing entries. Never edit that file.
        internal static void Register(MelonPreferences_Category group)
        {
            Defaults();
            try
            {
                string path = Path.Combine(MelonEnvironment.UserDataDirectory, Settings.Name, FileName);
                if (File.Exists(path))
                    Read(File.ReadLines(path, Encoding.UTF8));
            }
            catch(Exception ex)
            {
                Defaults();
                MelonLogger.Warning("[Object-195] Cannot import penetration.ini. " + ex.Message);
            }
            // The old 9M-195 entry applied to both variants. Snapshot it before
            // reading any independent overrides from MelonPreferences.cfg.
            var oldMissile = values["9M-195"];
            var summary = new StringBuilder("[Object-195] mm RHA");
            void Bind(string id, string label, float initial)
            {
                // Melon writes Single through a double. Preserve readable decimals in the file.
                double initialSetting = double.Parse(initial.ToString("R", CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
                var entry = group.CreateEntry("Penetration " + id, initialSetting,
                    description: id + " " + label + " 游戏穿深（mm RHA）。大于 0，不超过 10000，保存后重启生效。");
                float value = (float)entry.Value;
                if (!(value > 0f && entry.Value <= 10000.0))
                {
                    MelonLogger.Warning("[Object-195] Invalid Penetration " + id + ". Using " + Print(initial));
                    value = initial;
                }
                values[id] = value;
                summary.Append(" ").Append(id).Append("=").Append(Print(value));
            }
            foreach (var item in profiles)
            {
                Bind(item.id, item.label, values[item.id]);
                if (item.id == "9M-195")
                    Bind(Settings.TvRound, "ATGM", oldMissile);
            }
            MelonLogger.Msg(summary.ToString());
        }
    }
}
