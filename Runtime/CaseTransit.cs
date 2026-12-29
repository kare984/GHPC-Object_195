using UnityEngine;

namespace Kare.Object195
{
    // Attached exclusively to the per-vehicle spent-base template. GHPC still
    // times the event, supplies the impact audio and owns the lifetime.
    internal sealed class CaseTransit : MonoBehaviour
    {
        public Transform Outlet;
        public Rigidbody Carrier;
        public float Speed;
        public float Centre;
        Rigidbody shell;
        float start;
        bool free;
        const float GuideLength = .799f; // .600 -> 1.399 from the vehicle centreline
        const float Clearance = .158f;   // lip 1.434 + 90 mm flange radius + clearance
        const float Ramp = .043f;
        static readonly Quaternion Loaded = Quaternion.AngleAxis(-6f,Vector3.right);
        Vector3 origin,axis;
        Quaternion orientation;

        void Awake()
        {
            // The inactive storage object never runs this. References point to
            // the original turret, even when the player changes vehicle.
            shell=GetComponent<Rigidbody>();
            if (!shell || !Outlet || !Outlet.parent) {enabled=false;return;}
            start=Time.time;
            Speed=Mathf.Max(1f,Speed);
            shell.detectCollisions=false;
            SetPose(0);
        }

        void Start()
        {
            // DoEjection has now finished applying its original impulse.
            if (!shell || !Outlet) {Release();return;}
            shell.isKinematic=true;
        }
        void SetPose(float distance)
        {
            var frame=Outlet.parent;
            var dir=frame.rotation;
            // +Z of the stock cup points from the primer to the mouth. Its
            // origin is at the primer, not the middle of the mesh. Lateral
            // travel is independent of that axis.
            orientation=dir*Loaded;
            var p=Outlet.position+frame.right*(GuideLength-distance);
            float a=Mathf.Clamp01((distance-.60f)/(GuideLength+Clearance-.60f));
            float rise=Vector3.Dot(Outlet.forward,frame.up)/
                Mathf.Max(.5f,-Vector3.Dot(Outlet.forward,frame.right));
            var slope=a*rise;
            p+=frame.up*(.5f*(GuideLength+Clearance-.60f)*a*slope);
            origin=p-orientation*new Vector3(0,0,Centre);
            axis=(-frame.right+slope*frame.up).normalized;
            shell.position=origin;
            shell.rotation=orientation;
            transform.SetPositionAndRotation(origin,orientation);
        }
        void LateUpdate()
        {
            if(free)return;
            if(!Outlet || !Outlet.parent || !shell){ Release();return; }
            float time=Mathf.Max(0f,Time.time-start);
            float distance=Speed*(time<Ramp ? .5f*time*time/Ramp : time-.5f*Ramp);
            float end=GuideLength+Clearance;
            SetPose(Mathf.Min(distance,end));
            if(distance>=end) Release();
        }
        void Release()
        {
            free=true;
            enabled=false;
            if(!shell)return;
            shell.isKinematic=false;
            shell.detectCollisions=true;
            var carry=Carrier ? Carrier.GetPointVelocity(shell.worldCenterOfMass) : Vector3.zero;
            shell.velocity=carry+axis*Speed;
            // A small roll after the full flange has cleared the wall. A
            // slight tumble lets the cup bounce on the deck and the ground.
            shell.angularVelocity=orientation*new Vector3(Random.Range(-1.8f,1.8f),
                Random.Range(-1.6f,1.6f),Random.Range(-6.2f,-3.2f));
            shell.interpolation=RigidbodyInterpolation.Interpolate;
        }
    }
}
