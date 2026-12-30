using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using GHPC;
using GHPC.Camera;
using GHPC.Player;
using GHPC.Equipment.Optics;
using GHPC.AI;
using GHPC.AI.Targeting;
using GHPC.PhysicsHelpers;
using GHPC.Utility;
using GHPC.Vehicle;
using GHPC.Weapons;
using HarmonyLib;
using UnityEngine;

namespace Kare.Object195
{
    // An independent game LWR. The APS radar does not supply laser detections.
    internal sealed class LaserWarning : MonoBehaviour
    {
        internal sealed class Pulse
        {
            internal int Source;
            internal Vector3 Position;
            internal float Time;
        }

        readonly List<Pulse> pulses = new List<Pulse>();
        internal Vehicle Owner;
        AudioSource sound;
        AudioClip tone;
        float nextSound,nextCleanup;
        internal static void Arm(Vehicle v)
        {
            if (v != null && v.GetComponent<LaserWarning>() == null)
                v.gameObject.AddComponent<LaserWarning>().Owner = v;
        }

        internal static int Sector(Vector3 direction, Transform hull)
        {
            var v = hull.InverseTransformDirection(direction);
            return Mathf.RoundToInt(Mathf.Repeat(Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg, 360) / 45f) % 8;
        }

        internal void Receive(int source, Vector3 position, float time)
        {
            pulses.RemoveAll(p => time - p.Time > 4f);
            var pulse = pulses.FirstOrDefault(p => p.Source == source);
            if (pulse == null)
            {
                pulse = new Pulse
                {
                    Source = source
                };
                pulses.Add(pulse);
            }

            pulse.Position = position;
            pulse.Time = time;
        }

        internal int ActiveMask(float time)
        {
            pulses.RemoveAll(p => time - p.Time > 4f);
            int mask = 0;
            foreach (var p in pulses)
                mask |= 1 << Sector(p.Position - transform.position, Owner != null ? Owner.RootTransform : transform);
            return mask;
        }

        internal int SourceCount(float time)
        {
            ActiveMask(time);
            return pulses.Count;
        }

        internal bool Read(out float bearing)
        {
            bearing=0;
            if(!Settings.LaserWarning || !Owner || Owner.Neutralized)return false;
            float last=Time.time-4f;
            Pulse latest=null;
            foreach(var item in pulses)if(item.Time>=last){last=item.Time;latest=item;}
            if(latest==null)return false;
            // Report the most recent source on the map-fixed instrument card.
            // Keep the receiver's eight hull sectors independent of the readout.
            var hull=Owner.RootTransform;
            var d=latest.Position-(hull?hull.position:Owner.transform.position);
            if(d.x*d.x+d.z*d.z<.0001f)return false;
            bearing=SosnaHud.MapHeading(d);
            return true;
        }
        bool PlayerOwns()
        {
            return Owner != null && GHPC.Player.PlayerInput.Instance != null && GHPC.Player.PlayerInput.Instance.CurrentPlayerUnit == Owner;
        }

        void Update()
        {
            if (!PlayerOwns() || Owner.Neutralized || AarController.InAar || Time.timeScale <= 0 || !Settings.LaserWarning)
            {
                if (sound != null)
                    sound.Stop();
                return;
            }

            if(nextCleanup<Time.time){nextCleanup=Time.time+4f;pulses.RemoveAll(p=>Time.time-p.Time>4f);}
            if(pulses.Count==0 || Time.time<nextSound)return;
            int mask = ActiveMask(Time.time);
            if (mask == 0 || Time.time < nextSound)
                return;
            if (sound == null)
            {
                sound = gameObject.AddComponent<AudioSource>();
                sound.playOnAwake = false;
                sound.spatialBlend = 0;
                sound.volume = .28f;
                const int rate = 22050;
                var data = new float[rate / 7];
                for (int i = 0; i < data.Length; i++)
                {
                    float t = i / (float)rate;
                    float envelope = Mathf.Min(1, t / .008f) * Mathf.Min(1, (data.Length - i) / (rate * .015f));
                    data[i] = Mathf.Sin(t * 2 * Mathf.PI * 1050) * envelope * .4f;
                }

                tone = AudioClip.Create("Object-195 LWR pulse", data.Length, 1, rate, false);
                tone.SetData(data, 0);
            }

            sound.PlayOneShot(tone);
            nextSound = Time.time + (pulses.Count > 1 ? .32f : .85f);
        }

        void OnDisable()
        {
            pulses.Clear();
            if (sound != null)
                sound.Stop();
        }

        void OnDestroy()
        {
            if (tone != null)
                Destroy(tone);
        }

    }

    internal static class LaserEvents
    {
        static readonly FieldInfo Destroyed = AccessTools.Field(typeof(FireControlSystem), "_laserDestroyed");
        static readonly Dictionary<GunnerAI, float> aiDue = new Dictionary<GunnerAI, float>();
        internal static bool Available(FireControlSystem fcs)
        {
            return fcs != null && fcs.MaxLaserRange > 0 && fcs.LaserOrigin != null && Destroyed != null && !Equals(Destroyed.GetValue(fcs), true);
        }

        internal static bool Unobscured(float targetDistance, float smokeDistance)
        {
            return smokeDistance < 0 || targetDistance <= smokeDistance;
        }

        internal static void Deliver(FireControlSystem fcs, Ray ray)
        {
            if (!Drozd.Any || !Available(fcs) || AarController.InAar || Time.timeScale <= 0 || ConstantsAndInfoManager.Instance == null || !Settings.LaserWarning)
                return;
            if (!SosnaRangefinder.Cast(ray, out var hit, fcs.MaxLaserRange, ConstantsAndInfoManager.Instance.LaserRangefinderLayerMask, fcs))
                return;
            float smoke = -1;
            if (Physics.Raycast(ray, out var obscurer, fcs.MaxLaserRange, 1 << CodeUtils.LAYER_INDEX_VISIBILITYONLY) && obscurer.collider.CompareTag("Smoke"))
                smoke = obscurer.distance;
            if (!Unobscured(hit.distance, smoke))
                return;
            var target = CodeUtils.GetParentUnitFollowAware(hit.collider.transform);
            if(!target && GameHitBinding.Owns(hit.collider))target=SosnaTargetBox.ResolveOwner(hit.collider);
            var source = CodeUtils.GetParentUnitFollowAware(fcs.transform);
            if (target == null || target == source || target.Neutralized)
                return;
            var receiver = target.GetComponent<LaserWarning>();
            if (receiver != null)
                receiver.Receive(fcs.GetInstanceID(), ray.origin, Time.time);
        }

        [HarmonyPatch(typeof(FireControlSystem), "DoLase")]
        internal static class ActualPulse
        {
            // Native DoLase updates aim before its LaserFired event. Neither ranges nor aim are changed here.
            static void Postfix(FireControlSystem __instance)
            {
                if (Available(__instance))
                    Deliver(__instance, new Ray(__instance.LaserOrigin.position, __instance.LaserOrigin.forward));
            }
        }

        [HarmonyPatch(typeof(GunnerAI), "RunTask")]
        internal static class AiMeasurement
        {
            static void Postfix(GunnerAI __instance, AIVehicleBase.VehicleAITasks task)
            {
                // GHPC's AI LASE task computes ranges directly and never calls DoLase.
                // Emit only while that real task is running, aimed, laser-equipped and unobscured.
                if (!Drozd.Any || !Settings.LaserWarning || task != AIVehicleBase.VehicleAITasks.LASE || !__instance.isActiveAndEnabled || AarController.InAar || Time.timeScale <= 0)
                    return;
                var ai = __instance.GetComponent<UnitAI>();
                if (ai == null || ai.Unit == null || ai.Unit.Neutralized || ai.RangefinderType != AimTimeCalculator.RangeFinderType.Laser || ai.Target == null || !ai.IsAimingAtTarget)
                    return;
                if (GHPC.Player.PlayerInput.Instance != null && GHPC.Player.PlayerInput.Instance.CurrentPlayerUnit == ai.Unit)
                    return;
                if (aiDue.TryGetValue(__instance, out var due) && Time.time < due)
                    return;
                if (aiDue.Count > 256)
                {
                    foreach (var dead in aiDue.Keys.Where(k => k == null).ToArray())
                        aiDue.Remove(dead);
                }

                var info = ai.UCI?.GunnerBrain?.WeaponsModule?.ActiveWeapon;
                var fcs = info != null ? info.Weapon?.FCS : null;
                var target = ai.Target.Owner;
                var receiver = target != null ? target.GetComponent<LaserWarning>() : null;
                if (receiver == null || !Available(fcs))
                    return;
                var point = target.Center != null ? target.Center.position : target.transform.position;
                var direction = point - fcs.LaserOrigin.position;
                if (direction.sqrMagnitude < 1)
                    return;
                aiDue[__instance] = Time.time + 3.5f;
                Deliver(fcs, new Ray(fcs.LaserOrigin.position, direction.normalized));
            }
        }
    }
}
