using System;
using GHPC;
using GHPC.Camera;
using GHPC.Equipment.Optics;
using GHPC.PhysicsHelpers;
using GHPC.Player;
using GHPC.Utility;
using GHPC.Vehicle;
using GHPC.Weapons;
using HarmonyLib;
using MelonLoader;
using UnityEngine;

namespace Kare.Object195
{
    internal sealed partial class MissileFlight
    {
        // The viewer borrows the game's camera and thermal pass. Never parent
        // either to a pooled LiveRound. No extra render target or polling on AI.
        CameraSlot slot, previous;
        bool returnCommander, returnThermal, returnControl;
        SosnaScopeCanvas panel;
        Vector3 look, destination, hitOffset;
        Vehicle target;
        bool committed;
        float failedUntil, nextVisibility;
        const float Horizon=6000f;

        void Enter()
        {
            pending=false;
            var cm=CameraManager.Instance;
            if(!IsLocal() || !cm || !cm.CameraFollow || cm.CameraFollow.IsInFreeFlyMode ||
                !CameraManager.MainCam || PlayerInput.Instance.IsMapActive)
            {
                tv=false;
                return;
            }
            viewer?.Return();
            viewer=this;
            returnCommander=station && station.UsingCommander;
            if(returnCommander)
            {
                returnThermal=CameraSlot.ActiveInstance && CameraSlot.ActiveInstance.VisionType==NightVisionType.Thermal;
                returnControl=station.HasControl;
                station.SuspendForTv();
            }
            previous=CameraSlot.ActiveInstance;
            var box=new GameObject(Settings.TvRound+" viewer");
            box.SetActive(false);
            slot=box.AddComponent<CameraSlot>();
            slot.ZeroScaleItems=Array.Empty<Transform>();
            slot.ExclusiveItems=Array.Empty<GameObject>();
            slot.ExclusiveWeapons=Array.Empty<WeaponSystem>();
            slot.OtherFovs=new[]{9f};
            slot.DefaultFov=18f;
            slot.AllowFreeZoom=false;
            slot.AllowFreeLook=false;
            slot.DirectAttachOnly=true;
            slot.SpriteType=CameraSpriteManager.SpriteType.DefaultScope;
            slot.VisionType=NightVisionType.Thermal;
            slot.OverrideFLIRResolution=true;
            slot.FLIRWidth=1280;
            slot.FLIRHeight=720;
            slot.FLIRFilterMode=FilterMode.Bilinear;
            slot.CanToggleFlirPolarity=true;
            panel=new SosnaScopeCanvas();
            Place();
            box.SetActive(true);
            cm.TempAttachToSlot(slot);
            if(CameraSlot.ActiveInstance!=slot){Return();return;}
            slot.ForceUpdateFov();
            var controls=PlayerInput.Instance.CurrentPlayerCrewBrain?.WeaponsModule;
            if(controls!=null)
            {
                controls.SetPalmSwitches(false);
                if(controls.ActiveWeapon!=null)controls.StopFiring(controls.ActiveWeapon.Role);
            }
        }
        void Place()
        {
            slot.transform.SetPositionAndRotation(shot.transform.position+shot.transform.forward*.10f,
                Quaternion.LookRotation(look,Vector3.up));
        }

        void Return()
        {
            pending=false;
            if(!committed && !released && tv && Flying)
            {
                // Another view can replace this slot before LateUpdate. The
                // bearing must come from the last TV frame in that case.
                if(viewer==this && slot && !target && !AarController.InAar)
                    RememberPoint();
                else if(!target)
                    destination=shot.transform.position+look*Horizon;
                committed=true;
            }
            if(viewer!=this)return;
            viewer=null;
            panel?.Hide();
            var cm=CameraManager.Instance;
            try
            {
                if(slot && CameraSlot.ActiveInstance==slot && cm && cm.isActiveAndEnabled)
                {
                    if(previous && previous.IsAvailable &&
                        PlayerInput.Instance && PlayerInput.Instance.CurrentPlayerUnit==owner)
                        cm.TempAttachToSlot(previous);
                    else cm.ForceDetachCamera(0f);
                    if(returnCommander && station && IsLocal())station.ResumeFromTv(returnThermal,returnControl);
                    if(IsLocal() && station)station.WaitForTvTrigger();
                }
            }
            catch(Exception ex){MelonLogger.Warning("[Object-195] return from TV "+ex.Message);}
            finally
            {
                if(slot)
                {
                    var main=CameraManager.MainCam;
                    if(main && main.transform.parent==slot.transform)main.transform.SetParent(null,true);
                    UnityEngine.Object.Destroy(slot.gameObject);
                }
                panel=null;
                slot=previous=null;
            }
        }

        void Direct(float dt)
        {
            if(target)
            {
                if(!target.gameObject.activeInHierarchy || target.Destroyed || target.Neutralized ||
                    target.Allegiance==Faction.Neutral || (owner && target.Allegiance==owner.Allegiance))Drop();
                else
                {
                    var point=target.transform.TransformPoint(hitOffset);
                    var delta=point-shot.transform.position;
                    // Never continue following a hidden unit through game scenery.
                    if(Time.time>=nextVisibility && delta.sqrMagnitude>4f)
                    {
                        nextVisibility=Time.time+.075f;
                        if(Cast(shot.transform.position,delta.normalized,delta.magnitude+.25f,out var hit)
                            && hit.distance+.15f<delta.magnitude && SosnaTargetBox.ResolveOwner(hit.collider)!=target)Drop();
                    }
                    if(target)
                    {
                        destination=point;
                        if(delta.sqrMagnitude>.01f)
                        {
                            // A passed target must not swing the view behind us.
                            var tracking=delta.normalized;
                            if(Vector3.Dot(tracking,shot.transform.forward)<LockLimit)Drop();
                        }
                    }
                }
            }
            Steer(dt);
        }

        bool Cast(Vector3 origin,Vector3 direction,float distance,out RaycastHit hit)
        {
            var ray=new Ray(origin,direction);
            // GHPC can return distant terrain before a vehicle's ordinary
            // collider. Keep the nearest visible surface across both passes.
            var mask=ConstantsAndInfoManager.Instance.LaserRangefinderLayerMask;
            bool found=RaycastColliderUtils.Raycast(ray,out hit,distance,mask);
            int visible=Physics.DefaultRaycastLayers & ~RaycastColliderUtils.GROUP_LAYER_MASK;
            if(Physics.Raycast(ray,out var physical,found?hit.distance:distance,visible,QueryTriggerInteraction.Ignore))
            {
                hit=physical;
                return true;
            }
            return found;
        }
        void RememberPoint()
        {
            var start=slot.transform.position;
            destination=Cast(start,look,Horizon,out var hit)?hit.point:start+look*Horizon;
        }

        void Drop()
        {
            target=null;
            failedUntil=Time.unscaledTime+1.1f;
        }
        void ToggleLock()
        {
            if(target){target=null;failedUntil=0f;return;}
            var origin=slot.transform.position;
            // Centre first, then the eight neighbours inside the on-screen gate.
            for(int n=0;n<9;n++)
            {
                int sample=n==0?4:n<=4?n-1:n;
                float step=Mathf.Tan(slot.CurrentFov*.5f*Mathf.Deg2Rad)*.024f;
                var ray=slot.transform.TransformDirection(new Vector3((sample%3-1)*step,(sample/3-1)*step,1)).normalized;
                if(!Cast(origin,ray,Horizon,out var hit))continue;
                var unit=SosnaTargetBox.ResolveOwner(hit.collider);
                if(!unit || unit==owner || unit.Allegiance==Faction.Neutral || unit.Allegiance==owner.Allegiance ||
                    unit.Neutralized || unit.Destroyed)continue;
                target=unit;
                hitOffset=unit.transform.InverseTransformPoint(hit.point);
                destination=hit.point;
                nextVisibility=Time.time+.075f;
                failedUntil=0;
                return;
            }
            Drop();
        }

        static bool ReadInput(PlayerInput input) => Application.isFocused && input.AllowPlayerStrictLiveInput &&
            !input.BlockKeyboardInput && !input.SuspendCameraInputs && !input.IsMapActive &&
            !(input.MenuController && input.MenuController.HasActiveMenu);
        static bool Pressed(KeyCode key) => Input.GetKeyDown(key);
        static Vector2 Stick()
        {
            var d=new Vector2(InputUtil.ViewX,InputUtil.InvertYAxis ? -InputUtil.ViewY : InputUtil.ViewY);
            if(InputUtil.IsJoystick)
            {
                if(d.sqrMagnitude<.01f)return Vector2.zero;
                return d*(55f*Time.deltaTime);
            }
            return d*.14f;
        }
        void View()
        {
            var input=PlayerInput.Instance;
            var cm=CameraManager.Instance;
            if(!IsLocal() || !slot || !Watching(input) || !cm || !cm.CameraFollow ||
                cm.CameraFollow.IsInFreeFlyMode || input.IsMapActive || cm.CameraFollow.UsingBinoculars)
            {
                Return();
                return;
            }
            if(Time.timeScale>0f && ReadInput(input))
            {
                Pan(target ? Vector2.zero : Stick(),Time.deltaTime);
                Place();
                if(Pressed(KeyCode.X))ToggleLock();
                if(Pressed(KeyCode.Backspace)){Return();return;}
            }
            else Place();
            if(SosnaScopeCanvas.CanShow(input))
            {
                panel.Begin();
                SosnaHud.TvDisplay(target,Time.unscaledTime<failedUntil,slot.CurrentFov,
                    slot.transform.InverseTransformDirection(shot.transform.forward));
                panel.End(slot.transform);
            }
            else panel.Hide();
        }
    }

    internal sealed partial class SosnaFireControl
    {
        internal void SuspendForTv(){if(commanderEnabled)CommanderCommand(true);}
        internal void ResumeFromTv(bool thermal,bool control)
        {
            if(!commanderEnabled && WindowReady)CommanderCommand(true);
            if(!commanderEnabled)return;
            if(thermal && intensifier && intensifier.IsAvailable)CameraManager.Instance.TempAttachToSlot(intensifier);
            if(control && !takeoverRequested)CommanderCommand(false);
        }
        internal void WaitForTvTrigger() => waitForRelease=InputUtil.MainPlayer.GetButton("Fire");
    }
}
