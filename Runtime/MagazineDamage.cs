using System;
using System.Collections.Generic;
using System.Reflection;
using GHPC;
using GHPC.Crew;
using GHPC.Effects;
using GHPC.Vehicle;
using GHPC.Weaponry;
using GHPC.Weapons;
using HarmonyLib;
using MelonLoader;
using UnityEngine;
using Rack=GHPC.Weapons.AmmoRack;

namespace Kare.Object195
{
    // GHPC ships this base vehicle with the spare racks in the same fire
    // compartment as the crew. Keep the rack, its slots and AAR accounting.
    // Route only its ignition events to the compartment model of this unit.
    internal sealed partial class MainMagazine
    {
        sealed class Section
        {
            internal MainMagazine unit;
            internal Rack rack;
            internal int index;
            internal bool resolving;
        }
        static readonly Dictionary<FlammablesCluster,Section> registered=new Dictionary<FlammablesCluster,Section>();
        static readonly MethodInfo hide=AccessTools.Method(typeof(Rack),"HideAmmoVisualInSlot");
        static readonly FieldInfo from=AccessTools.Field(typeof(LoadoutManager),"_fromRack");
        static readonly FieldInfo neutralize=AccessTools.Field(typeof(Unit),"_neutralizedWhenCannotShoot");

        Vehicle vehicle;
        bool originalNeutralize,watchCrew;
        internal bool CarouselLost {get;private set;}
        internal int ReservesLost {get;private set;}
        internal int BustleLost {get;private set;}

        void RegisterDamage(Vehicle owner)
        {
            vehicle=owner;
            for(int i=0;i<Racks.Length;i++)
            {
                var rack=Racks[i];
                registered.Add(rack.Flammables,new Section{unit=this,rack=rack,index=i});
            }
            // Losing one specialist can still disable that station. Use the
            // actual three crew members to decide when too few remain.
            if(owner.CrewManager && owner.InfoBroker!=null)
            {
                originalNeutralize=(bool)neutralize.GetValue(owner);
                neutralize.SetValue(owner,false);
                owner.InfoBroker.CrewMemberIncapacitated+=OnCasualty;
                watchCrew=true;
            }
        }
        void OnCasualty(CrewPosition pos)
        {
            if(!vehicle||vehicle.Neutralized||AarController.InAar)return;
            int alive=0,count=0;
            foreach(var crew in vehicle.CrewManager.CrewMembers)
            {
                if(crew==null||crew.Human==null||
                    (crew.Position!=CrewPosition.Driver && crew.Position!=CrewPosition.Gunner && crew.Position!=CrewPosition.Commander))continue;
                count++;
                if(!crew.Human.IsDead && (crew.Brain==null||!crew.Brain.Incapacitated))alive++;
            }
            if(count==3 && alive<2) vehicle.NotifyIncapacitated();
        }

        static bool IsLiveSlot(Rack rack,FlammableItem item)
        {
            if(rack.StoredClips.Count==0)return false;
            foreach(var slot in rack.VisualSlots)
            {
                var v=slot?slot.GetComponentInChildren<AmmoStoredVisual>():null;
                if(!v||v.Hidden)continue;
                if(item.transform.IsChildOf(v.transform)||(v.ChargeVisual&&item.transform.IsChildOf(v.ChargeVisual)))
                    return true;
            }
            return false;
        }
        static bool RouteIgnition(FlammablesCluster __instance,FlammableItem __0)
        {
            if(!registered.TryGetValue(__instance,out var section)||!section.unit||!section.rack||!__0)return true;
            if(section.resolving)return false;
            if(AarController.InAar)return false;
            // Hidden slots can remain registered for the AAR replay. A late
            // callback for a round already fired cannot destroy another round.
            if(!IsLiveSlot(section.rack,__0)){__0.SilentExtinguish(true);return false;}
            if(section.index==0)
            {
                // Native explosion, fire and crew damage still run on the
                // carousel. Flag a mission kill even with no crew casualties.
                var magazine=section.unit;
                if(!magazine.CarouselLost && magazine.vehicle && section.rack.StoredClips.Count>0)
                {
                    magazine.CarouselLost=true;
                    magazine.vehicle.NotifyDestroyed();
                    MelonLogger.Msg("[Object-195] carousel cook-off");
                }
                return true;
            }
            section.resolving=true;
            try {section.unit.DischargeReserve(section,__0);}
            finally {section.resolving=false;}
            return false;
        }

        void DischargeReserve(Section section,FlammableItem item)
        {
            var rack=section.rack;
            int before=rack.StoredClips.Count;
            if(before==0){item.SilentExtinguish(true);return;}
            if(Manager.IsRestocking && from.GetValue(Manager)==(object)rack)Manager.StopRestock();
            // A single six-place bustle or one local rack, never the opposite
            // rack. The normal hide path also updates slot indices and AAR.
            rack.Flammables.Extinguish(true);
            rack.Flammables.RefreshUndetonatedExplosivesStatus();
            foreach(var slot in rack.VisualSlots)
            {
                var v=slot?slot.GetComponentInChildren<AmmoStoredVisual>():null;
                if(v&&!v.Hidden)hide.Invoke(rack,new object[]{slot});
            }
            int lost=before-rack.StoredClips.Count;
            if(lost<=0)return;
            bool bustle=section.index==Racks.Length-1;
            if(bustle)BustleLost+=lost;
            else ReservesLost+=lost;
            MelonLogger.Msg("[Object-195] isolated cook-off rack="+section.index+" lost="+lost+" ready="+Racks[0].StoredClips.Count);
        }
        void ReleaseDamage()
        {
            if(watchCrew && vehicle)
            {
                if(vehicle.InfoBroker!=null)vehicle.InfoBroker.CrewMemberIncapacitated-=OnCasualty;
                neutralize.SetValue(vehicle,originalNeutralize);
            }
            watchCrew=false;
            if(Racks!=null)foreach(var rack in Racks)
            {
                if(ReferenceEquals(rack,null)||rack.Flammables==null)continue;
                if(registered.TryGetValue(rack.Flammables,out var s)&&ReferenceEquals(s.unit,this))
                    registered.Remove(rack.Flammables);
            }
        }
    }
}
