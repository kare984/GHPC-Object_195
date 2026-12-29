using System;
using System.Collections.Generic;
using GHPC;
using GHPC.Audio;
using GHPC.Vehicle;
using HarmonyLib;
using MelonLoader;
using UnityEngine;
using NWH.VehiclePhysics;

namespace Kare.Object195
{
    // GHPC driver requests, cruise control and the NWH chassis all use metres/sec.
    internal sealed class Powerpack
    {
        internal const float Forward = 75f / 3.6f, Reverse = 15f / 3.6f;
        readonly NwhChassis chassis;
        readonly Transform port;
        readonly Vehicle owner;
        readonly VehicleAudioController sound;
        static readonly System.Reflection.FieldInfo engineObject =
            AccessTools.Field(typeof(VehicleAudioController), "EngineObject");
        GameObject previousEngine;
        Transform plume, oldParent;
        Vector3 previousPosition;
        Quaternion previousRotation;
        bool configured, initial;
        static readonly Dictionary<VehicleController,Powerpack> fleet=new Dictionary<VehicleController,Powerpack>();
        internal static void Install(HarmonyLib.Harmony patch)
        {
            patch.Patch(AccessTools.Method(typeof(CruiseControl),"Update"),
                prefix:new HarmonyMethod(typeof(Powerpack),nameof(Regulate)));
        }
        static bool Regulate(CruiseControl __instance,VehicleController __0)
        {
            if (!__0 || !fleet.TryGetValue(__0,out var pack) || !pack.chassis || !__0.Active ||
                !__0.engine.IsRunning || __instance.deactivateOnVerticalInput) return true;
            float v=__0.ForwardVelocity, target=__instance.targetSpeed;
            bool reverse=target<=-Reverse+.01f, forward=target>=Forward-.01f;
            if (!reverse&&!forward)
            {
                // At standstill the stock tracked input computes throttle from
                // steering. A tiny negative cruise correction reverses both tracks.
                if (Mathf.Abs(target)<.01f&&Mathf.Abs(__0.input.Horizontal)>.04f&&Mathf.Abs(v)<1.25f)
                {
                    __0.input.Vertical=0f;
                    return false;
                }
                return true;
            }
            if(Mathf.Abs(__0.input.Horizontal)>.06f || (forward?v:-v)<(forward?17f:2.4f))return true;
            // Keep native transmissions, power limits, tyre slip and braking.
            // Use a light sustaining throttle instead of waiting for speed to fall.
            float deficit=reverse?Reverse+v:Forward-v;
            float request=reverse?-.0206f-.134f*deficit:.5447f+.58f*deficit;
            __0.input.Vertical=Mathf.Clamp(request,reverse?-.115f:0f,reverse?0f:1f);
            return false;
        }
        float checkAt;

        internal Powerpack(Vehicle vehicle, ExteriorRig art)
        {
            owner=vehicle;
            chassis=vehicle.GetComponentInChildren<NwhChassis>(true);
            sound=vehicle.GetComponentInChildren<VehicleAudioController>(true);
            port=art["emtr_exhaust_01"].joint;
            Tick();
        }

        void Route()
        {
            // Leave the native vehicle parameter and event bank alone. The diesel
            // engine event receives this object's position on every FMOD update.
            if (sound && engineObject != null)
            {
                var current = engineObject.GetValue(sound) as GameObject;
                if (current != port.gameObject)
                {
                    previousEngine = current;
                    engineObject.SetValue(sound,port.gameObject);
                }
            }
            if (plume) return;
            foreach (var ps in owner.GetComponentsInChildren<ParticleSystem>(true))
            {
                if (!ps || ps.name != "Exhaust T72" || ps.GetComponentInParent<Vehicle>(true) != owner) continue;
                plume = ps.transform;
                oldParent = plume.parent;
                previousPosition = plume.localPosition;
                previousRotation = plume.localRotation;
                // Move the whole effect, including the long plume, distortion and
                // linked sub-emitter with their authored relative offsets intact.
                plume.SetParent(port,false);
                plume.localPosition=Vector3.zero;
                plume.localRotation=Quaternion.LookRotation(Vector3.forward,Vector3.down);
                ps.Clear(true);
                break;
            }
        }

        internal void Tick()
        {
            if (initial && Time.unscaledTime < checkAt) return;
            initial=true;
            checkAt=Time.unscaledTime + (configured && plume ? 2f : .25f);
            Route();
            if (!chassis || !chassis.VehicleController) return;
            var vc=chassis.VehicleController;
            var tr=vc.transmission;
            if (tr==null || vc.engine==null || vc.AvgWheelRadius < .05f || tr.gearMultiplier<=0f) return;
            if (configured && tr.ForwardGearCount==6 && tr.ReverseGearCount==2 &&
                Mathf.Abs(tr.GetGearRatio(-1))>Mathf.Abs(tr.GetGearRatio(-2))) return;
            if (!configured)
            {
                AccessTools.Field(typeof(NwhChassis),"_maxForwardSpeed").SetValue(chassis,Forward);
                AccessTools.Field(typeof(NwhChassis),"_maxReverseSpeed").SetValue(chassis,Reverse);
                var original=AccessTools.Field(typeof(NwhChassis),"_originalEnginePower");
                float old=(float)original.GetValue(chassis);
                float condition=old>0f ? Mathf.Clamp01(vc.engine.maxPower/old) : 1f;
                vc.vehicleRigidbody.drag=.035f;
                vc.drivingAssists.cruiseControl.overspeedBrakeIntensity=.30f;
                fleet[vc]=this;
                const float rated=1500f/1.341f;
                original.SetValue(chassis,rated);
                vc.engine.maxPower=rated*condition;
            }
            float k=vc.AvgWheelRadius*vc.engine.maxRPM*.105f*3.6f/tr.gearMultiplier;
            tr.ForwardGears=new List<float>{k/11f,k/18f,k/28f,k/41f,k/56f,k/76.8f};
            // ReconstructGearList reverses the supplied reverse list in place.
            tr.ReverseGears=new List<float>{-k/8.5f,-k/15.45f};
            tr.reverseThrottleLimit=1f;
            tr.forwardThrottleLimits=new List<float>{.76f,.88f,1,1,1,1};
            tr.Gear=Mathf.Clamp(tr.Gear,-2,6);
            vc.speedLimiter=0; // Cruise control handles a different limit in each direction.
            configured=true;
            MelonLogger.Msg("[Object-195] diesel 1500 hp, 6F/2R, 75/15 km/h, R1/R2="+
                tr.GetGearRatio(-1).ToString("F3")+"/"+tr.GetGearRatio(-2).ToString("F3")+
                " F6="+tr.GetGearRatio(6).ToString("F3")+" exhaust="+(plume!=null)+" sound="+(sound!=null));
        }
        internal void Release()
        {
            if(chassis&&chassis.VehicleController)fleet.Remove(chassis.VehicleController);
            if (plume && oldParent)
            {
                plume.SetParent(oldParent,false);
                plume.localPosition=previousPosition;
                plume.localRotation=previousRotation;
            }
            if (sound && port && engineObject!=null && (engineObject.GetValue(sound) as GameObject)==port.gameObject)
                engineObject.SetValue(sound,previousEngine);
        }
    }
}
