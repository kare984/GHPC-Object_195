using UnityEngine;

namespace Kare.Object195
{
    internal sealed class Panorama
    {
        readonly ExteriorRig.Node az;
        readonly Transform lens;
        float heading, sweepStart, sweepEnd, elapsed, duration, dwell;
        int side;
        // Each head has its own cadence, independent of the turret and the camera.
        readonly System.Random idle;
        internal float Heading=>heading;
        internal bool Searching { get; private set; }
        float Pick(float low,float high)=>(float)(low+(high-low)*idle.NextDouble());
        void Aim(float degrees)
        {
            heading=Mathf.DeltaAngle(0,degrees);
            az.Pose(Quaternion.AngleAxis(heading,Vector3.up));
        }
        internal void Scan(bool occupied, float dt)
        {
            if (occupied)
            {
                Searching=false;
                return;
            }
            if (!HasWindow || dt<=0f)return;
            if (!Searching)
            {
                Searching=true;
                side=heading>15f?-1:heading< -15f?1:(idle.Next(2)==0?1:-1);
                duration=0f;
                dwell=Pick(.25f,.65f);
            }
            if(dwell>0f){dwell-=dt;return;}
            if (duration<=0f)
            {
                // Resume at the player's last bearing, including rearward views.
                sweepStart=heading;
                float target=side*Pick(46f,95f);
                float delta=Mathf.DeltaAngle(sweepStart,target);
                sweepEnd=sweepStart+delta;
                elapsed=0;
                duration=Mathf.Max(1f,Mathf.Abs(delta)/Pick(23f,33f));
                side=-side;
            }
            elapsed+=dt;
            Aim(Mathf.SmoothStep(sweepStart,sweepEnd,Mathf.Clamp01(elapsed/duration)));
            if(elapsed>=duration)
            {
                dwell=Pick(.5f,1.7f);
                duration=0f;
            }
        }
        internal Panorama(ExteriorRig rig)
        {
            az=rig["bone_commander_sight_h"];
            idle=new System.Random(az.joint.GetInstanceID());
            lens=rig["commander_window_195"].joint;
        }
        internal bool HasWindow => lens && az.joint && az.joint.parent;
        internal void LookThroughWindow(Vector3 forward)
        {
            Vector3 d=az.joint.parent.InverseTransformDirection(forward);
            if (d.x*d.x+d.z*d.z>1e-8f)
                Aim(Mathf.Atan2(d.x,d.z)*Mathf.Rad2Deg);
        }
        internal Vector3 WindowPosition=>lens.position;
        internal Vector3 WindowForward=>az.joint.forward;
    }
}