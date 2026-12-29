using System;
using System.Collections.Generic;
using UnityEngine;
using GHPC.Effects;
using GHPC.Vehicle;
using GHPC.Equipment;
using GHPC.Equipment.Lamps;
using MelonLoader;
using HarmonyLib;

namespace Kare.Object195
{
    // No extra spotlights. The stock switch, night-vision filter and vehicle electrical
    // system still own all eight sources. Each lens has an instance emission override.
    internal sealed class ConvoyLights
    {
        static readonly System.Reflection.FieldInfo SourceLights=AccessTools.Field(typeof(LightBandExclusiveItem),"_lights");
        static readonly int Emission=Shader.PropertyToID("_EmissionColor");
        static readonly Color[] lit={
            new Color(.015f,.76f,.18f), new Color(.015f,.76f,.18f),
            new Color(.87f,.37f,.012f),new Color(.87f,.37f,.012f),
            new Color(1.03f,.033f,.01f),new Color(1.03f,.033f,.01f),
            new Color(.96f,.022f,.014f),new Color(1.18f,.67f,.23f)
        };
        readonly Vehicle vehicle;
        readonly Lens[] lamps=new Lens[8];
        readonly MaterialPropertyBlock state=new MaterialPropertyBlock();
        float retry;
        bool complete;
        sealed class Lens
        {
            readonly Transform frame;
            readonly Renderer surface;
            readonly int slot;
            readonly Vector3 local;
            readonly Color tint;
            LightBandExclusiveItem circuit;
            Light light;
            int oldMask;
            Vector3 oldPosition;
            int previous=-1;
            internal bool Bound=>light && circuit;
            internal Lens(ExteriorRig rig,string part,string key,int i,Vector3 mount,Vector3 forward)
            {
                var mesh=rig.Mesh(part);
                surface=mesh.GetComponent<Renderer>();
                var joint=rig[i<6?"root":"bone_turret"];
                frame=joint.joint;
                local=Quaternion.Inverse(joint.basis)*(mount+forward*(i==7?.033f:.023f)-joint.pivot);
                slot=Array.FindIndex(surface.sharedMaterials,m=>m && m.name=="Object-195 glass_GST_"+key);
                if(slot<0)throw new InvalidOperationException("GST lens missing "+part+" "+key);
                tint=lit[i];
            }
            internal void Bind(LightBandExclusiveItem owner,Light source)
            {
                if(Bound)return;
                circuit=owner;light=source;
                oldPosition=light.transform.localPosition;
                oldMask=light.cullingMask;
                previous=-1;
            }
            internal void Step(bool hidden,MaterialPropertyBlock block)
            {
                if(!Bound || !frame || !surface)return;
                bool on=!hidden && circuit.isActiveAndEnabled && circuit.SwitchedOn && light.isActiveAndEnabled;
                if(on){
                    var target=frame.TransformPoint(local);
                    if((light.transform.position-target).sqrMagnitude>1e-9f)light.transform.position=target;
                }
                int mode=hidden?2:(on?1:0);
                if(mode==previous)return;
                previous=mode;
                light.cullingMask=hidden?0:oldMask;
                if(hidden)surface.SetPropertyBlock(null,slot);
                else {
                    block.Clear();block.SetColor(Emission,on?tint:Color.black);
                    surface.SetPropertyBlock(block,slot);
                }
            }
            internal void Restore()
            {
                if(light){light.transform.localPosition=oldPosition;light.cullingMask=oldMask;}
                if(surface)surface.SetPropertyBlock(null,slot);
                previous=-1;
            }
        }
        internal ConvoyLights(Vehicle owner,ExteriorRig rig)
        {
            vehicle=owner;
            void Fit(int i,string part,string key,float x,float y,float z,Vector3 normal)
                =>lamps[i]=new Lens(rig,part,key,i,new Vector3(x,y,z),normal);
            Fit(0,"headlight_l","green_l",-1.7087f,1.585f,3.3477f,Vector3.forward);
            Fit(1,"headlight_r","green_r",1.7215f,1.585f,3.3477f,Vector3.forward);
            Fit(2,"headlight_l","yellow_l",-1.7897f,1.585f,3.2256f,Vector3.left);
            Fit(3,"headlight_r","yellow_r",1.802f,1.585f,3.2256f,Vector3.right);
            Fit(4,"@root","red_l",-1.113f,1.5605f,-4.1953f,Vector3.back);
            Fit(5,"@root","red_r",1.1204f,1.5605f,-4.1953f,Vector3.back);
            Fit(6,"small_upper_pane","rear",-.14626f,3.0741f,-1.324f,Vector3.back);
            Fit(7,"turret_aft_optic","ID",-.15752f,2.9716f,-1.424f,Vector3.back);
            Step(false);
        }
        void Connect()
        {
            foreach(var manager in vehicle.GetComponentsInChildren<EquipmentManager>(true)){
                if(manager.AllLamps==null)continue;
                foreach(var info in manager.AllLamps){
                    if(info?.Lamps==null || (info.Type!=LampType.ConvoyMarker && info.Type!=LampType.ConvoyNumber))continue;
                    foreach(var circuit in info.Lamps){
                        if(!circuit || !(SourceLights?.GetValue(circuit) is Light[] lights))continue;
                        foreach(var light in lights){
                            if(!light || light.GetComponentInParent<Vehicle>(true)!=vehicle)continue;
                            int socket=-1;
                            if(light.name=="numbers glow")socket=7;
                            else if(circuit.name=="turret marker lamps" && light.name=="GST light red")socket=6;
                            else {
                                int side=vehicle.transform.InverseTransformPoint(light.transform.position).x>0?1:0;
                                if(light.name.StartsWith("GST light green",StringComparison.Ordinal))socket=side;
                                if(light.name.StartsWith("GST light yellow",StringComparison.Ordinal))socket=side+2;
                                if(light.name.StartsWith("GST light red",StringComparison.Ordinal))socket=side+4;
                            }
                            if(socket>=0)lamps[socket].Bind(circuit,light);
                        }
                    }
                }
            }
            for(int i=0;i<lamps.Length;i++)if(!lamps[i].Bound)return;
            complete=true;
            MelonLogger.Msg("[Object-195] Convoy lights bound: 6 hull + 2 turret");
        }
        internal void Step(bool hidden)
        {
            if(!complete && Time.unscaledTime>=retry){
                retry=Time.unscaledTime+2f;
                Connect();
            }
            for(int i=0;i<lamps.Length;i++){
                if(!lamps[i].Bound){complete=false;continue;}
                lamps[i].Step(hidden,state);
            }
        }
        internal void Suspend(){foreach(var lamp in lamps)lamp.Restore();}
    }
}
