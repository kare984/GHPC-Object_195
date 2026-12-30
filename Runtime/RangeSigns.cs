using System;
using System.IO;
using MelonLoader;
using System.Linq;
using GHPC.Mission.Data;
using GHPC.UI;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Kare.Object195
{
    // The engine keys its score history by the English mission name. Translate
    // only the player-facing labels, never the key or the faction/time toggles.
    static class RangeSigns
    {
        static TMP_FontAsset typeface;
        static string language;
        static string Pick(string zh, string en, string ru) =>
            Settings.RangeLanguage == "EN" ? en : Settings.RangeLanguage == "RU" ? ru : zh;

        static string Title => Pick("195 工程训练靶场", "Object 195 Training Range", "Полигон «Объект 195»");

        internal static string Briefing() => Pick(
            "自由射击。场内有 12 辆不还击的靶车，其中 3 辆会移动。没有射击顺序、计分或时间限制。",
            "Free fire. Twelve vehicles are on the range, including three moving targets. They do not return fire. There is no set order, score or time limit.",
            "Свободная стрельба. На полигоне 12 машин, из них три движутся. Мишени не ведут ответный огонь. Порядок стрельбы свободный, без подсчёта очков и ограничения времени.");

        internal static void Install(HarmonyLib.Harmony patch)
        {
            patch.Patch(AccessTools.Method(typeof(MissionButton), "Initialize"),
                postfix: new HarmonyMethod(typeof(RangeSigns), nameof(Button)));
            patch.Patch(AccessTools.Method(typeof(MissionBriefMenu), "LoadMissionBriefing", new[] {typeof(SceneMissionKey)}),
                postfix: new HarmonyMethod(typeof(RangeSigns), nameof(Brief)));
            patch.Patch(AccessTools.Method(typeof(MissionBriefMenu), "ResetBrief"),
                prefix: new HarmonyMethod(typeof(RangeSigns), nameof(ResetBrief)));
        }

        static void Button(MissionButton __instance, MissionMetaData __1)
        {
            if (TrainingRange.Owns(__1))
                Localize(__instance.transform.GetChild(0).GetComponent<TMP_Text>(), Title, true);
        }

        static void Brief(MissionMetaData ____selectedMission, TextMeshProUGUI ____title, TextMeshProUGUI ____briefing)
        {
            if (TrainingRange.Owns(____selectedMission))
            {
                Localize(____title, Title, true);
                Localize(____briefing, Briefing(), true);
            }
            else ResetBrief(____title, ____briefing);
        }

        static void ResetBrief(TextMeshProUGUI ____title, TextMeshProUGUI ____briefing)
        {
            if (____title) ____title.GetComponent<RangeLabel>()?.Restore();
            if (____briefing) ____briefing.GetComponent<RangeLabel>()?.Restore();
        }

        static TMP_FontAsset FontFor(string text)
        {
            if (!typeface || Settings.RangeLanguage != language)
            {
                language = Settings.RangeLanguage;
                if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return null;
                var installed = Font.GetPathsToOSFonts();
                var desired = language == "ZH"
                    ? new[] {"msyh.ttc", "simhei.ttf", "Deng.ttf", "NotoSansCJK-Regular.ttc", "wqy-microhei.ttc"}
                    : new[] {"arial.ttf", "segoeui.ttf", "DejaVuSans.ttf", "LiberationSans-Regular.ttf"};
                var paths = desired.Select(f => installed.FirstOrDefault(p =>
                    String.Equals(Path.GetFileName(p), f, StringComparison.OrdinalIgnoreCase)));
                foreach (var file in paths)
                {
                    if (String.IsNullOrEmpty(file)) continue;
                    var font = new Font(file) { hideFlags = HideFlags.HideAndDontSave };
                    typeface = TMP_FontAsset.CreateFontAsset(font);
                    if (typeface && typeface.TryAddCharacters(language == "ZH" ? "训练靶场" : "Полигон"))
                    {
                        typeface.name = "Object 195 Range " + language;
                        typeface.hideFlags = HideFlags.HideAndDontSave;
                        break;
                    }
                    UnityEngine.Object.Destroy(font);
                    if (typeface) UnityEngine.Object.Destroy(typeface);
                    typeface = null;
                }
            }
            if (typeface) typeface.TryAddCharacters(text.Replace("\n", ""));
            return typeface;
        }

        static void Localize(TMP_Text label, string text, bool reuse)
        {
            if (!label) return;
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            if (reuse)
            {
                var binding = label.GetComponent<RangeLabel>() ?? label.gameObject.AddComponent<RangeLabel>();
                binding.Bind(label);
            }
            if (Settings.RangeLanguage != "EN" && (!label.font ||
                !label.font.HasCharacters(text.Replace("\n",""), out uint[] _,true,true)))
            {
                try
                {
                    var face = FontFor(text);
                    if (face) label.font = face;
                }
                catch (Exception ex) { MelonLogger.Warning("[Object-195] Sign font: " + ex.Message); }
            }
            label.text = text;
        }


        // Only the 195 copy of TR01 hosts a TrainingCourse. The two instruction
        // groups contain the painted boxes and the volumes that start timed waves.
        internal static void FreeFire(Scene scene)
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.name != "DayTime" && root.name != "NightTime") continue;
                var signs = root.transform.Find("Misc Stuff");
                if (!signs) continue;
                signs.Find("Into Message")?.gameObject.SetActive(false);
                signs.Find("1st Engagment")?.gameObject.SetActive(false);
                signs.Find("2nd Engagment")?.gameObject.SetActive(false);
            }
        }
    }

    // Mission list rows and the briefing are recycled by the base game.
    internal sealed class RangeLabel : MonoBehaviour
    {
        TMP_Text label;
        TMP_FontAsset original;
        Material shared;
        internal void Bind(TMP_Text target)
        {
            if (label) return;
            label = target;
            original = label.font;
            shared = label.fontSharedMaterial;
        }

        internal void Restore()
        {
            if (label && original)
            {
                label.font = original;
                if (shared) label.fontSharedMaterial = shared;
            }
            label = null;
        }

        void OnDisable() => Restore();
    }
}
