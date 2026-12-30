using System;
using System.Collections.Generic;
using GHPC;
using GHPC.AI;
using GHPC.AI.Sensors;
using GHPC.Crew;
using GHPC.Equipment;
using GHPC.Mission;
using GHPC.Mission.Data;
using GHPC.Utility;
using GHPC.Vehicle;
using GHPC.Weapons;
using GHPC.World;
using HarmonyLib;
using MelonLoader;
using UnityEngine;
using ShotTree = GHPC.DataStructures.Tree<GHPC.Weapons.ShotInfo>;

namespace Kare.Object195
{
    internal sealed class RangeDefense : MonoBehaviour
    {
        internal bool Running { get; private set; }
        internal string Status { get; private set; } = "";
        internal Vehicle Defender { get; private set; }
        internal Unit Attacker { get; private set; }
        internal bool ActiveProtection { get; private set; }
        internal int Shots { get; private set; }
        internal int Hits { get; private set; }

        // Coordinates are relative to the original firing line, even if the
        // observer has since turned or moved. Each lane has a separate crew.
        Vehicle player;
        Vector3 origin;
        Quaternion facing;
        Drozd drozd;
        TargetSensor observer, attackerSensor;
        float started, nextStatus;
        int lastHitShot;
        bool ready, stopped, struck;
        // GHPC replays keep the actual vehicles and their component references.
        // Reuse untouched crews. Bound the number of recorded pairs per scene
        // and never replace the vehicle in an earlier shot with a clean copy.
        const int PairsPerLane = 6;
        sealed class Lane
        {
            internal int Created;
            internal Vehicle ParkedTank;
            internal Unit ParkedCrew;

            internal bool CanResume(Vector3 front, Vector3 back)
            {
                if (!ParkedTank || !ParkedCrew) return false;
                var a = ParkedTank.transform.position - front;
                var b = ParkedCrew.transform.position - back;
                a.y = b.y = 0;
                return a.sqrMagnitude < 1f && b.sqrMagnitude < 1f;
            }
        }
        readonly Lane armour = new Lane(), protection = new Lane();
        Lane CurrentLane => ActiveProtection ? protection : armour;
        LiveRound outgoing;
        int outgoingId;
        bool? nextLane;
        static RangeDefense live, course;
        readonly HashSet<TargetSensor> passive = new HashSet<TargetSensor>();
        internal static RangeDefense Current => live;
        static bool installed;
        readonly List<Unit> actors = new List<Unit>();
        AarController review;
        static readonly System.Reflection.FieldInfo activeShot =
            AccessTools.Field(typeof(AarController), "_activeShotInfoTree");

        void BindReview()
        {
            if (review || !AarController.Instance) return;
            review = AarController.Instance;
            review.AarStarting += StartReview;
            review.AarShotChanged += ReviewShot;
        }

        static readonly System.Reflection.FieldInfo smokeEmitters =
            AccessTools.Field(typeof(VehicleSmokeManager), "_smokeScreenEmitters");

        void StartReview()
        {
            Close();
            // Vanilla OnEnable calls DestroySmokeScreenObject when a vehicle
            // is restored in replay, even if Awake never allocated an emitter
            // array. The normal OnEnable would then disable the component.
            // Only handle this exact no-emitter case in our training replay.
            var scene = SceneUnitsManager.Instance;
            if (scene == null || scene.AllUnitsInScene == null || smokeEmitters?.FieldType != typeof(ParticleSystem[])) return;
            foreach (var unit in scene.AllUnitsInScene)
            {
                if (!unit) continue;
                foreach (var manager in unit.GetComponentsInChildren<VehicleSmokeManager>(true))
                    if (!manager.HasSmokeScreen && smokeEmitters.GetValue(manager) == null)
                        smokeEmitters.SetValue(manager, Array.Empty<ParticleSystem>());
            }
        }

        // The native replay reactivates vehicles in the selected snapshot,
        // but snapshots made before a reset know nothing about later actors.
        // Only hide our own actors that were absent at this point in time.
        void ReviewShot()
        {
            if (!review || !AarController.InAar) return;
            var poses = (activeShot?.GetValue(review) as ShotTree)?.root?.Data?.UnitPoses;
            if (poses == null) return;
            foreach (var actor in actors)
            {
                if (!actor || !actor.gameObject.activeSelf) continue;
                bool visible = false;
                foreach (var pose in poses)
                    if (ReferenceEquals(pose.Unit, actor)) { visible = pose.Active; break; }
                if (!visible) Retire(actor);
            }
        }

        internal void Mount(Vehicle player)
        {
            if (!player || this.player == player) return;
            this.player = player;
            course = this;
            origin = player.transform.position;
            facing = Quaternion.Euler(0, player.transform.eulerAngles.y, 0);
        }

        // Keep a moving practice target in its driver's patrol behaviour.
        // Taking the gunner offline alone still allows a crew to spot enemies.
        internal static void SuppressScan(Unit unit)
        {
            if (!course || !unit) return;
            var ai = unit.GetComponentInChildren<UnitAI>(true);
            if (!ai || !ai.TargetSensor) return;
            try
            {
                InstallFilter();
                course.passive.Add(ai.TargetSensor);
            }
            catch (Exception ex)
            {
                MelonLogger.Warning("[Object-195] Training sensor filter: " + ex.Message);
            }
        }

        // GHPC makes a private, per-scan candidate list before testing sight,
        // spotting time and threat priority. Only remove candidates. The
        // original sensor, AI crew, weapons and damage system do all the work.
        static void RestrictCandidates(TargetSensor __instance, List<Unit> __0)
        {
            if (__0 == null) return;
            if (course && course.passive.Contains(__instance))
            {
                __0.Clear();
                return;
            }
            var lane = live;
            if (!lane) return;
            if (__instance == lane.observer) __0.Clear();
            else if (__instance == lane.attackerSensor)
            {
                if (!lane.ready) __0.Clear();
                else for (int i = __0.Count - 1; i >= 0; --i)
                    if (__0[i] != lane.Defender) __0.RemoveAt(i);
            }
            else
            {
                __0.Remove(lane.Defender);
                __0.Remove(lane.Attacker);
            }
        }

        static void InstallFilter()
        {
            if (installed) return;
            var validate = AccessTools.Method(typeof(TargetSensor), "ValidateTargetList");
            if (validate == null || validate.GetParameters()[0].ParameterType != typeof(List<Unit>))
                throw new MissingMethodException("TargetSensor.ValidateTargetList");
            new HarmonyLib.Harmony("Kare.Object195.RangeDefense").Patch(validate,
                prefix: new HarmonyMethod(typeof(RangeDefense), nameof(RestrictCandidates)));
            installed = true;
        }

        static string Text(string zh, string en, string ru) =>
            Settings.RangeLanguage == "EN" ? en : Settings.RangeLanguage == "RU" ? ru : zh;

        static bool AtGround(Vector3 p, out Vector3 ground)
        {
            bool ok = Physics.Raycast(p + Vector3.up * 60f, Vector3.down, out var hit, 120f,
                1 << CodeUtils.LAYER_INDEX_TERRAIN, QueryTriggerInteraction.Ignore);
            ground = hit.point;
            return ok && hit.normal.y > .97f;
        }

        // Keep the observer well clear of the lane, including its extension
        // behind the test vehicle. Also reject a start on top of any live unit.
        bool Clear(Vector3 from, Vector3 to)
        {
            if (!player || player.Neutralized) return false;
            Vector3 a = from - player.transform.position, b = to - player.transform.position;
            a.y = b.y = 0;
            var d = b - a;
            if (d.sqrMagnitude < 1) return false;
            // The closest point lies on the forward ray from the attacking
            // unit, including beyond the demonstration vehicle.
            float t = Mathf.Max(0f, -Vector3.Dot(a, d) / d.sqrMagnitude);
            return (a + d * t).sqrMagnitude > 30 * 30;
        }

        bool Positions(bool aps, out Vector3 front, out Vector3 back)
        {
            front = back = default;
            var units = UnityEngine.Object.FindObjectsByType<Unit>(FindObjectsSortMode.None);
            foreach (float offset in aps ? new[] { 42f, 39f, 36f, 33f } : new[] { -48f, -56f, -52f, -60f })
            {
                if (!AtGround(origin + facing * new Vector3(offset, 0, 42), out front) ||
                    !AtGround(origin + facing * new Vector3(offset, 0, aps ? 405 : 260), out back) ||
                    !Clear(back, front)) continue;
                bool free = true;
                foreach (var unit in units)
                {
                    if (!unit) continue;
                    var pos = unit.transform.position;
                    var path = front - back;
                    if ((pos - back - path * Mathf.Clamp01(Vector3.Dot(pos - back, path) / path.sqrMagnitude)).sqrMagnitude <= 12 * 12)
                    {
                        free = false;
                        break;
                    }
                }
                if (free && !Physics.Linecast(front + Vector3.up * 1.3f, back + Vector3.up * 1.4f,
                    1 << CodeUtils.LAYER_INDEX_TERRAIN, QueryTriggerInteraction.Ignore)) return true;
            }
            return false;
        }

        [ThreadStatic] static bool spawning;
        internal static bool IsSpawning => spawning;
        internal static Unit Spawn(UnitSpawner spawner, string key, Vector3 ground, Vector3 forward, Faction team)
        {
            var data = new UnitMetaData
            {
                Name = key + " (range)",
                Allegiance = team,
                Position = CodeUtils.GetTerrainAwarePosition(ground),
                Rotation = CodeUtils.GetTerrainAwareRotation(ground, forward)
            };
            bool previous = spawning;
            try
            {
                spawning = true;
                return spawner.SpawnUnit(key, data, (WaypointHolder)null, null) as Unit;
            }
            finally { spawning = previous; }
        }

        // VehicleController.OnEnable appends to the physics worker list.
        // Removal normally waits for LateUpdate (wheels wait until FixedUpdate).
        // A same-frame restart would schedule concurrent jobs on the same
        // component. Retire just these two units before they can be reused.
        static readonly System.Reflection.FieldInfo physicsVehicles =
            AccessTools.Field(typeof(NWH.NWHManager), "vehicleList");

        static void Retire(Unit unit)
        {
            if (!unit || !unit.gameObject.activeSelf) return;
            unit.gameObject.SetActive(false);
            if (physicsVehicles?.GetValue(null) is List<NWH.VehiclePhysics.VehicleController> vehicles)
                foreach (var controller in unit.GetComponentsInChildren<NWH.VehiclePhysics.VehicleController>(true))
                    vehicles.Remove(controller);
            foreach (var wheel in unit.GetComponentsInChildren<NWH.WheelController3D.WheelController>(true))
                NWH.NWHManager.wheels.Remove(wheel);
        }

        static TargetSensor Prepare(Unit unit, bool passive)
        {
            if (!unit) throw new InvalidOperationException("Unit unavailable");
            unit.SetNoPlayerControlAllowed(true);
            unit.Targetable = false;
            var ai = unit.GetComponentInChildren<UnitAI>(true);
            if (!ai || !ai.TargetSensor || !ai.isActiveAndEnabled)
                throw new InvalidOperationException(unit.UniqueName + " AI unavailable");
            ai.Entrenched = true;
            if (passive) ai.SetCrewAIEnabled(CrewPosition.Gunner, false);
            return ai.TargetSensor;
        }

        internal void Begin(bool activeProtection)
        {
            if (!player || AarController.InAar || !isActiveAndEnabled) return;
            if (activeProtection && !Settings.ActiveProtection)
            {
                Status = Text("配置中已关闭鸫-2", "Drozd-2 disabled in settings", "Дрозд-2 выключен в настройках");
                return;
            }
            if (Running && InFlight)
            {
                nextLane = activeProtection;
                WaitForRound();
                return;
            }
            Close();
            ActiveProtection = activeProtection;
            try
            {
                if (!Positions(activeProtection, out var front, out var back))
                {
                    Status = Text("演示区被占用，请回到起点", "Lane blocked. Return to start", "Полоса занята. Вернитесь на старт");
                    return;
                }
                InstallFilter();
                var spawner = UnitSpawner.Instance;
                if (!spawner) throw new InvalidOperationException("Spawner unavailable");
                string key = activeProtection ? "M901" : "M60A1RISEP";
                // Neutral shooters are never a target of the range crew. Green
                // and Neutral are outside the mission's Red/Blue victory totals.
                var lane = CurrentLane;
                bool resume = lane.CanResume(front, back);
                if (!resume && lane.Created >= PairsPerLane)
                {
                    Status = Text("演示回放已满，请重开靶场", "Replay limit. Restart range", "Лимит повторов. Перезапустите полигон");
                    return;
                }
                BindReview();
                live = this;
                if (resume)
                {
                    Defender = lane.ParkedTank;
                    Attacker = lane.ParkedCrew;
                    lane.ParkedTank = null;
                    lane.ParkedCrew = null;
                    Defender.gameObject.SetActive(true);
                    Attacker.gameObject.SetActive(true);
                }
                else
                {
                    ++lane.Created;
                    Defender = Spawn(spawner, VehicleVariant.One.Key, front, back - front, Faction.Green) as Vehicle;
                    actors.Add(Defender);
                    Attacker = Spawn(spawner, key, back, front - back, Faction.Neutral);
                    actors.Add(Attacker);
                }
                observer = Prepare(Defender, true);
                if (Defender.UniqueName != VehicleVariant.One.Key) throw new InvalidOperationException("Display vehicle missing");
                // A reactivated crew can still have its last target for one
                // scan. Hold it until a fresh scan and the vehicle setup.
                attackerSensor = Prepare(Attacker, resume);
                Shots = Hits = lastHitShot = 0;
                struck = false;
                Defender.Struck += OnStrike;
                Attacker.Struck += OnAttackerStruck;
                foreach (var gun in Attacker.WeaponsManager.Weapons)
                    if (gun?.Weapon) gun.Weapon.Fired += OnLaunch;
                started = nextStatus = Time.time;
                Running = true;
                Status = Direction() + Text(" · 准备中", " · Preparing", " · Подготовка");
                MelonLogger.Msg($"[Object-195] Range AI {key} {Attacker.InstanceId} {back} -> {Defender.InstanceId} {front} APS={activeProtection} pair={lane.Created} reused={resume}");
            }
            catch (Exception ex)
            {
                Close();
                Status = Text("无法启动演示", "Demo unavailable", "Показ недоступен");
                MelonLogger.Warning("[Object-195] Range demo: " + ex);
            }
        }

        internal void Restart() => Begin(ActiveProtection);

        bool InFlight => outgoing && outgoing.ID == outgoingId && !outgoing.IsDestroyed && outgoing.gameObject.activeInHierarchy;

        void OnLaunch(AmmoType ammo, LiveRound round)
        {
            if (!round || round.Shooter != Attacker) return;
            outgoing = round;
            outgoingId = round.ID;
            Shots++;
            nextStatus = 0;
        }

        void OnAttackerStruck(IUnit shooter, AmmoType ammo, Vector3 point) => struck = true;

        void OnStrike(IUnit shooter, AmmoType ammo, Vector3 point)
        {
            struck = true;
            // Spall and multi-layer hits can notify several times for a shot.
            if (!ReferenceEquals(shooter, Attacker) || lastHitShot >= Shots) return;
            lastHitShot = Shots;
            Hits++;
            nextStatus = 0;
        }

        string Direction() => ActiveProtection
            ? Text("右前方 · 鸫-2", "Front right · Drozd-2", "Справа · Дрозд-2")
            : Text("左前方 · 装甲", "Front left · Armour", "Слева · Броня");

        void Update()
        {
            if (!Running || AarController.InAar) return;
            if (!Defender || !Attacker || !Clear(Attacker.transform.position, Defender.transform.position))
            {
                if (Defender && Attacker && InFlight)
                {
                    nextLane = null;
                    WaitForRound();
                    return;
                }
                Close();
                Status = Text("已停止，请远离演示区", "Stopped. Keep clear of lane", "Стоп. Покиньте полосу");
                return;
            }
            if (stopped)
            {
                if (InFlight) return;
                bool? next = nextLane;
                Close();
                if (next.HasValue) Begin(next.Value);
                return;
            }
            if (!ready)
            {
                // VehicleMod installs the real ERA, nets and Drozd on its own
                // update. Do not expose the base chassis to the opposing AI.
                drozd = Defender.GetComponent<Drozd>();
                if (drozd) drozd.DemonstrationInhibited = !ActiveProtection;
                if (!drozd || Time.time - started < 1.5f)
                {
                    if (Time.time - started > 15)
                    {
                        Close();
                        Status = Text("展示车未就绪", "Demo tank unavailable", "Машина не готова");
                    }
                    return;
                }
                Defender.Targetable = true;
                ready = true;
                Attacker.GetComponentInChildren<UnitAI>(true).SetCrewAIEnabled(CrewPosition.Gunner, true);
            }
            if (Time.time < nextStatus) return;
            nextStatus = Time.time + .2f;
            var result = Defender.Neutralized ? Text("展示车失能", "Disabled", "Выведена из строя")
                : Attacker.Neutralized ? Text("射手失能", "Attacker disabled", "Стрелок выбыл")
                : Shots == 0 ? (attackerSensor.HasTarget ? Text("AI 已发现", "AI spotted", "Цель найдена") : Text("AI 搜索中", "AI scanning", "Поиск цели"))
                : Text($"AI 发射 {Shots}", $"AI shots {Shots}", $"Выстрелы {Shots}");
            Status = Direction() + " · " + result + " · " + (ActiveProtection
                ? Text("拦截 ", "Intercepts ", "Перехваты ") + drozd.Intercepts
                : Text("命中 ", "Hits ", "Попадания ") + Hits);
        }

        void WaitForRound()
        {
            // Let an actual round finish against its original vehicle, even
            // if the user requests the other lane in the middle of a flight.
            stopped = true;
            Status = Text("等待在途弹结束", "Waiting for round", "Снаряд в полёте");
        }

        internal void StopDemo()
        {
            nextLane = null;
            if (Running && InFlight && !AarController.InAar) WaitForRound();
            else Close();
        }

        void Close()
        {
            if (Running && !AarController.InAar && Shots == 0 && !struck &&
                Attacker && Defender && !Attacker.Neutralized && !Defender.Neutralized &&
                !Attacker.Damaged && !Defender.Damaged && (!drozd || drozd.Intercepts == 0))
            {
                CurrentLane.ParkedTank = Defender;
                CurrentLane.ParkedCrew = Attacker;
            }
            Running = ready = stopped = false;
            nextLane = null;
            Status = "";
            if (Defender) Defender.Struck -= OnStrike;
            if (Attacker) Attacker.Struck -= OnAttackerStruck;
            if (Attacker && Attacker.WeaponsManager && Attacker.WeaponsManager.Weapons != null)
                foreach (var gun in Attacker.WeaponsManager.Weapons)
                    if (gun?.Weapon) gun.Weapon.Fired -= OnLaunch;
            // AAR snapshots reference these exact objects. Match the native
            // dynamic spawn point's deactivation instead of destroying them.
            if (!AarController.InAar)
            {
                Retire(Attacker);
                if (Defender)
                {
                    Defender.Targetable = false;
                    Retire(Defender);
                }
            }
            if (live == this) live = null;
            Attacker = null;
            Defender = null;
            observer = attackerSensor = null;
            drozd = null;
            outgoing = null;
        }

        void OnDisable()
        {
            if (course == this) course = null;
            if (review)
            {
                review.AarStarting -= StartReview;
                review.AarShotChanged -= ReviewShot;
                review = null;
            }
            Close();
        }

        void OnEnable() { if (player) course = this; }
        void OnDestroy() => passive.Clear();
    }
}
