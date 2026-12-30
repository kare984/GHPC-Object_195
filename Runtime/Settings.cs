using System;
using System.IO;
using System.Linq;
using MelonLoader;
using MelonLoader.Utils;
using Tomlet;
using UnityEngine;

namespace Kare.Object195
{
    internal static class Settings
    {
        internal const string Name = "Object-195";
        internal static string Folder => Path.Combine(MelonEnvironment.ModsDirectory, Name);
        static MelonPreferences_Entry<bool> showcase, aps, laser, dash, azimuth, gunAudio;
        static MelonPreferences_Entry<float> min, max, sector, elevation, volume, minSize, radius, miss;
        static MelonPreferences_Entry<bool> effects;
        internal static bool Effects => effects.Value;
        internal static float MinCaliber=>Number(minSize.Value,0f,200f,30f);
        internal static float InterceptRadius=>Number(radius.Value,5f,40f,10f);
        internal static float MissRadius=>Number(miss.Value,.1f,InterceptRadius,2.6f);
        static MelonPreferences_Entry<string> language, rangeLanguage, commanderKey, takeoverKey, belt1, belt2, rounds, rateKey, missile;
        internal const string TvRound = "9M-195 TV";
        internal static string Missile => string.Equals(missile.Value?.Trim(),TvRound,StringComparison.OrdinalIgnoreCase) ? TvRound : "9M-195";
        internal static CommanderKeys.Pair CommanderBinding => CommanderKeys.Get(commanderKey.Value,takeoverKey.Value);
        internal static bool PanelEnabled => Panel;
        internal static bool DialEnabled => Dial;
        internal static string PanelLanguage => SosnaHud.Language(Language);
        internal static string RangeLanguage => SosnaHud.Language(rangeLanguage?.Value);
        internal static string CommanderLanguage => PanelLanguage;
        internal static bool Showcase => showcase.Value;
        internal static bool ActiveProtection => aps.Value;
        internal static bool LaserWarning => laser.Value;
        internal static bool Panel => dash.Value;
        internal static bool Dial => azimuth.Value;
        internal static string Language => (language.Value ?? "ZH").Trim().ToUpperInvariant();
        static float Number(float value,float low,float high,float fallback) =>
            float.IsNaN(value) || float.IsInfinity(value) ? fallback : Mathf.Clamp(value,low,high);
        internal static float Minimum => Number(min.Value,0f,5000f,70);
        internal static float Maximum => Number(max.Value,Minimum,5000f,Mathf.Max(Minimum,1500));
        internal static float HalfAngle => Number(sector.Value,1f,90f,12);
        internal static float Vertical => Number(elevation.Value,1f,90f,24);
        internal static float Volume => gunAudio.Value ? Number(volume.Value,0f,1f,.76f) : 0f;

        static string lastRate;
        static KeyCode parsedRate;
        internal static KeyCode RateKey
        {
            get
            {
                if (lastRate!=rateKey.Value || parsedRate==KeyCode.None)
                {
                    lastRate=rateKey.Value;
                    parsedRate=CommanderKeys.Parse(lastRate, KeyCode.B);
                    if (parsedRate==KeyCode.F || parsedRate==KeyCode.Alpha1 || parsedRate==KeyCode.Alpha2)
                        parsedRate=KeyCode.B;
                }
                var keys=CommanderBinding;
                return parsedRate==keys.View || parsedRate==keys.Control ? KeyCode.None : parsedRate;
            }
        }
        internal static string Belt1=>belt1.Value;
        internal static string Belt2=>belt2.Value;
        internal static int[] ShellCounts
        {
            get
            {
                var values=(rounds.Value??"").Split(',');
                var n=new int[4];
                if(values.Length==4 && Enumerable.Range(0,4).All(i=>int.TryParse(values[i],out n[i])&&n[i]>=0&&n[i]<=38)&&n.Sum()==38&&n[0]>0)return n;
                MelonLogger.Warning("[Object-195] Invalid 2A83 loadout. Using 20,6,8,4.");
                return new[]{20,6,8,4};
            }
        }
        internal static void Register()
        {
            var group = MelonPreferences.CreateCategory(Name);
            Wardrobe.Register(Name,group);
            Penetration.Register(group);
            const string belts="3UBR11 / 3UBR10 / 3UBR8 / 3UBR6 / 3UOR6 / 3UOF8";
            belt1=group.CreateEntry("2A42 Belt 1","3UBR11",description:"F 切到机炮后按 1，第一路 250 发。可选 "+belts);
            belt2=group.CreateEntry("2A42 Belt 2","3UOR6",description:"F 切到机炮后按 2，第二路 250 发。可选 "+belts);
            rateKey=group.CreateEntry("2A42 Rate Key","B",description:"选中 2A42 时在 300 和 550 发/分之间切换。避开车长按键、F、T、1 和 2。");
            rounds=group.CreateEntry("2A83 Loadout","20,6,8,4",description:"3BM-195,3BK195,3OF-195,9M-195。四类合计 38 发，第一类至少 1 发。");
            missile=group.CreateEntry("2A83 Missile","9M-195",description:"第四弹位可选 9M-195 或 9M-195 TV。TV 默认热成像，鼠标控制，X 锁定与解锁，退格键返回。");
            commanderKey=group.CreateEntry(CommanderKeys.View,CommanderKeys.ViewDefault,description:CommanderKeys.ViewHint);
            takeoverKey=group.CreateEntry(CommanderKeys.Control,CommanderKeys.ControlDefault,description:CommanderKeys.ControlHint);
            showcase = group.CreateEntry("Showcase",true,description:"在靶场展示区单独生成一辆 Object-195。不会替换任务单位。");
            aps = group.CreateEntry("Drozd-2",true,description:"鸫-2 主动防御。十个发射筒独立消耗。");
            min = group.CreateEntry("Drozd Minimum Speed",70f,description:"游戏内拦截速度下限，m/s。");
            max = group.CreateEntry("Drozd Maximum Speed",1500f,description:"游戏内拦截速度上限，m/s。");
            sector = group.CreateEntry("Drozd Azimuth Half Angle",12f,description:"以每根筒口实际朝向为中心，左右各覆盖的度数。");
            elevation = group.CreateEntry("Drozd Elevation Half Angle",24f,description:"以各筒口的仰角为中心，上下各覆盖的度数。");
            minSize=group.CreateEntry("Drozd Minimum Caliber",30f,description:"游戏内触发拦截的最低口径，毫米。");
            radius=group.CreateEntry("Drozd Radius",10f,description:"游戏内拦截判定半径，米。");
            miss=group.CreateEntry("Drozd Threat Radius",2.6f,description:"游戏内威胁判定半径，米。");
            effects=group.CreateEntry("Drozd Effects",true,description:"显示发射及拦截特效。");
            laser = group.CreateEntry("Laser Warning",true,description:"激光照射提示。");
            dash = group.CreateEntry("FCS Panel Enabled",true,description:"车长与炮手的观瞄仪表。");
            azimuth = group.CreateEntry("Turret Azimuth Enabled",true,description:"炮塔方向表。");
            var layout = group.CreateEntry("Panel Layout","C",description:"镜框布局。C 窄下沿（默认），B 下沿显示炮口方位，A 下沿显示距离且镜内距离短显 3 秒。");
            SosnaHud.Layout = SosnaHud.ParseLayout(layout.Value);
            language = group.CreateEntry("Panel Language","ZH",description:"仪表文字 ZH 中文，RU Русский，EN English。");
            rangeLanguage = group.CreateEntry("Range Language","ZH",description:"195 自由射击靶场的名称与简报。ZH 简体中文（默认），EN English，RU Русский。");
            gunAudio = group.CreateEntry("2A83 Sound",true,description:"近距离使用本车独立的 2A83 开火声。关闭后使用原版声音。");
            volume = group.CreateEntry("2A83 Sound Level",.76f,description:"主炮声效相对音量，0 到 1。");
            try
            {
                var path = Path.Combine(MelonEnvironment.UserDataDirectory, "MelonPreferences.cfg");
                var cfg = File.Exists(path) ? TomlParser.ParseFile(path) : Tomlet.Models.TomlDocument.CreateEmpty();
                if (!cfg.ContainsKey(Name) || group.Entries.Any(e => !cfg.GetSubTable(Name).ContainsKey(e.Identifier)))
                    group.SaveToFile(false);
            }
            catch (Exception ex) { MelonLogger.Warning("[Object-195] preferences " + ex.Message); }
        }
    }
}
