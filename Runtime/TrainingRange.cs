using System;
using System.Collections.Generic;
using System.Linq;
using Eflatun.SceneReference;
using GHPC;
using GHPC.Camera;
using GHPC.Mission;
using GHPC.Mission.Data;
using GHPC.Player;
using GHPC.State;
using GHPC.UI;
using GHPC.Vehicle;
using HarmonyLib;
using MelonLoader;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Kare.Object195
{
    // Use the installed terrain and target layout, but keep a distinct menu entry,
    // score history, flex data and player order. Never edit a stock mission in place.
    internal static class TrainingRange
    {
        internal const string Id = "TR01_Object195_Range";
        const string Layout = "TR01_T72M_Range";
        static MissionMetaData entry;
        static SceneReference reference;
        static readonly System.Reflection.FieldInfo Catalog = AccessTools.Field(typeof(MissionMenuSetup), "_allMissionsScriptable");

        internal static void Install(HarmonyLib.Harmony patch)
        {
            patch.Patch(AccessTools.PropertyGetter(typeof(SceneReference), "Name"),
                postfix: new HarmonyMethod(typeof(TrainingRange), nameof(Identity)));
            patch.Patch(AccessTools.Method(typeof(SceneController), "LoadSceneByName"),
                prefix: new HarmonyMethod(typeof(TrainingRange), nameof(Load)));
            patch.Patch(AccessTools.Method(typeof(MissionSceneMeta), "Awake"),
                prefix: new HarmonyMethod(typeof(TrainingRange), nameof(Prepare)));
            RangeSigns.Install(patch);
            patch.Patch(AccessTools.Method(typeof(MissionMenuSetup), "Awake"),
                prefix: new HarmonyMethod(typeof(TrainingRange), nameof(Register)));
        }

        static void Identity(SceneReference __instance, ref string __result)
        {
            if (ReferenceEquals(__instance, reference)) __result = Id;
        }

        static void Load(ref string __0)
        {
            if (__0 == Id && entry != null && !DynamicMissionComposer.CampaignMode) __0 = Layout;
        }

        static void Register(MissionMenuSetup __instance)
        {
            try
            {
                var all = Catalog?.GetValue(__instance) as AllMissionsMetaDataScriptable;
                var theater = all?.Theaters?.FirstOrDefault(t => t && t.Key == "FG85_TR01");
                if (!theater || theater.Missions == null) return;
                var list = theater.Missions;
                if (entry != null && entry.FlexMissionData && list.Contains(entry)) return;
                var previous = reference;
                if (list.Any(m => m != null && !m.IsCategory &&
                    !ReferenceEquals(m.MissionSceneReference, previous) && m.MissionSceneReference?.Name == Id)) return;
                var source = list.FirstOrDefault(m => m != null && !m.IsCategory && m.MissionSceneReference?.Name == Layout);
                if (source == null || !source.FlexMissionData) return;
                var copy = Object.Instantiate(source.FlexMissionData);
                copy.name = Id;
                var player = copy.MissionData.FriendlySpawnInfo.SpawnOrders[0];
                if (ReferenceEquals(player, source.FlexMissionData.MissionData.FriendlySpawnInfo.SpawnOrders[0]))
                {
                    Object.Destroy(copy);
                    throw new InvalidOperationException("Shared start order");
                }
                player.Key = VehicleVariant.One.Key;
                reference = new SceneReference(source.MissionSceneReference.Guid);
                entry = new MissionMetaData
                {
                    MissionName = "Object 195 Training Range",
                    MissionSceneReference = reference,
                    FactionInfo = new List<FactionMissionInfo> { new FactionMissionInfo(Faction.Red, RangeSigns.Briefing()) },
                    DefaultTime = source.DefaultTime,
                    TimeOptions = source.TimeOptions?.ToArray(),
                    NoCustomization = true,
                    FlexMissionData = copy
                };
                if (reference.Name != Id || entry.IsCategory) throw new InvalidOperationException("Invalid scenario key");
                theater.Missions = list.Where(m => previous == null || m == null ||
                    !ReferenceEquals(m.MissionSceneReference, previous)).Concat(new[] { entry }).ToArray();
                MelonLogger.Msg("[Object-195] Grafenwoehr range ready: " + reference.Name);
            }
            catch (Exception ex) { MelonLogger.Warning("[Object-195] Cannot register training range: " + ex); }
        }

        internal static bool Owns(MissionMetaData mission) => entry != null && ReferenceEquals(mission, entry);

        static void Prepare(MissionSceneMeta __instance)
        {
            if (entry == null || DynamicMissionComposer.CampaignMode || !__instance ||
                __instance.gameObject.scene.name != Layout ||
                !ReferenceEquals(PersistentDataManager.GetStateData()?.MetaData, entry)) return;
            __instance.DynamicMetadata = entry.FlexMissionData;
            UnitRegistry.Discover();
            if (!__instance.GetComponent<TrainingCourse>()) __instance.gameObject.AddComponent<TrainingCourse>();
            MelonLogger.Msg("[Object-195] Training range loaded.");
        }
    }

    internal sealed partial class TrainingCourse : MonoBehaviour
    {
        Vehicle player;
        RangeDefense defense;

        void Update()
        {
            if (!StateController.IsGameStateTriggered(GameState.GameReady)) return;
            if (!player)
            {
                var input = PlayerInput.Instance;
                var unit = input ? input.CurrentPlayerUnit as Vehicle : null;
                if (!unit || unit.UniqueName != VehicleVariant.One.Key) return;
                player = unit;
                RangeSigns.FreeFire(gameObject.scene);
                if (!defense) defense = gameObject.AddComponent<RangeDefense>();
                defense.Mount(player);
            }
            if (!mounted) PlaceTargets();
            if (!routeSet && Time.time >= routeAt) StartRoute();
            var controls = PlayerInput.Instance;
            if (!controls || controls.CurrentPlayerUnit != player || player.Neutralized ||
                AarController.InAar || !SosnaScopeCanvas.CanShow(controls)) return;
            if (!Input.GetKey(KeyCode.LeftControl) && !Input.GetKey(KeyCode.RightControl)) return;
            if (Input.GetKeyDown(KeyCode.F6)) defense.Begin(false);
            else if (Input.GetKeyDown(KeyCode.F7)) defense.Begin(true);
            else if (Input.GetKeyDown(KeyCode.F8)) defense.StopDemo();
        }
    }
}
