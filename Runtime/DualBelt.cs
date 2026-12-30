using System;
using System.Linq;
using GHPC;
using GHPC.Vehicle;
using GHPC.Player;
using GHPC.Camera;
using GHPC.Weapons;
using GHPC.Weaponry;
using HarmonyLib;
using MelonLoader;
using UnityEngine;

namespace Kare.Object195
{
    // Keep both queues, shot notifications, F cycling and FCS in the game.
    // PlayerInput normally ignores number keys when a secondary is selected
    // on a unit with one main LoadoutManager.
    internal sealed class DualBelt:MonoBehaviour
    {
        Vehicle owner;
        WeaponSystem weapon;
        AmmoFeed feed;
        bool fast;
        internal int Rate => fast?550:300;
        internal int Selected => ReferenceEquals(feed.LoadedClipType,feed.ReadyRack.ClipTypes[1])?1:0;
        internal int Remaining(int belt) => CookedOff?0:Mathf.Max(0,feed.GetLoadedClipRemainingByType(feed.ReadyRack.ClipTypes[belt]))+
            (belt==Selected && feed.AmmoTypeInBreech!=null?1:0);
        internal int Shots {get; private set;}
        internal int Lost {get; private set;}
        internal bool CookedOff => Lost>0;
        static readonly AccessTools.FieldRef<AmmoFeed,System.Collections.Generic.Queue<AmmoType>> mainQueue=
            AccessTools.FieldRefAccess<AmmoFeed,System.Collections.Generic.Queue<AmmoType>>("_feedClipMain");
        static readonly AccessTools.FieldRef<AmmoFeed,System.Collections.Generic.Queue<AmmoType>> auxQueue=
            AccessTools.FieldRefAccess<AmmoFeed,System.Collections.Generic.Queue<AmmoType>>("_feedClipAux");
        static readonly AccessTools.FieldRef<AmmoFeed,AmmoType> chamber=
            AccessTools.FieldRefAccess<AmmoFeed,AmmoType>("<AmmoTypeInBreech>k__BackingField");
        internal void CookOff(int index)
        {
            if(!owner || !feed || CookedOff || AarController.InAar || Remaining(index)==0)return;
            Lost=Remaining(0)+Remaining(1);
            mainQueue(feed).Clear();auxQueue(feed).Clear();
            chamber(feed)=null;
            feed.ReadyRack.StoredClips.Clear();
            feed.AutoFeed=false;
            MelonLogger.Msg("[Object-195] 2A42 cook-off belt="+(index+1)+" lost="+Lost+" fired="+Shots);
        }
        static readonly AccessTools.FieldRef<AmmoFeed,float> total=AccessTools.FieldRefAccess<AmmoFeed,float>("_totalCycleTime");
        static readonly AccessTools.FieldRef<WeaponSystem,float> countdown=AccessTools.FieldRefAccess<WeaponSystem,float>("_cycleTimeRemaining");
        static readonly AccessTools.FieldRef<AmmoFeed,float> cycle=AccessTools.FieldRefAccess<AmmoFeed,float>("_roundFeedTime");
        static readonly System.Reflection.FieldInfo duration=AccessTools.Field(typeof(AmmoFeed.ReloadStage),"Duration");
        internal static void Install(HarmonyLib.Harmony h)
        {
            h.Patch(AccessTools.Method(typeof(PlayerInput),nameof(PlayerInput.QueueAmmoIndex)),
                prefix:new HarmonyMethod(typeof(DualBelt),nameof(Queue)));
            h.Patch(AccessTools.Method(typeof(AmmoFeed),nameof(AmmoFeed.AppendRestockClip)),
                prefix:new HarmonyMethod(typeof(DualBelt),nameof(CanReplenish)));
        }
        internal bool IsActiveWeapon => weapon && weapon.FCS && weapon.FCS.CurrentWeaponSystem == weapon;
        internal FireControlSystem SelectedControl => IsActiveWeapon && !CookedOff ? weapon.FCS : null;
        internal bool LostWeapon(WeaponSystem target) => CookedOff && target==weapon;
        static bool CanReplenish(AmmoFeed __instance)
        {
            // Restocking is not a repair to a destroyed ammunition feed.
            var mounted=__instance.GetComponentInParent<DualBelt>();
            return !mounted || !mounted.CookedOff || mounted.feed!=__instance;
        }
        internal void Prepare(Vehicle vehicle)
        {
            owner=vehicle;
            var info=vehicle.WeaponsManager.Weapons.Single(w=>w.Role==WeaponSystemRole.Coaxial);
            weapon=info.Weapon;
            feed=weapon.Feed;
            var rack=feed.ReadyRack;
            if (rack.UseVisibleRounds || feed.RoundCycleStages.Length!=1)
                throw new InvalidOperationException("Unexpected secondary rack or cycle");
            var clips=RoundCatalog.Secondary(info);
            rack.UseFixedAmmoLoad=true;
            rack.ClipCapacity=2;
            rack.ClipTypes=clips;
            rack.StoredClips.Clear();
            rack.StoredClips.AddRange(clips);
            feed.HumanLoaded=false;
            feed.AutoFeed=true;
            feed.DualFeed=true;
            feed.OpenBolt=false;
            feed.AnnounceReloads=false;
            info.ExcludeFromAutoAmmoSelection=true;
            info.ExcludeFromFcsUpdates=false;
            weapon.UsesLoopingEffects=false;
            weapon.RestartEffectsOnly=true;
            // Dedicated emitter. A replacement sound bank or another vehicle's
            // weapon switch must never make this feed reuse the main emitter.
            var node=new GameObject("Object-195 2A42 audio");
            node.transform.SetParent(weapon.MuzzleIdentity,false);
            var effects=node.AddComponent<WeaponAudio>();
            effects.LoopEventPath="";
            effects.SingleShotEventPaths=new[]{"event:/Weapons/autocannon_2a42_single"};
            effects.SingleShotMode=true;
            effects.Transform=weapon.MuzzleIdentity;
            weapon.SoundController=null;
            weapon.WeaponSound=effects;
            // The 2A42 template in this build has no spent-case stage.
            feed.RoundCycleStages[0].EjectedPrefab=null;
            SetRate(false);
            weapon.Fired+=OnShot;
            MelonLogger.Msg("[Object-195] 2A42 belts "+clips[0].Name+" x250 / "+clips[1].Name+" x250, 300/550");
        }
        void SetRate(bool high)
        {
            fast=high;
            float period=60f/Rate;
            var stage=feed.RoundCycleStages[0];
            duration.SetValue(stage,period);
            stage.LiveDuration=period;
            total(feed)=period;
            weapon.SetCycleTime(period);
            weapon.BaseDeviationAngle=fast?.17f:.105f;
            deadline=-1f;
        }
        static bool Queue(PlayerInput __instance,int __0)
        {
            var unit=__instance.CurrentPlayerUnit;
            if(!unit)return true;
            var mounted=unit.GetComponent<DualBelt>();
            var brain=__instance.CurrentPlayerCrewBrain;
            if(!mounted || !mounted.weapon || brain?.WeaponsModule?.ActiveWeapon?.Weapon!=mounted.weapon)return true;
            if(!brain.Suspended && !brain.Incapacitated && !AarController.InAar && !unit.Neutralized && (uint)__0<=1)
                mounted.Select(__0);
            return false;
        }
        internal void Select(int index)
        {
            if((uint)index>1 || index==Selected || Remaining(index)==0)return;
            // Only return a real chambered round. Calling the stock swap on
            // an empty breech would enqueue a null during a burst.
            feed.OpenBolt=feed.AmmoTypeInBreech!=null;
            try {feed.SetNextClipTypeByIndex(index);}
            finally{feed.OpenBolt=false;}
        }
        static bool readMode;
        static Func<bool> externalViewer;
        static bool ModalViewer()
        {
            if(!readMode)
            {
                readMode=true;
                // Optional coexistence with the local CombatOverhaul viewer.
                // Lookup is strictly read-only and bounded to its own assembly.
                try
                {
                    var asm=AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(x=>x.GetName().Name=="GHPCCombatOverhaul");
                    var type=asm?.GetType("A.F",false);
                    if(type!=null && type.GetNestedType("Phase",System.Reflection.BindingFlags.NonPublic)!=null)
                    {
                        var method=type.GetMethod("A",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.Public,null,Type.EmptyTypes,null);
                        if(method?.ReturnType==typeof(bool))externalViewer=(Func<bool>)Delegate.CreateDelegate(typeof(Func<bool>),method);
                    }
                }
                catch(Exception){externalViewer=null;}
            }
            if(externalViewer==null)return false;
            try{return externalViewer();}
            catch(Exception){externalViewer=null;return false;}
        }
        internal bool Toggle(PlayerInput input)
        {
            if(!input || !owner || CookedOff || owner.Neutralized || !weapon || input.CurrentPlayerUnit!=owner ||
                input.CurrentPlayerWeapon?.Weapon!=weapon || input.CurrentPlayerCrewBrain==null ||
                input.CurrentPlayerCrewBrain.Suspended || input.CurrentPlayerCrewBrain.Incapacitated ||
                !input.AllowPlayerStrictLiveInput || input.BlockKeyboardInput || input.SuspendCameraInputs ||
                input.IsMapActive || Time.timeScale<=0 || AarController.InAar || AarController.ShowXray ||
                (input.MenuController && input.MenuController.HasActiveMenu))return false;
            var follow=CameraManager.Instance?.CameraFollow;
            if(!follow || follow.IsInFreeFlyMode || follow.UsingBinoculars || ModalViewer())return false;
            SetRate(!fast);
            input.Alert?.AddAlertMessage("2A42   "+Rate+" RPM",1.2f);
            return true;
        }
        void Update()
        {
            if(!Application.isFocused || !weapon || PlayerInput.Instance?.CurrentPlayerUnit!=owner)return;
            var key=Settings.RateKey;
            if(key!=KeyCode.None && Input.GetKeyDown(key))Toggle(PlayerInput.Instance);
        }
        internal SpentCases Cases {get;private set;}
        internal void Bind(ExteriorRig rig)
        {
            Cases?.Release();
            Cases=new SpentCases(owner,rig);
        }
        float deadline=-1f;
        void OnShot(AmmoType ammo,LiveRound fired)
        {
            Shots++;
            Cases?.Eject();
            // Carry only the previous frame's rounding error. A pause or a tap
            // starts a fresh cadence and never schedules an extra shot.
            float now=Time.time;
            float lag=now-deadline;
            float fraction=lag>0 && lag<Mathf.Min(.065f,2.25f*Time.deltaTime)?lag:0;
            if(fraction>0)
            {
                countdown(weapon)=Mathf.Max(.025f,60f/Rate-fraction);
                if(feed.Cycling)cycle(feed)=fraction;
            }
            deadline=now+60f/Rate-fraction;
        }
        void OnDestroy()
        {
            Cases?.Release();
            if(weapon)weapon.Fired-=OnShot;
        }
    }
}
