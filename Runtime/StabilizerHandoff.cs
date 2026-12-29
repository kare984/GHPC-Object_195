using GHPC.Camera;
using GHPC.Weapons;
using UnityEngine;

namespace Kare.Object195
{
    internal sealed partial class SosnaFireControl
    {
        // The game changes stabilization on the same FCS for both weapons.
        // Keep the optical axis in the moving mount's space while unpowered.
        // Using the tube forward here would add elevation again on every cycle.
        Transform uncoupledMount;
        Vector3 localSightAxis;
        int pitchInputFrame = -1;

        void BindStabilizer()
        {
            fcs.StabsActiveChanged -= OnStabilizerChanged;
            fcs.StabsActiveChanged += OnStabilizerChanged;
        }

        void ClearHandoff()
        {
            uncoupledMount = null;
            holdingCommanderPoint = false;
            pitchInputFrame = -1;
        }

        void OnStabilizerChanged(bool active)
        {
            ClearHandoff();
            if (!installed || failed || !isActiveAndEnabled || !IsPlayerVehicle() || !vehicle ||
                vehicle.Neutralized || !fcs || fcs.FcsFault || fcs.IsInManualMode ||
                fcs.CurrentStabMode != StabilizationMode.WorldPoint || !fcs.ReferenceTransform)
                return;

            var optic = CameraSlot.ActiveInstance == night.slot ? night : day;
            if (!active)
            {
                ReleaseLock("stabilization off");
                var axis = MainGunPlatform;
                if (axis == null || !axis.Transform)
                    return;
                uncoupledMount = axis.Transform;
                localSightAxis = uncoupledMount.InverseTransformDirection(optic.slot.transform.forward);
                return;
            }

            // The stock transition uses MainOptic, which may still be the
            // gunner's day channel even when the commander has control.
            if (!(fcs.CurrentRange > 0f))
                return;
            var reference = fcs.ReferenceTransform;
            if (commanderOverride == fcs && CommanderView(CameraManager.Instance?.CameraFollow))
            {
                RefreshLaserPose(fcs);
                reference = laser;
            }
            fcs.SetAimWorldPosition(reference.position + reference.forward * fcs.CurrentRange);
            if (reference == laser)
                RememberCommanderPoint();
        }

        internal void BeginPitchInput()
        {
            if (lockedTarget != null || !IsGunnerOpticActive || fcs.FcsFault || fcs.IsInManualMode)
                return;
            pitchInputFrame = Time.frameCount;
            // A fresh input after riding a stop starts at the visible edge.
            // A bump alone must never replace the saved point or direction.
            ClampAimLimits();
        }
    }
}
