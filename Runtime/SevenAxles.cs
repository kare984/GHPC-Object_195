using System;
using System.Linq;
using System.Collections.Generic;
using GHPC;
using GHPC.Vehicle;
using HarmonyLib;
using MelonLoader;
using NWH.VehiclePhysics;
using NWH.WheelController3D;
using UnityEngine;
using Object=UnityEngine.Object;

namespace Kare.Object195
{
    // Install the seventh axle before NWH enumerates the wheels or constructs
    // its track arrays. All positions below are exported axle centres in metres.
    internal static class SevenAxles
    {
        static readonly float[] leftZ={2.492971f,1.610840f,.825352f,.024933f,-.806916f,-1.607111f,-2.383652f};
        static readonly float[] rightZ={2.380812f,1.498681f,.713192f,-.087227f,-.919076f,-1.719271f,-2.495812f};

        internal static void Install(HarmonyLib.Harmony patch)
        {
            patch.Patch(AccessTools.Method(typeof(VehicleController),"Initialize"),
                prefix:new HarmonyMethod(typeof(SevenAxles),nameof(BeforeInitialize)));
        }
        static WheelController NewWheel(WheelController template,Transform staging,bool right)
        {
            var t=((Component)template).transform;
            var wc=Object.Instantiate(template,staging,false);
            wc.name=right?"Wheel R7":"Wheel L7";
            var copy=((Component)wc).transform;
            for(int i=copy.childCount-1;i>=0;i--)
            {
                var obj=copy.GetChild(i).gameObject;
                obj.SetActive(false);
                Object.Destroy(obj);
            }
            var visual=new GameObject("Driven node for "+wc.name);
            visual.transform.SetParent(staging,false);
            if(template.Visual)
                visual.transform.SetPositionAndRotation(template.Visual.transform.position,template.Visual.transform.rotation);
            else visual.transform.SetPositionAndRotation(t.position,t.rotation);
            wc.Visual=visual;
            wc.wheel.nonRotating=null;
            wc.wheel.rim=null;
            wc.wheel.rimCollider=null;
            wc.useRimCollider=false;
            wc.enabled=template.enabled;
            return wc;
        }

        static void Place(Transform hull,WheelController wheel,bool right,int index)
        {
            var t=((Component)wheel).transform;
            Vector3 local=hull.InverseTransformPoint(t.position);
            local.x=right?1.458633f:-1.460134f;
            local.z=right?rightZ[index]:leftZ[index];
            Vector3 target=hull.TransformPoint(local);
            if(wheel.Visual && index==0)wheel.Visual.transform.position+=target-t.position;
            t.position=target;
            // Keep the total spring and rebound force of the donor distributed
            // across fourteen contacts; avoid a raised static ride height.
            wheel.spring.maxForce*=6f/7f;
            wheel.damper.maxForce*=6f/7f;
        }
        static void BeforeInitialize(VehicleController __instance)
        {
            if(!__instance||__instance.IsInitialized)return;
            var vehicle=__instance.GetComponent<Vehicle>();
            if(!vehicle||vehicle.UniqueName!=Settings.Name||__instance.axles.Count!=6)return;
            var hull=vehicle.transform;
            var original=__instance.axles.OrderByDescending(a=>hull.InverseTransformPoint(
                ((Component)a.leftWheel.wheelController).transform.position).z).ToArray();
            var first=original[0];
            var parent=((Component)first.leftWheel.wheelController).transform.parent;
            var staging=new GameObject("Object-195 front road wheels");
            staging.SetActive(false);
            staging.transform.SetParent(parent,false);
            try
            {
                var a=new Axle{powerCoefficient=first.powerCoefficient,brakeCoefficient=first.brakeCoefficient,
                    handbrakeCoefficient=first.handbrakeCoefficient,differentialStrength=first.differentialStrength,
                    differentialType=first.differentialType,geometry=JsonUtility.FromJson<Axle.Geometry>(JsonUtility.ToJson(first.geometry))};
                a.leftWheel.wheelController=NewWheel(first.leftWheel.wheelController,staging.transform,false);
                a.rightWheel.wheelController=NewWheel(first.rightWheel.wheelController,staging.transform,true);
                var items=new List<Axle>{a};
                items.AddRange(original);
                for(int i=0;i<items.Count;i++)
                {
                    Place(hull,items[i].leftWheel.wheelController,false,i);
                    Place(hull,items[i].rightWheel.wheelController,true,i);
                }
                __instance.axles=items;
                var chassis=vehicle.GetComponent<NwhChassis>();
                if(chassis)
                {
                    var flags=AccessTools.Field(typeof(NwhChassis),"_axleMeltedFlags");
                    var times=AccessTools.Field(typeof(NwhChassis),"_axleMeltTimes");
                    if(flags?.GetValue(chassis) is bool[] ff && ff.Length==6)
                        flags.SetValue(chassis,new bool[7]);
                    if(times?.GetValue(chassis) is float[] tt && tt.Length==6)
                        times.SetValue(chassis,new[]{(chassis.MinAxleBreakTime+chassis.MaxAxleBreakTime)*.5f}.Concat(tt).ToArray());
                }
                staging.SetActive(true);
                MelonLogger.Msg("[Object-195] 7 physical axles, 14 controllers before NWH track initialization");
            }
            catch(Exception ex)
            {
                if(__instance.axles.Count==6)Object.Destroy(staging);
                MelonLogger.Error("[Object-195] road wheels "+ex);
            }
        }
    }
}
