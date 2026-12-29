using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using GHPC.Vehicle;
using MelonLoader;

namespace Kare.Object195
{
    // Retain the six original game identities, damage materials and membership
    // of their raycast groups. The game detaches those groups from the vehicle
    // at spawn, so bind through the same per-vehicle discovery as NativeHitMask.
    internal sealed class FuelBinding
    {
        sealed class Saved
        {
            internal MeshCollider collider;
            internal MeshFilter filter;
            internal Mesh original,originalDisplay,shape;
            internal Transform parent;
            internal Vector3 position,scale,seat;
            internal Quaternion rotation;
            internal void Update(Transform frame)
            {
                if(!collider||!shape||!frame)return;
                var t=collider.transform;
                // Stay under the template's (potentially detached) group. Its
                // update and broadphase lifecycle must continue to work.
                if(t.parent!=parent)return;
                var s=parent.lossyScale;var f=frame.lossyScale;
                if(Mathf.Abs(s.x*s.y*s.z)<1e-6f)return;
                var local=new Vector3(f.x/s.x,f.y/s.y,f.z/s.z);
                if((local-t.localScale).sqrMagnitude>1e-12f)t.localScale=local;
                t.SetPositionAndRotation(frame.TransformPoint(seat),frame.rotation);
                if(collider.sharedMesh!=shape)collider.sharedMesh=shape;
                if(filter&&filter.sharedMesh!=shape)filter.sharedMesh=shape;
            }
            internal void Restore()
            {
                if(!collider)return;
                var t=collider.transform;
                if(t.parent==parent)
                {
                    t.localPosition=position;t.localRotation=rotation;t.localScale=scale;
                }
                if(collider.sharedMesh==shape)collider.sharedMesh=original;
                if(filter&&filter.sharedMesh==shape)filter.sharedMesh=originalDisplay;
            }
        }
        readonly Dictionary<Collider,Saved> zones=new Dictionary<Collider,Saved>();
        readonly Transform frame;
        readonly CompositeView data;
        readonly Vehicle owner;
        internal FuelBinding(Vehicle vehicle,CompositeView view)
        {
            owner=vehicle;frame=view.Frame("root");data=view;
        }
        internal bool Owns(Collider c)=>zones.ContainsKey(c);
        internal bool TryBind(Collider c)
        {
            if(!(c is MeshCollider mc)||!mc||mc.convex||!owner||!frame)return false;
            if(zones.ContainsKey(c))return true;
            Transform t=mc.transform;
            if(!t.parent||t.childCount!=0)return false;
            bool external=t.name=="Sponson Fuel Tank"&&t.parent.name=="ARMOR";
            if(!external&&t.parent.name!="AAR")return false;
            string id;
            switch(t.name){
                case "Rear Fuel tank": id="r";break;
                case "Fuel tank ammo storage": id="l";break;
                case "Sponson Fuel Tank": id="exterior_r_01";break;
                case "Fuel tank front": id="exterior_r_02";break;
                case "Fuel tank front.001": id="exterior_r_03";break;
                case "Fuel tanks": id="exterior_r_04";break;
                default:return false;
            }
            string key="fuel_tank_"+id+"_xray";
            var mesh=data.Query[key];
            if(!mesh||!mc.GetComponent<GHPC.UniformArmor>())return false;
            var unit=t.GetComponentInParent<Vehicle>(true);
            if(unit&&unit!=owner)return false;
            var mf=t.GetComponent<MeshFilter>();
            var record=new Saved{collider=mc,original=mc.sharedMesh,shape=mesh,seat=data.InteriorArt[key].transform.localPosition,
                filter=mf,originalDisplay=mf?mf.sharedMesh:null,parent=t.parent,
                position=t.localPosition,rotation=t.localRotation,scale=t.localScale};
            zones.Add(mc,record);
            record.Update(frame);
            if(zones.Count==6)MelonLogger.Msg("[Object-195] fuel mapped shapes=6 nativeZones=6");
            return true;
        }
        internal void Step()
        {
            foreach(var saved in zones.Values)saved.Update(frame);
        }
        internal void Release()
        {
            foreach(var saved in zones.Values)saved.Restore();
            zones.Clear();
        }
    }
}
