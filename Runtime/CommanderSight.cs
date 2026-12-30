using System;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using GHPC;
using GHPC.Camera;
using GHPC.Vehicle;
using GHPC.Player;
using GHPC.Equipment.Optics;
using UnityEngine;
using UnityEngine.Rendering.PostProcessing;

namespace Kare.Object195
{
    internal sealed partial class SosnaFireControl
    {
        static readonly PropertyInfo ZoomIndex = typeof(CameraSlot).GetProperty(nameof(CameraSlot.FovIndex));
        static readonly MethodInfo RestoreOrbit = typeof(CameraManager).GetMethod("AttachCamToSlot", Private);
        static readonly FieldInfo ExteriorIndex = typeof(CameraManager).GetField("_exteriorSlotIndex", Private);
        static readonly FieldInfo ValidSlots = typeof(CameraManager).GetField("_validCamSlots", Private);
        static readonly MethodInfo RebuildSlots = typeof(CameraManager).GetMethod("RepopulateValidSlots", Private);
        static readonly FieldInfo InteriorIndex = typeof(CameraManager).GetField("_interiorSlotIndex", Private);
        static readonly PropertyInfo WasOrbit = typeof(CameraManager).GetProperty(nameof(CameraManager.ExteriorSlotWasNull));

        // Use GHPC's own wheel and controller path. On a free-looking slot
        // AllowFreeZoom would raise the handheld binoculars instead.
        static void SetOpticalStops(CameraSlot slot, float wide, params float[] levels)
        {
            ZoomIndex.SetValue(slot, 0);
            slot.DefaultFov = wide;
            slot.OtherFovs = levels;
            slot.fovAspect = false;
            slot.AllowFreeZoom = !slot.AllowFreeLook;
            slot.WrapFovLevels = false;
        }

        // Keep the two equipment-linked apertures, including their damage state.
        // Save just the parameters that differ from normal hatch observation.
        sealed class ViewState
        {
            readonly CameraSlot slot;
            readonly Vector3 local;
            readonly float def, blur, shake, vibration;
            readonly float[] fovs;
            readonly Transform centre;
            readonly NightVisionType vision;
            readonly bool polarity,overrideFlir,scan;
            readonly int flirWidth,flirHeight;
            readonly FilterMode filter;
            readonly Material blit;
            readonly bool aspect, free, linked, wrap, nightOnly;
            readonly CameraSpriteManager.SpriteType sprite;
            readonly int index;
            readonly Action restoreJiggle;
            readonly PostProcessVolume[] postVolumes;
            readonly bool[] postStates;
            internal void RestoreVolume(System.Collections.Generic.List<PostProcessVolume> replaced)
            {
                for(int i=0;i<postVolumes.Length;i++)
                    if(postVolumes[i]){replaced.Remove(postVolumes[i]);postVolumes[i].enabled=postStates[i];}
            }

            internal ViewState(CameraSlot s)
            {
                slot = s;
                postVolumes=s.GetComponentsInChildren<PostProcessVolume>(true);
                postStates=postVolumes.Select(z=>z.enabled).ToArray();
                vision=s.VisionType;polarity=s.CanToggleFlirPolarity;overrideFlir=s.OverrideFLIRResolution;
                scan=s.DoMechanicalFLIR;flirWidth=s.FLIRWidth;flirHeight=s.FLIRHeight;filter=s.FLIRFilterMode;
                blit=s.FLIRBlitMaterialOverride;
                local = s.transform.localPosition;
                def = s.DefaultFov;
                fovs = s.OtherFovs;
                index = s.FovIndex;
                aspect = s.fovAspect;
                free = s.AllowFreeZoom;
                wrap = s.WrapFovLevels;
                linked = s.WasUsingNightMode;
                nightOnly = s.NightSightAtNightOnly;
                sprite = s.SpriteType;
                centre = s.AutoCenterTransform;
                blur = s.BaseBlur;
                shake = s.VibrationShakeMultiplier;
                vibration = s.VibrationBlurScale;
                var jiggle = s.AdditiveJiggler;
                restoreJiggle = () => s.AdditiveJiggler = jiggle;
                SetOpticalStops(s, 55f, 38f, 26f, 18f, 13.5f, 10.5f, 8f, 5.6f, 4f);
                s.WasUsingNightMode = false;
                s.NightSightAtNightOnly = false;
                s.SpriteType = CameraSpriteManager.SpriteType.DefaultScope;
                s.AutoCenterTransform = null;
                s.BaseBlur = s.VibrationBlurScale = s.VibrationShakeMultiplier = 0;
                s.AdditiveJiggler = null;
            }

            internal void Restore()
            {
                if (!slot)
                    return;
                slot.VisionType=vision;slot.CanToggleFlirPolarity=polarity;slot.OverrideFLIRResolution=overrideFlir;
                slot.DoMechanicalFLIR=scan;slot.FLIRWidth=flirWidth;slot.FLIRHeight=flirHeight;
                slot.FLIRFilterMode=filter;slot.FLIRBlitMaterialOverride=blit;
                slot.transform.localPosition = local;
                slot.DefaultFov = def;
                slot.OtherFovs = fovs;
                ZoomIndex.SetValue(slot, index);
                slot.fovAspect = aspect;
                slot.AllowFreeZoom = free;
                slot.WrapFovLevels = wrap;
                slot.WasUsingNightMode = linked;
                slot.NightSightAtNightOnly = nightOnly;
                slot.SpriteType = sprite;
                slot.AutoCenterTransform = centre;
                slot.BaseBlur = blur;
                slot.VibrationBlurScale = vibration;
                slot.VibrationShakeMultiplier = shake;
                restoreJiggle();
            }
        }

        CameraSlot head, intensifier, previous;
        bool commanderEnabled, changingSlot, returnExterior, returnOrbit;
        int returnIndex;
        ViewState headState, nightState;
        readonly ReticleLight commanderLight = new ReticleLight();
        Panorama cupola;
        bool faceWindow, takeoverRequested, waitForRelease;
        float deniedUntil;
        internal bool UsingCommander => commanderEnabled;

        internal bool HasControl => commanderEnabled && takeoverRequested && commanderOwner == this &&
            commanderOverride && commanderOverride == fcs && fcs.IsOverridingNow &&
            CommanderView(CameraManager.Instance?.CameraFollow) && CanAim(PlayerInput.Instance);

        // 0 observe, 1 gun under commander control, 2 takeover declined.
        int SelectorState => HasControl ? 1 : Time.unscaledTime < deniedUntil ? 2 : 0;

        internal bool PermitInput(PlayerInput input, bool trigger)
        {
            if (trigger && waitForRelease)
                return false;
            if (!commanderEnabled)
                return true;
            // When in control the window supplies the direction instead of
            // the third-person aim cursor. Only pass a confirmed trigger.
            return trigger && HasControl;
        }

        internal bool HeadDamaged;
        bool WindowReady => !HeadDamaged && head && head.IsAvailable && intensifier && vehicle && !vehicle.Neutralized &&
            cupola != null && cupola.HasWindow;

        void BindCommander()
        {
            cupola=new Panorama(rig);
            head = GetComponentsInChildren<CameraSlot>(true).FirstOrDefault(s =>
                s.name == "commander head" && s.IsExterior && s.AllowFreeLook);
            if (head && head.LinkedNightSight && head.LinkedNightSight.VisionType == NightVisionType.Intensifier)
            {
                intensifier = head.LinkedNightSight;
                commanders.Add(head);
                commanders.Add(intensifier);
            }
            else
                MelonLoader.MelonLogger.Warning("[Object-195] Missing cupola day / intensifier link");
        }

        internal void ScanHead()
        {
            if(HeadDamaged || cupola==null || !vehicle || vehicle.Neutralized || AarController.InAar || AarController.ShowXray)return;
            cupola.Scan(commanderEnabled && IsPlayerVehicle(), Time.deltaTime);
        }
        internal void AlignCommander()
        {
            if (!commanderEnabled || cupola==null || !cupola.HasWindow || !head || !intensifier)
                return;
            var follow = CameraManager.Instance?.CameraFollow;
            var camera = CameraManager.MainCam;
            bool attached = camera && CommanderView(follow);
            if (attached && !faceWindow)
                cupola.LookThroughWindow(camera.transform.forward);
            var point = cupola.WindowPosition;
            head.transform.position = point;
            intensifier.transform.position = point;
            if (!attached)
                return;
            camera.transform.position = point;
            // The slot-change event arrives before the camera is attached.
            // Initialise only the observer, never the main turret.
            if (faceWindow)
            {
                follow.ForceAimPoint(point + cupola.WindowForward * 500f);
                faceWindow = false;
            }
        }

        void EnterWindow(CameraManager cm, CameraSlot restore)
        {
            previous = restore;
            returnExterior = cm.ExteriorMode;
            returnOrbit = cm.ExteriorSlotWasNull;
            returnIndex = (int)ExteriorIndex.GetValue(cm);
            headState = new ViewState(head);
            nightState = new ViewState(intensifier);
            MakeThermal(intensifier,null,null);
            commanderEnabled = faceWindow = true;
            takeoverRequested = false;
            deniedUntil = 0;
            AlignCommander();
        }

        void GiveBack()
        {
            takeoverRequested = false;
            if (commanderOverride)
            {
                SetPrivate(fcs, "_laseQueued", false);
                ReleaseLock("commander released");
                ReleaseCommander();
            }
        }

        internal void AlignPupils()
        {
            if (!installed || !isActiveAndEnabled || !wasPlayerOwned)
                return;
            UpdateGunnerPose();
            if (commanderEnabled)
            {
                AlignCommander();
                if (commanderOverride == fcs && holdingCommanderPoint)
                    AimCommander(PlayerInput.Instance);
            }
        }

        float nextWindowNotice;
        void WindowNotice(string reason)
        {
            if (Time.unscaledTime < nextWindowNotice)
                return;
            nextWindowNotice = Time.unscaledTime + 1.5f;
            bool damaged = HeadDamaged || (head && head.Damaged);
            var lang = Settings.CommanderLanguage;
            string message = lang == "ZH" ? (damaged ? "车长周视镜受损" : "车长周视镜暂不可用") :
                lang == "RU" ? (damaged ? "Прицел командира повреждён" : "Прицел командира недоступен") :
                (damaged ? "Commander sight damaged" : "Commander sight unavailable");
            PlayerInput.Instance?.Alert?.AddAlertMessage(message, 1.6f);
            MelonLoader.MelonLogger.Msg($"[Object-195] Commander sight {reason} vehicle={vehicle.GetInstanceID()} damaged={damaged} slot={CameraSlot.ActiveInstance?.name ?? "orbit"}");
        }

        internal void ReadCommanderKey()
        {
            if (!installed || !isActiveAndEnabled || failed || !IsPlayerVehicle())
                return;
            var input = PlayerInput.Instance;
            var cm = CameraManager.Instance;
            if (waitForRelease && !GHPC.Utility.InputUtil.MainPlayer.GetButton("Fire"))
                waitForRelease = false;
            if (commanderEnabled)
            {
                if (!commanders.Contains(CameraSlot.ActiveInstance) || AarController.InAar || !cm || !cm.CameraFollow ||
                    cm.CameraFollow.IsInFreeFlyMode || !vehicle || vehicle.Neutralized)
                    StopCommanderSight();
                else if (!WindowReady || !CameraSlot.ActiveInstance.IsAvailable)
                {
                    CommanderCommand(true);
                    WindowNotice("interrupted");
                    return;
                }
            }
            if (!input || !cm || !cm.CameraFollow || !Application.isFocused || !input.AllowPlayerStrictLiveInput ||
                input.BlockKeyboardInput || input.SuspendCameraInputs || input.IsMapActive || Time.timeScale <= 0 ||
                AarController.InAar || AarController.ShowXray || cm.CameraFollow.IsInFreeFlyMode ||
                (input.MenuController && input.MenuController.HasActiveMenu))
                return;
            var keys = Settings.CommanderBinding;
            bool toggle = Input.GetKeyDown(keys.View);
            if (toggle || (commanderEnabled && Input.GetKeyDown(keys.Control)))
                CommanderCommand(toggle);
        }

        // ForceDetachCamera switches to the outside view without rebuilding the
        // slot list. Keep the game's filtering, including damaged and exclusive
        // sights. T and C must see the same list and index as the active camera.
        static int SlotIndex(CameraManager cm, CameraSlot slot)
        {
            var valid = (List<CameraSlot>)ValidSlots.GetValue(cm);
            int index = valid.IndexOf(slot);
            if (index < 0 && slot && slot.IsAvailable && slot.AllowFreeLook == cm.ExteriorMode)
            {
                RebuildSlots.Invoke(cm, null);
                index = ((List<CameraSlot>)ValidSlots.GetValue(cm)).IndexOf(slot);
            }
            return index;
        }

        void RestoreView(CameraManager cm)
        {
            var restore = previous;
            StopCommanderSight();
            if (!returnExterior && cm.ExteriorMode)
                cm.ToggleCameraSlotSet();
            if (restore && restore.IsAvailable && restore.GetComponentInParent<Vehicle>(true) == vehicle)
            {
                var daySlot = restore.IsLinkedNightSight ? restore.LinkedDaySight : restore;
                int index = SlotIndex(cm, daySlot);
                if (index >= 0)
                    (cm.ExteriorMode ? ExteriorIndex : InteriorIndex).SetValue(cm, index);
                if (returnExterior || CameraSlot.ActiveInstance != restore)
                    cm.TempAttachToSlot(restore);
                return;
            }
            if (returnExterior)
            {
                RestoreOrbit.Invoke(cm, new object[] { null });
                WasOrbit.SetValue(cm, true);
            }
        }

        // All view transitions share this path. No synthetic keyboard events.
        void CommanderCommand(bool toggle)
        {
            var input=PlayerInput.Instance;
            var cm=CameraManager.Instance;
            if(!input||!cm||!IsPlayerVehicle())return;
            if (!toggle)
            {
                if (!commanderEnabled)
                    return;
                waitForRelease = GHPC.Utility.InputUtil.MainPlayer.GetButton("Fire");
                if (takeoverRequested)
                    GiveBack();
                else if (!faceWindow && CommanderView(cm.CameraFollow) && CanAim(input))
                {
                    deniedUntil = 0;
                    takeoverRequested = true;
                    holdingCommanderPoint = false;
                    AimCommander(input);
                }
                else
                    deniedUntil = Time.unscaledTime + 1.5f;
                return;
            }

            changingSlot = true;
            try
            {
                if (commanderEnabled)
                {
                    waitForRelease = GHPC.Utility.InputUtil.MainPlayer.GetButton("Fire");
                    // A temporary camera override can leave the right slot
                    // selected but the follow target detached. Reattach once.
                    var active = CameraSlot.ActiveInstance;
                    if (WindowReady && active && active.IsAvailable && commanders.Contains(active) &&
                        !CommanderView(cm.CameraFollow) && !cm.CameraFollow.IsInFreeFlyMode &&
                        !AarController.InAar && !AarController.ShowXray)
                    {
                        GiveBack();
                        cm.TempAttachToSlot(active);
                        if (CommanderView(cm.CameraFollow))
                        {
                            AlignCommander();
                            return;
                        }
                    }
                    RestoreView(cm);
                    return;
                }

                if (!WindowReady)
                {
                    if (vehicle && !vehicle.Neutralized) WindowNotice("unavailable");
                    return;
                }

                // The game's attach call lowers handheld binoculars and
                // restores their animator when the original hatch is selected.
                EnterWindow(cm, CameraSlot.ActiveInstance);
                if (!cm.ExteriorMode)
                    cm.ToggleCameraSlotSet();
                int index = SlotIndex(cm, head);
                if (index < 0)
                {
                    RestoreView(cm);
                    WindowNotice("missing exterior slot");
                    return;
                }
                ExteriorIndex.SetValue(cm, index);
                WasOrbit.SetValue(cm, false);
                cm.TempAttachToSlot(head);
                if (CameraSlot.ActiveInstance != head || !CommanderView(cm.CameraFollow))
                {
                    RestoreView(cm);
                    WindowNotice("camera refused");
                    return;
                }
                AlignCommander();
                head.ForceUpdateFov();
            }
            finally { changingSlot = false; }
        }

        void StopCommanderSight()
        {
            if (!commanderEnabled)
                return;
            var cm = CameraManager.Instance;
            if (cm && IsPlayerVehicle() && (changingSlot || !cm.ExteriorMode || commanders.Contains(CameraSlot.ActiveInstance)))
            {
                // A deliberate cycle to another outside position takes priority.
                ExteriorIndex.SetValue(cm, returnIndex);
                WasOrbit.SetValue(cm, returnOrbit);
            }
            GiveBack();
            ReleaseLock("commander view closed");
            commanderEnabled = faceWindow = false;
            deniedUntil = 0;
            headState?.Restore();
            nightState?.Restore();
            nightState?.RestoreVolume(replacedNightVolumes);
            if (!changingSlot && cm && cm.CameraFollow && cm.CameraFollow.IsInFreeFlyMode &&
                IsPlayerVehicle() && commanders.Contains(CameraSlot.ActiveInstance))
                cm.UpdateLightMode(CameraSlot.ActiveInstance.VisionType);
            headState = nightState = null;
            previous = null;
            scopeCanvas.Hide();
        }

        void DrawCommanderSight(CameraSlot slot)
        {
            scopeCanvas.Bookmark.Clear();
            bool nv = slot == intensifier;
            bool bright = commanderLight.Read(slot);
            SosnaDisplay.Draw(nv ? tvDisplay : dayDisplay, !nv, Mathf.Min(24f, slot.CurrentFov), fcs.ReportedRange, !fcs.RangeInvalid, false, !nv && bright);
            SosnaHud.DrawScopeFrame(nv);
            var input = PlayerInput.Instance;
            var weapon = input?.CurrentPlayerWeapon?.Weapon ?? fcs.CurrentWeaponSystem;
            float speed = input?.CurrentPlayerChassis?.GetActualSpeed() * 3.6f ?? 0f;
            SosnaHud.Periscope(Settings.CommanderLanguage, nv, fcs.ReportedRange, HasControl && !fcs.RangeInvalid,
                fcs.StabsActive, speed, vehicle.RootTransform, fcs.TurretPlatform?.Transform ?? transform, weapon, SelectorState);
        }
    }
}
