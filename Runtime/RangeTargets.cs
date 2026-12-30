using System;
using GHPC;
using GHPC.AI;
using GHPC.AI.Interfaces;
using GHPC.Crew;
using GHPC.Mission;
using GHPC.Utility;
using GHPC.Vehicle;
using MelonLoader;
using UnityEngine;

namespace Kare.Object195
{
    internal sealed partial class TrainingCourse
    {
        Vector3 origin;
        Quaternion courseYaw;
        bool mounted, routeSet;
        float routeAt;
        internal const int TotalTargets = 12;
        readonly Vehicle[] targets = new Vehicle[TotalTargets];
        internal Vehicle Near => targets[0];
        internal Vehicle Moving => targets[1];
        internal Vehicle Far => targets[2];
        internal Vehicle Distant => targets[3];
        internal Vehicle PartialTarget => targets[4];
        internal Vehicle HiddenTarget => targets[5];
        internal Vehicle Crossing => targets[6];
        internal Vehicle Runner => targets[7];
        internal Vehicle Slope => targets[8];
        internal Vehicle Wide => targets[9];
        internal Vehicle LongTarget => targets[10];
        internal Vehicle Sheltered => targets[11];

        Vector3 Point(float right, float ahead) =>
            origin + courseYaw * new Vector3(right, 0f, ahead);

        Vector3 Ground(float right, float ahead)
        {
            var p = Point(right, ahead);
            if (!Physics.Raycast(p + Vector3.up * 90f, Vector3.down, out var hit, 180f,
                1 << CodeUtils.LAYER_INDEX_TERRAIN, QueryTriggerInteraction.Ignore))
                throw new InvalidOperationException("Missing terrain in training lane.");
            return hit.point;
        }

        // An unarmed exercise target is a regular game unit. Its own driver
        // follows a loop. No forced velocities, fired rounds or damage calls.
        void Place(int slot, string key, float right, float ahead, float bearing, bool mobile = false)
        {
            var pos = Ground(right, ahead);
            var heading = courseYaw * Quaternion.Euler(0, bearing, 0) * Vector3.forward;
            var vehicle = RangeDefense.Spawn(UnitSpawner.Instance, key, pos, heading, Faction.Green) as Vehicle;
            if (!vehicle) throw new InvalidOperationException("Unknown training unit: " + key);
            vehicle.SetNoPlayerControlAllowed(true);
            vehicle.Targetable = false;
            RangeDefense.SuppressScan(vehicle);
            var ai = vehicle.GetComponentInChildren<UnitAI>(true);
            if (ai)
            {
                ai.Entrenched = !mobile;
                ai.SetCrewAIEnabled(CrewPosition.Gunner, false);
            }
            targets[slot] = vehicle;
        }

        void PlaceTargets()
        {
            mounted = true;
            origin = player.transform.position;
            courseYaw = Quaternion.Euler(0f, player.transform.eulerAngles.y, 0f);
            try
            {
                Place(0, "M2BRADLEY", 1f, 148f, 120f);
                Place(2, "M60A1RISEP", -155f, 734f, 158f);
                Place(1, "M113", 81f, 415f, 90f, true);
                routeAt = Time.time + 1.6f;
                Place(3, "M60A3TTS", 110f, 1210f, 115f);
                // Use the natural crest. The Leopard turret is partly exposed,
                // but the M1 and the M901 are behind separate parts of the ridge.
                Place(4, "LEO2A3", -213f, 2085f, 85f);
                Place(5, "M1", 508f, 2985f, 98f);
                Place(6, "M2BRADLEY", -194f, 630f, 90f, true);
                Place(7, "M60A1AOS", 115f, 970f, 270f, true);
                Place(8, "LEO1A1A4", -563f, 1750f, 124f);
                Place(9, "MARDERA1PLUS", -240f, 1660f, 119f);
                Place(10, "M1IP", 132f, 2690f, 93f);
                Place(11, "M901", 425f, 3040f, 98f);
                MelonLogger.Msg("[Object-195] " + TotalTargets + " training targets in position.");
            }
            catch (Exception e) { MelonLogger.Warning("[Object-195] Extra targets: " + e); }
        }

        void StartRoute()
        {
            routeSet = true;
            Patrol(Moving, 62, 118, 415, 461, false, 6.3f);
            Patrol(Crossing, -216, -102, 630, 674, false, 9.0f);
            Patrol(Runner, 35, 137, 970, 1024, true, 8.0f);
        }

        void Patrol(Vehicle unit, float left, float right, float near, float far, bool reverse, float speed)
        {
            if (!unit || unit.Neutralized) return;
            try
            {
                var ai = unit.GetComponentInChildren<UnitAI>(true);
                if (!ai || !ai.HasDriver) return;
                IWaypoint Lane(float x, float z) => new VectorWaypoint(Ground(reverse ? left + right - x : x, z), speed, 10f, false);
                var route = new[] { Lane(right-19,near), Lane(right,near+12), Lane(right,far-13), Lane(right-21,far),
                    Lane(left+20,far), Lane(left,far-13), Lane(left,near+12), Lane(left+19,near) };
                ai.SetCrewAIEnabled(CrewPosition.Driver, true);
                ai.LoopPatrolPoints = true;
                ai.RedirectUnit(route, 0, false, true);
            }
            catch (Exception e) { MelonLogger.Warning("[Object-195] Target route: " + e); }
        }
    }
}
