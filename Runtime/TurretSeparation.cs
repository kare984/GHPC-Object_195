using GHPC.Effects;
using GHPC.Utility;
using UnityEngine;

namespace Kare.Object195
{
    // GHPC owns the separation threshold, impulse, colliders and wreck lifetime.
    // Keep the complete custom turret hierarchy, including either state of each bin.
    internal sealed class TurretSeparation
    {
        readonly DetachableParent source;
        readonly WreckInterior inside;
        readonly GHPC.Unit vehicle;
        readonly Transform pivot, seat, gun, originalParent;
        readonly Vector3 seatedPosition, seatedScale;
        Vector3 offset;
        Quaternion orientation, gunElevation;
        bool released;
        GameObject ground;
        Mesh drum;
        internal bool InFlight { get; private set; }

        internal TurretSeparation(GHPC.Unit owner, DetachableParent part, ExteriorRig rig, CompositeView view)
        {
            vehicle = owner;
            inside = new WreckInterior(view);
            source = part;
            originalParent = part.Transform.parent;
            pivot = rig["bone_turret"].joint;
            seat = pivot.parent;
            seatedPosition = pivot.localPosition;
            seatedScale = pivot.localScale;
            gun = rig["bone_gun"].joint;
            RecordPose();
            part.DidDetach += Release;
            if (part.Detached)
                Release();
        }

        // Record after the hull fit, traverse and elevation have all run.
        // DidDetach fires after the native turret has already moved clear.
        internal void RecordPose()
        {
            if (released || !source || !source.Transform || !pivot || !gun)
                return;
            Transform body = source.Transform;
            offset = body.InverseTransformPoint(pivot.position);
            orientation = Quaternion.Inverse(body.rotation) * pivot.rotation;
            gunElevation = gun.localRotation;
        }

        void Release()
        {
            if (released || !pivot || !source || !source.Transform)
                return;
            released = true;
            // A detached turret may unload before Unit.OnDisable runs on the hull.
            // Forward this vehicle's activation only while the native part exists.
            if (vehicle)
            {
                vehicle.ActivationToggled -= source.HandleActivationToggle;
                vehicle.ActivationToggled += ToggleWreck;
            }
            FollowWreck();
            FitWreck();
        }

        // The donor turret is shallower, and the gun reaches beyond its
        // collision shape. Contact volumes belong only to the fallen wreck.
        // Leave the native threshold, mass, inertia and initial force alone.
        void FitWreck()
        {
            var body=source.RBody;
            if(!body || ground)return;
            int layer=CodeUtils.LAYER_INDEX_RIGIDBODY;
            foreach(var item in source.ColliderObjects)
            {
                if(!item)continue;
                var col=item.GetComponentInChildren<Collider>();
                if(col && !col.isTrigger && col.attachedRigidbody==body &&
                    col.gameObject.layer!=CodeUtils.LAYER_INDEX_RAYCAST_ONLY &&
                    col.gameObject.layer!=CodeUtils.LAYER_INDEX_RAYCAST_ONLY_GROUPS &&
                    !Physics.GetIgnoreLayerCollision(col.gameObject.layer,CodeUtils.LAYER_INDEX_TERRAIN))
                {
                    layer=col.gameObject.layer;
                    break;
                }
            }
            if(layer<0 || Physics.GetIgnoreLayerCollision(layer,CodeUtils.LAYER_INDEX_TERRAIN))return;
            var inertia=body.inertiaTensor;
            var axis=body.inertiaTensorRotation;
            var center=body.centerOfMass;
            ground=new GameObject("Object-195 wreck contacts"){layer=layer};
            ground.SetActive(false);
            ground.transform.SetParent(pivot,false);
            void Box(Vector3 at, Vector3 size)
            {
                var box=ground.AddComponent<BoxCollider>();
                box.center=at;
                box.size=size;
            }
            Box(new Vector3(0,.66f,-.36f),new Vector3(2.31f,1.05f,2.83f));
            Box(new Vector3(0,.77f,-1.42f),new Vector3(2.68f,.77f,1.29f));
            Box(new Vector3(0,1.39f,.53f),new Vector3(.69f,.68f,.71f));
            // One convex drum supports the rim when a thrown turret lands
            // on its edge. The donor otherwise rests on a shallower model.
            var lower = new GameObject("Carousel contact") {layer=layer};
            lower.transform.SetParent(ground.transform,false);
            drum = DrumContact();
            var contact = lower.AddComponent<MeshCollider>();
            contact.convex = true;
            contact.sharedMesh = drum;
            var tube=new GameObject("2A83 wreck contact"){layer=layer};
            tube.transform.SetParent(ground.transform,false);
            tube.transform.SetPositionAndRotation(gun.position,gun.rotation);
            var barrel=tube.AddComponent<CapsuleCollider>();
            barrel.direction=2;
            barrel.center=new Vector3(0,0,3.71f);
            barrel.radius=.132f;
            barrel.height=6.22f;
            ground.SetActive(true);
            body.centerOfMass=center;
            body.inertiaTensorRotation=axis;
            body.inertiaTensor=inertia;
        }

        static Mesh DrumContact()
        {
            const int n = 32;
            var vertices = new Vector3[2*n];
            var faces = new int[(4*n-4)*3];
            int cursor = 0;
            void Triangle(int a, int b, int c)
            {
                faces[cursor++] = a; faces[cursor++] = b; faces[cursor++] = c;
            }
            for (int i = 0; i < n; i++)
            {
                int j = (i+1)%n;
                var radial = Quaternion.Euler(0, i * (360f/n), 0) * Vector3.forward;
                vertices[i] = radial * .965f + Vector3.down * 1.068f;
                vertices[n+i] = radial * .971f + Vector3.down * .057f;
                Triangle(i, j, j+n);
                Triangle(i, j+n, i+n);
                if (i == 0 || i == n-1) continue;
                Triangle(0, j, i);
                Triangle(n, i+n, j+n);
            }
            return new Mesh { name = "195 carousel contact", vertices = vertices, triangles = faces };
        }

        void ToggleWreck(bool active)
        {
            if (source)
                source.HandleActivationToggle(active);
        }

        void FollowWreck()
        {
            pivot.SetParent(source.Transform, true);
            pivot.localPosition = offset;
            pivot.localRotation = orientation;
            if (gun)
                gun.localRotation = gunElevation;
            if(ground)ground.SetActive(true);
            InFlight = true;
        }

        internal void Sync()
        {
            if (!released || !source || !source.Transform || !pivot)
                return;
            // The after-action viewer reparents a turret for a pre-blast shot.
            bool seated = originalParent && source.Transform.parent == originalParent;
            if (InFlight && seated && seat)
            {
                if(ground)ground.SetActive(false);
                pivot.SetParent(seat, false);
                pivot.localPosition = seatedPosition;
                pivot.localScale = seatedScale;
                InFlight = false;
            }
            else if (!InFlight && !seated)
                FollowWreck();
        }

        internal void ShowInterior(bool inspect) =>
            inside.Show(InFlight && !inspect && pivot && source && source.Transform);

        internal void Dispose()
        {
            inside.Dispose();
            if (released && vehicle)
            {
                vehicle.ActivationToggled -= ToggleWreck;
                if (source)
                    vehicle.ActivationToggled += source.HandleActivationToggle;
            }
            if (source)
                source.DidDetach -= Release;
            if(ground)Object.Destroy(ground);
            if(drum)Object.Destroy(drum);
            if (InFlight && pivot)
                Object.Destroy(pivot.gameObject);
        }
    }
}
