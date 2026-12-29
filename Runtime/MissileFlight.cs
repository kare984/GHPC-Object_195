using System;
using System.Collections.Generic;
using GHPC;
using GHPC.Camera;
using GHPC.PhysicsHelpers;
using GHPC.Player;
using GHPC.Vehicle;
using GHPC.Weapons;
using HarmonyLib;
using MelonLoader;
using UnityEngine;

namespace Kare.Object195
{
    // Only a main-gun Fired event from our station registers a flight. The stock
    // clip, ballistics table, other vehicles and after-action record keep 500.
    internal sealed partial class MissileFlight
    {
        static readonly List<MissileFlight> active = new List<MissileFlight>();
        static readonly AccessTools.FieldRef<LiveRound,MotionState> motion =
            AccessTools.FieldRefAccess<LiveRound,MotionState>("_currentMotionState");
        static readonly AccessTools.FieldRef<LiveRound,float> prior =
            AccessTools.FieldRefAccess<LiveRound,float>("_prevSpeed");
        static readonly AccessTools.FieldRef<LiveRound,bool> detonated =
            AccessTools.FieldRefAccess<LiveRound,bool>("_detonated");
        static readonly AccessTools.FieldRef<LiveRound,bool> ending =
            AccessTools.FieldRefAccess<LiveRound,bool>("_waitingForReport");
        static readonly AccessTools.FieldRef<LiveRound,bool> spent =
            AccessTools.FieldRefAccess<LiveRound,bool>("_jetActive");

        readonly Vehicle owner;
        readonly LiveRound shot;
        readonly int id;
        readonly AmmoType source, profile;
        readonly SosnaFireControl station;
        bool tv, pending, released;
        static MissileFlight viewer;

        internal static bool Any => active.Count!=0;
        internal static bool Owns(CameraSlot slot) => slot && viewer!=null && slot==viewer.slot;
        internal static bool Watching(PlayerInput input) => viewer!=null && input &&
            input.CurrentPlayerUnit==viewer.owner && Owns(CameraSlot.ActiveInstance);

        MissileFlight(Vehicle owner, LiveRound shot, SosnaFireControl station)
        {
            this.owner=owner;
            this.shot=shot;
            this.station=station;
            id=shot.ID;
            source=shot.Info;
            profile=RoundCatalog.FlightCopy(source);
            tv=source.Name==Settings.TvRound && IsLocal();
            if(tv)
            {
                pending=true;
                command=look=shot.transform.forward;
            }
        }
        bool IsLocal()
        {
            var input=PlayerInput.Instance;
            return owner && owner.isActiveAndEnabled && !owner.Neutralized && !owner.Destroyed &&
                input && input.CurrentPlayerUnit==owner && !AarController.InAar && !AarController.ShowXray;
        }
        internal static void Launch(Vehicle owner,LiveRound shot,SosnaFireControl station)
        {
            if(shot.Info==null || shot.Info.Caliber!=152 || !shot.Guided)return;
            try
            {
                var item=new MissileFlight(owner,shot,station);
                active.Add(item);
                shot.Destroyed+=item.Done;
            }
            catch(Exception e){MelonLogger.Warning("[Object-195] missile setup "+e);}
        }

        // Called on the game's round update path, after the native launcher
        // wrote its own goal. Guided motion samples Info.MuzzleVelocity again
        // each tick. Its separate speed display samples the motion state.
        internal static void Prepare(LiveRound round,float dt)
        {
            if(dt<=0 || round.IsSpall || round.Pooled || round.IsDestroyed)return;
            for(int i=0;i<active.Count;i++)
            {
                var item=active[i];
                if(!ReferenceEquals(item.shot,round) || !item.Flying)continue;
                if(AarController.InAar)return;
                round.Info=item.profile;
                float speed=Mathf.SmoothStep(500f,400f,round.TimeTraveled);
                item.profile.MuzzleVelocity=speed;
                prior(round)=round.CurrentSpeed=speed;
                if(item.tv)item.Direct(dt);
                motion(round).velocity=round.transform.forward*speed;
                return;
            }
        }

        bool Flying => shot && shot.ID==id && !shot.IsDestroyed && !shot.Pooled &&
            shot.gameObject.activeInHierarchy && (ReferenceEquals(shot.Info,source) || ReferenceEquals(shot.Info,profile)) &&
            !detonated(shot) && !ending(shot) && !spent(shot) && !shot.DidExplosiveBlast;

        internal static void Track()
        {
            for(int i=active.Count-1;i>=0;i--)
            {
                var item=active[i];
                try
                {
                    if(!item.Flying || AarController.InAar){item.Finish();continue;}
                    if(item.pending)item.Enter();
                    if(viewer==item)item.View();
                }
                catch(Exception e)
                {
                    MelonLogger.Warning("[Object-195] flight view "+e);
                    item.Finish();
                }
            }
        }
        internal static void Leave(Vehicle owner)
        {
            for(int i=active.Count-1;i>=0;i--)
            {
                var flight=active[i];
                if(flight.owner==owner && (flight.pending || flight==viewer))flight.Return();
            }
        }
        void Done(LiveRound round,Vector3 point) => Finish();
        void Finish()
        {
            if(released)return;
            released=true;
            active.Remove(this);
            if(shot)
            {
                shot.Destroyed-=Done;
                if(shot.ID==id && ReferenceEquals(shot.Info,profile))shot.Info=source;
            }
            if(viewer==this)Return();
        }
    }
}
