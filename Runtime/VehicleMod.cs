using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GHPC;
using GHPC.Mission;
using GHPC.Mission.Data;
using GHPC.State;
using UnityEngine.SceneManagement;
using GHPC.Vehicle;
using HarmonyLib;
using MelonLoader;
using MelonLoader.Utils;
using UnityEngine;
using UnityEngine.Rendering;

[assembly: MelonInfo(typeof(Kare.Object195.VehicleMod), "Object-195", "0.1.5", "kare984")]
[assembly: MelonGame("Radian Simulations LLC", "GHPC")]

namespace Kare.Object195
{
    public sealed class VehicleMod : MelonMod
    {
        sealed class Pending
        {
            internal Vehicle unit;
            internal VehicleVariant model;
            internal bool mounted;
            internal float timeout;
        }
        static readonly List<Pending> units = new List<Pending>();
        static readonly Dictionary<string, AssetSet> sets = new Dictionary<string, AssetSet>();
        readonly ShowcasePolicy[] bays = VehicleVariant.All.Select(m => new ShowcasePolicy()).ToArray();
        bool initialized, waiting;
        float nextCheck, nextLookup;
        int triesRemaining;

        public override void OnInitializeMelon()
        {
            try
            {
                Settings.Register();
                SevenAxles.Install(HarmonyInstance);
                Powerpack.Install(HarmonyInstance);
                MainMagazine.Install(HarmonyInstance);
                Drozd.Install(HarmonyInstance);
                SmokeTubes.BindLaunch(HarmonyInstance);
                StationBinding.Install(HarmonyInstance);
                NativeInspection.Install(HarmonyInstance);
                AmmoInspectionMask.Install(HarmonyInstance);
                NativeHitMask.Install(HarmonyInstance);


                ScopeRendering.Install(HarmonyInstance);



                UnitRegistry.Install(HarmonyInstance);
                try { TrainingRange.Install(HarmonyInstance); }
                catch (Exception ex) { MelonLogger.Warning("[Object-195] Training range unavailable: " + ex); }
                initialized = true;
                MelonLogger.Msg("[Object-195] Standalone unit ready. No mission replacements.");
            }
            catch (Exception ex) { MelonLogger.Error("[Object-195] initialization failed " + ex); }
        }
        internal static void Track(Vehicle v, VehicleVariant model)
        {
            if (!v || units.Any(t => t.unit == v))
                return;
            units.Add(new Pending { unit = v, model = model });
            if (v.isActiveAndEnabled) MainMagazine.Attach(v);
        }
        static AssetSet Models(VehicleVariant model)
        {
            if (!sets.TryGetValue(model.Key, out var data))
            {
                var root = Path.Combine(MelonEnvironment.ModsDirectory, model.Key);
                sets[model.Key] = data = new AssetSet(root, model);
            }
            return data;
        }
        public override void OnSceneWasLoaded(int buildIndex, string sceneName)
        {
            if (!initialized)
                return;
            nextLookup = 0;
            NativeInspection.Install(HarmonyInstance);
            UnitRegistry.Discover();
            if (!Settings.Showcase || !bays[0].Enter(sceneName))
                return;

            for (int i = 1; i < bays.Length; i++)
                bays[i].Enter(sceneName);
            int ticket = bays[0].Generation;
            try
            {
                var status = StateController.RunOrDefer(GameState.PlayerReady, state => PlayerReady(ticket), GameStatePriority.Lowest);
                if (status == GameStateInvocationStatus.Fail)
                    BeginWait(ticket, 2f);
            }
            catch (Exception e) { MelonLogger.Error("[Object-195] showcase scene init " + e); }
        }
        System.Collections.IEnumerator PlayerReady(int generation)
        {
            BeginWait(generation, 0f);
            Tick();
            yield break;
        }
        void BeginWait(int generation, float delay)
        {
            if (!bays[0].Current(generation, ShowcasePolicy.Scene) || waiting)
                return;
            nextCheck = Time.realtimeSinceStartup + delay;
            triesRemaining = 180;
            waiting = true;
        }
        public override void OnSceneWasUnloaded(int buildIndex, string sceneName)
        {
            foreach (var policy in bays)
                if (policy.Leave(sceneName))
                    waiting = false;
            Prune();
        }
        static void Prune()
        {
            units.RemoveAll(t => !t.unit);
            if (units.Count != 0)
                return;
            foreach (var item in sets.Values)
                item.Release();
            sets.Clear();
            RoundCatalog.Release();
            Loom.Clear();



        }

        public override void OnLateUpdate()
        {
            if (initialized) MissileFlight.Track();
        }

        public override void OnUpdate()
        {
            if (!initialized)
                return;
            float now = Time.realtimeSinceStartup;
            if(sets.Count>0 && Wardrobe.Check(now))
                foreach(var data in sets.Values)data.CheckCoat();
            if (now >= nextLookup)
            {
                nextLookup = now + (Time.timeSinceLevelLoad < 5f ? .7f : 6f);
                UnitRegistry.Discover();
                Prune();
            }
            Tick();
        }
        void Tick()
        {
            float now = Time.realtimeSinceStartup;
            if (waiting && now >= nextCheck)
            {
                nextCheck = now + .25f;
                if (--triesRemaining <= 0)
                {
                    waiting = false;
                    MelonLogger.Warning("[Object-195] showcase timed out");
                }
                else if (SceneManager.GetSceneByName(ShowcasePolicy.Scene).isLoaded)
                {
                    var spawner = UnityEngine.Object.FindObjectOfType<UnitSpawner>();
                    if (spawner && spawner.PrefabLookup && spawner.PrefabLookup.AllUnits != null)
                    {
                        UnitRegistry.Register(spawner.PrefabLookup);
                        if (VehicleVariant.All.All(m => UnitRegistry.Ours(spawner.PrefabLookup, m)))
                        {
                            waiting = false;
                            for (int i = 0; i < bays.Length; i++)
                            {
                                try
                                {
                                    Showcase(spawner, VehicleVariant.All[i], bays[i]);
                                }
                                catch (Exception e) { MelonLogger.Error("[Object-195] showcase " + i + " " + e); }
                            }
                        }
                    }
                }
            }
            for (int i = units.Count - 1; i >= 0; i--)
            {
                var task = units[i];
                var v = task.unit;
                if (!v || task.mounted || !v.isActiveAndEnabled)
                    continue;
                if (task.timeout <= 0)
                    task.timeout = now + 45f;
                try
                {
                    if (v.UniqueName != task.model.Key)
                        throw new InvalidOperationException("Vehicle key changed " + v.UniqueName);
                    if (v.GetComponent<VisualBinding>() || Mount(v, task.model))
                    {
                        task.mounted = true;
                        continue;
                    }
                    if (now > task.timeout)
                        throw new TimeoutException("Waiting for native pivots");
                }
                catch (Exception ex)
                {
                    task.mounted = true;
                    MelonLogger.Error("[" + task.model.Key + "] mount failed " + ex);
                }
            }
        }

        // Probe both track footprints. The grass bank behind the parking
        // row is close enough that a centre-only ground ray can miss a wall.
        static bool ClearBay(Vector3 candidate, Vehicle[] vehicles, out Vector3 point)
        {
            point=candidate;
            if(vehicles.Any(o=>o && Vector3.Distance(o.transform.position,candidate)<8.7f))return false;
            int mask=1<<GHPC.Utility.CodeUtils.LAYER_INDEX_TERRAIN;
            Quaternion facing=Quaternion.Euler(0,ShowcasePolicy.Heading,0);
            float low=float.PositiveInfinity, high=float.NegativeInfinity;
            for(int x=-1;x<=1;x++)for(int z=-2;z<=2;z++)
            {
                var origin=candidate+facing*new Vector3(1.56f*x,30,1.66f*z);
                if(!Physics.Raycast(origin,Vector3.down,out var hit,65,mask,QueryTriggerInteraction.Ignore) ||
                    hit.normal.y<.975f)return false;
                low=Mathf.Min(low,hit.point.y);high=Mathf.Max(high,hit.point.y);
            }
            if(high-low>.45f)return false;
            point.y=high+.12f;
            int solid=(1<<0)|(1<<14)|(1<<29)|mask;
            return !Physics.CheckBox(point+Vector3.up*1.64f,new Vector3(1.97f,1.51f,4.02f),facing,solid,QueryTriggerInteraction.Ignore);
        }
        static Vector3? FindBay(Vector3 home,Vehicle[] vehicles)
        {
            if(ClearBay(home,vehicles,out var point))return point;
            var across=Quaternion.Euler(0,ShowcasePolicy.Heading,0)*Vector3.right;
            for(int i=1;i<=5;i++)
                foreach(int direction in new[]{-1,1})
                    if(ClearBay(home+across*(i*9.3f*direction),vehicles,out point))return point;
            return null;
        }
        static void Showcase(UnitSpawner spawner, VehicleVariant model, ShowcasePolicy policy)
        {
            var vehicles = UnityEngine.Object.FindObjectsByType<Vehicle>(FindObjectsSortMode.None);
            bool present = vehicles.Any(v => v && (v.UniqueName == model.Key || v.name == model.Key || v.name == model.Display));
            if (!policy.Claim(policy.Generation, SceneManager.GetSceneByName(ShowcasePolicy.Scene).name, present))
                return;
            var spot=FindBay(new Vector3(model.BayX,23f,model.BayZ),vehicles);
            if(!spot.HasValue){
                MelonLogger.Warning("[Object-195] no clear level parking bay, skipping showcase auto spawn");
                return;
            }
            Vector3 point=spot.Value;
            Models(model);
            var data = new UnitMetaData
            {
                Name = model.Display,
                Allegiance = (Faction)0,
                Position = point,
                Rotation = Quaternion.Euler(0, ShowcasePolicy.Heading, 0),
                UnitType = (UnitType)0
            };
            var v = spawner.SpawnUnit(model.Key, data, (GHPC.AI.WaypointHolder)null, (Transform)null) as Vehicle;
            if (!v || vehicles.Contains(v) || v.UniqueName != model.Key)
                throw new InvalidOperationException("Spawn failed " + model.Key);
            MelonLogger.Msg("[" + model.Key + "] showcase nativeSpawn=True key=" + v.UniqueName +
                " instance=" + v.GetInstanceID() + " fixedPosition=" + point + " heading=" + ShowcasePolicy.Heading);
        }

        static bool Mount(Vehicle vehicle, VehicleVariant variant)
        {
            // Shared native game armor initializes using the scene's own constants.
            // Wait for the actual scene service instead of supplying fallback values.
            if (!ConstantsAndInfoManager.Instance)
                return false;
            var v = vehicle.transform;
            var nativeTurret = v.Find("---MESH---/HULL/TURRET") ?? v.Find("T72M_skirts_rig/HULL/TURRET");
            var nativeGun = nativeTurret ? nativeTurret.Find("GUN") : null;
            if (!nativeGun)
                return false;
            var renderers = vehicle.GetComponentsInChildren<Renderer>(true)
                .Where(x => x && (x is MeshRenderer || x is SkinnedMeshRenderer) && x.GetComponentInParent<Vehicle>(true) == vehicle).ToArray();
            var original = renderers.FirstOrDefault(r => r.enabled && r.sharedMaterial != null);
            if (original == null)
                return false;
            GameObject model = null;
            try
            {
                var template = VehicleFinish.Find(renderers);
                if (!template)
                    MelonLogger.Warning("[Object-195] No compatible vehicle paint found, using Standard.");
                model = Models(variant).CreateExterior(template, nativeTurret.gameObject.layer, out var art);
                model.name = variant.Key + "_Exterior";
                model.transform.SetParent(v, false);
                model.transform.localPosition = Vector3.zero; // Measured against the track soles in LateUpdate.
                var follower = vehicle.gameObject.AddComponent<VisualBinding>();
                try
                {
                    follower.Initialize(vehicle, model, nativeTurret, nativeGun, art);
                }
                catch { UnityEngine.Object.Destroy(follower); throw; }
                MelonLogger.Msg("[" + variant.Key + "] attached exterior to unit " + vehicle.GetInstanceID() + "; display=[" + vehicle.FriendlyName + "] object=[" + vehicle.name + "] native visual renderers=" + follower.NativeCount + " meshes=" + model.GetComponentsInChildren<Renderer>(false).Length);
                return true;
            }
            catch { if (model != null) UnityEngine.Object.Destroy(model); throw; }
        }
    }

}
