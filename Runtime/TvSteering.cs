using UnityEngine;

namespace Kare.Object195
{
    // Only the player TV camera uses this soft turn. GHPC continues to
    // advance the projectile and handle impacts, pooling and replays.
    internal sealed partial class MissileFlight
    {
        const float LookLimit = 6.5f * Mathf.Deg2Rad;
        const float LockLimit = .98480775f; // cos(10 degrees)
        const float PanRate = 24f;
        const float BodyRate = 4.8f;
        const float RampSeconds = .26f;
        Vector3 command, spin;

        void Pan(Vector2 input,float dt)
        {
            // Mouse axes are deltas, not rates. Discard excessive motion at the
            // edge rather than accumulating input the player must later undo.
            float zoom=slot.CurrentFov/18f;
            float budget=PanRate*Mathf.Clamp(dt,0f,.075f)*zoom;
            var delta=Vector2.ClampMagnitude(input,budget);
            if(target)
            {
                // Tracking and manual input share the camera speed limit. In
                // particular, a close crossing must never flip the camera.
                var toward=destination-shot.transform.position;
                if(toward.sqrMagnitude>.01f)
                {
                    var axis=Vector3.Cross(look,toward.normalized);
                    look=axis.sqrMagnitude>budget*budget*Mathf.Deg2Rad*Mathf.Deg2Rad
                        ? Quaternion.AngleAxis(budget,axis)*look : toward.normalized;
                }
            }
            else if(delta.sqrMagnitude>0f)
            {
                var rotation=Quaternion.LookRotation(look,Vector3.up);
                var aim=rotation*Quaternion.Euler(-delta.y,delta.x,0)*Vector3.forward;
                if(Mathf.Abs(aim.y)<.998f)look=aim;
            }
            var body=shot.transform.forward;
            if(Vector3.Dot(body,look)<.993571856f)
                look=Vector3.RotateTowards(body,look,LookLimit,0f).normalized;
        }

        void Steer(float dt)
        {
            var body=shot.transform.forward;
            if(shot.IsInGuidanceLockout)
            {
                // No stored turn waiting to kick in as soon as the native
                // launch delay expires. The sight can still look around.
                spin=Vector3.zero;
                shot.GoalVector=command=body;
                return;
            }

            Vector3 request=look;
            if(committed || target)
            {
                var toMarker=destination-shot.transform.position;
                request=Vector3.Dot(body,toMarker)>0f ? toMarker.normalized : body;
            }
            // One signed rotation vector gives both axes a single budget.
            // A reversal must cross zero. No extra speed on diagonal input,
            // X, loss of lock, or switching away from the camera.
            float maxRate=Mathf.Min(BodyRate,source.TurnSpeed*Mathf.Rad2Deg);
            float elapsed=Mathf.Min(dt,.075f);
            int steps=Mathf.Clamp(Mathf.CeilToInt(elapsed*60f),1,5);
            float h=elapsed/steps;
            for(int i=0;i<steps;i++)
            {
                Vector3 axis=Vector3.Cross(command,request);
                float sine=axis.magnitude;
                float angle=Mathf.Atan2(sine,Vector3.Dot(command,request))*Mathf.Rad2Deg;
                Vector3 wanted=sine>1e-7f
                    ? axis*(Mathf.Min(maxRate,angle*6f)/sine)
                    : Vector3.zero;
                spin=Vector3.MoveTowards(spin,wanted,maxRate*h/RampSeconds);
                float step=spin.magnitude*h;
                if(step>0f)command=(Quaternion.AngleAxis(step,spin)*command).normalized;
            }
            // Unity's RotateTowards(current, goal, step, 0) can return
            // current for tiny angles. Apply the accumulated pose once, with
            // no extra native turn or position change. Preserve existing roll.
            var pose=shot.transform;
            pose.rotation=Quaternion.LookRotation(command,pose.up);
            shot.GoalVector=pose.forward;
        }
    }
}
