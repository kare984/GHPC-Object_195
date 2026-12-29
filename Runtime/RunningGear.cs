using System;
using System.IO;
using GHPC.Vehicle;
using NWH.WheelController3D;
using UnityEngine;

namespace Kare.Object195
{
    internal sealed class GroundFit
    {
        readonly float[] supports = new float[14];
        readonly Transform body, model;
        float offset;
        bool calibrated;
        public float Offset => offset;
        public int Samples
        {
            get; private set;
        }
        public GroundFit(Transform vehicle, Transform root)
        {
            body = vehicle;
            model = root;
        }
        public void Step(RunningGear left, RunningGear right, float dt)
        {
            int n = left.Sample(body, supports, 0);
            Samples = right.Sample(body, supports, n);
            if (Samples >= 4)
            {
                Array.Sort(supports, 0, Samples);
                float median = (supports[Samples / 2] + supports[(Samples - 1) / 2]) * .5f;
                // Keep the common offset separate from each arm's articulation.
                // Allow the body to heave, but never calibrate from a wheel in free fall.
                float target = Mathf.Clamp(median, -.38f, .28f);
                if (!calibrated)
                {
                    offset = target;
                    calibrated = true;
                }
                else if (dt > 0f)
                    offset = Mathf.Lerp(offset, target, 1f - Mathf.Exp(-3.5f * dt));
                model.localPosition = new Vector3(0, offset, model.localPosition.z);
            }
            left.Step(dt, offset);
            right.Step(dt, offset);
        }
    }

    internal sealed class RunningGear
    {
        static readonly string[] Suffix = { "01", "02", "03", "04", "05", "06", "07", "front", "drive", "top_01", "top_02", "top_03", "top_04" };
        static readonly int TextureST = Shader.PropertyToID("_MainTex_ST");
        static readonly int NormalST = Shader.PropertyToID("_BumpMap_ST");
        readonly ExteriorRig.Node[] wheels = new ExteriorRig.Node[13], arms = new ExteriorRig.Node[7];
        readonly Vector3[] centers = new Vector3[13];
        readonly float[] radii = new float[13], angle = new float[13], applied = new float[7],
            longitudinal = new float[7], armAngle = new float[7], stations = new float[7],
            floor = new float[7], ground = new float[7], springRest = new float[7];
        readonly bool[] contact = new bool[7], hasSpring = new bool[7];
        readonly WheelController[] sources = new WheelController[7];
        readonly RaycastHit[] hits = new RaycastHit[12];
        readonly MaterialPropertyBlock properties = new MaterialPropertyBlock();
        readonly Transform hull;
        readonly MeshFilter filter;
        readonly Mesh sourceMesh;
        readonly Renderer renderer;
        readonly Vector3[] initial, vertices;
        readonly float[] weights;
        readonly Vector3 sample;
        Mesh track;
        Vector3 previous;
        float phase;
        public bool Moved
        {
            get; private set;
        }
        public bool Flexed
        {
            get; private set;
        }
        public float WorstGap
        {
            get; private set;
        }
        public float TravelRange
        {
            get; private set;
        }
        public int SourceCount
        {
            get
            {
                int n = 0;
                foreach (var s in sources)
                    if (s != null)
                        n++;
                return n;
            }
        }

        public RunningGear(ExteriorRig rig, string side)
        {
            hull = rig.root;
            for (int i = 0; i < 13; ++i)
            {
                string id = side + "_" + Suffix[i];
                string key = "wheel_" + id;
                var wheel = wheels[i] = rig[i < 7 ? "bone_" + key : key];
                centers[i] = wheel.pivot;
                var ext = rig.Mesh(key).GetComponent<MeshFilter>().sharedMesh.bounds.extents;
                radii[i] = (ext.y + ext.z) * .5f;
                if (!Motion.Finite(radii[i]) || radii[i] < .04f)
                    throw new InvalidDataException("Bad wheel bounds " + id);
                if (i >= 7)
                    continue;
                stations[i] = centers[i].z;
                string stem = "bone_suspension_" + id;
                arms[i] = rig[stem];
            }
            sample = new Vector3(centers[0].x, 0f, 0f);
            previous = hull.TransformPoint(sample);
            string beltName = "track_" + side;
            var belt = rig.Mesh(beltName);
            filter = belt.GetComponent<MeshFilter>();
            renderer = belt.GetComponent<MeshRenderer>();
            sourceMesh = filter.sharedMesh;
            initial = sourceMesh.vertices;
            vertices = (Vector3[])initial.Clone();
            weights = new float[initial.Length * 8];
            string path = Path.Combine(Settings.Folder, "Motion", beltName + ".weights");
            byte[] data = File.ReadAllBytes(path);
            if (data.Length != weights.Length*4) throw new InvalidDataException("Invalid tread weights " + side);
            Buffer.BlockCopy(data,0,weights,0,data.Length);
            for (int j = 0; j < 7; j++)
                floor[j] = float.PositiveInfinity;
            for (int i = 0; i < initial.Length; ++i)
            {
                Vector3 p = initial[i] + rig[beltName].pivot;
                for (int j = 0; j < 7; j++)
                    if (Mathf.Abs(p.z - stations[j]) < .16f)
                        floor[j] = Mathf.Min(floor[j], p.y);
            }
            for (int j = 0; j < 7; j++)
                if (!Motion.Finite(floor[j]))
                    throw new InvalidDataException("Missing track sole " + side + j);
        }
        public void Bind(WheelController[] controllers, Vehicle owner)
        {
            // The donor has six physical stations. Use each at most once for
            // drive speed, and sample all seven authored axles independently.
            Array.Clear(sources,0,sources.Length);
            Array.Clear(hasSpring,0,hasSpring.Length);
            foreach (var c in controllers)
            {
                if (!c || c.wheel == null || c.GetComponentInParent<Vehicle>(true)!=owner) continue;
                var p = hull.InverseTransformPoint(c.transform.position);
                if (p.x*sample.x < 0 || Mathf.Abs(p.x-sample.x) > .7f) continue;
                int index=-1;
                float d=float.PositiveInfinity;
                for (int i=0;i<7;i++)
                {
                    float delta=Mathf.Abs(p.z-stations[i]);
                    if (sources[i]==null && delta<d) { index=i; d=delta; }
                }
                if (index>=0) sources[index]=c;
            }
        }
        // Sample along the local suspension direction, independent of native renderer state.
        public int Sample(Transform body, float[] supports, int n)
        {
            Vector3 up = body.up;
            int surfaceMask = (1 << GHPC.Utility.CodeUtils.LAYER_INDEX_TERRAIN) | 1;
            for (int i = 0; i < 7; ++i)
            {
                var c = sources[i];
                var hit = (c != null && c.isGrounded) ? c.wheelHit : null;
                int mask = surfaceMask;
                if (hit != null && hit.valid && hit.raycastHit.collider != null)
                    mask |= 1 << hit.raycastHit.collider.gameObject.layer;
                Vector3 point = body.TransformPoint(new Vector3(centers[i].x, .58f, centers[i].z + longitudinal[i] + hull.localPosition.z));
                int count = Physics.RaycastNonAlloc(point, -up, hits, 1.21f, mask, QueryTriggerInteraction.Ignore);
                float y = float.NegativeInfinity;
                for (int j = 0; j < count; ++j)
                {
                    var h = hits[j];
                    if (h.collider == null || h.collider.transform.IsChildOf(body) || Vector3.Dot(h.normal, up) < .35f)
                        continue;
                    float local = body.InverseTransformPoint(h.point).y;
                    if (local < .4f && local > y)
                        y = local;
                }
                if (!Motion.Finite(y) && hit != null && hit.valid)
                {
                    Vector3 p = body.InverseTransformPoint(hit.groundPoint);
                    if (Mathf.Abs(p.x - sample.x) < .75f && Mathf.Abs(p.z - stations[i] - hull.localPosition.z) < .75f && Mathf.Abs(p.y) < .55f)
                        y = p.y;
                }
                contact[i] = Motion.Finite(y);
                if (!contact[i])
                    continue;
                ground[i] = y - floor[i];
                // Do not pull the model down while the physics vehicle is airborne.
                if (ground[i] > -.39f && ground[i] < .28f && (c == null || c.isGrounded || ground[i] > -.22f))
                    supports[n++] = ground[i];
                if (c != null && c.spring != null && c.isGrounded && !hasSpring[i])
                {
                    springRest[i] = c.spring.length;
                    hasSpring[i] = true;
                }
            }
            return n;
        }

        public void Step(float dt, float offset)
        {
            Vector3 now = hull.TransformPoint(sample);
            float delta = Vector3.Dot(now - previous, hull.forward);
            previous = now;
            if (dt <= 0f)
                return;
            float speed = 0;
            int n = 0;
            bool dirty = false;
            WorstGap = 0;
            float lo = 1f, hi = -1f;
            for (int i = 0; i < 7; ++i)
            {
                var c = sources[i];
                if (c != null && c.wheel != null && c.isActiveAndEnabled)
                {
                    float v = c.wheel.rpm * c.wheel.tireRadius * (2f * Mathf.PI / 60f);
                    if (Mathf.Abs(v) < 50f)
                    {
                        speed += v;
                        ++n;
                    }
                }
                float lift = contact[i] ? ground[i] - offset : 0f;
                if (!contact[i] && hasSpring[i] && c != null && c.spring != null)
                    lift = springRest[i] - c.spring.length;
                if (!Motion.Finite(lift))
                    lift = 0;
                // The axle moves on an arc about its own bone. Road wheel and
                // lower shock are children of the arm in the original armature.
                Vector3 radius = centers[i] - arms[i].pivot;
                float desired = Motion.ArmDegrees(radius.y, radius.z, lift);
                float a = Mathf.Lerp(armAngle[i], desired, 1f - Mathf.Exp(-60f * dt));
                if (Mathf.Abs(a - armAngle[i]) > .015f)
                {
                    dirty = true;
                    armAngle[i] = a;
                    arms[i].Pitch(a);
                    Vector3 shift = Quaternion.AngleAxis(a, Vector3.right) * radius - radius;
                    applied[i] = shift.y;
                    longitudinal[i] = shift.z;
                }
                lo = Mathf.Min(lo, applied[i]);
                hi = Mathf.Max(hi, applied[i]);
                if (contact[i])
                    WorstGap = Mathf.Max(WorstGap, Mathf.Abs(offset + applied[i] - ground[i]));
            }
            TravelRange = hi - lo;
            if (TravelRange > .008f)
                Flexed = true;
            if (dirty)
            {
                if (track == null)
                {
                    track = UnityEngine.Object.Instantiate(sourceMesh);
                    track.MarkDynamic();
                    filter.sharedMesh = track;
                }
                for (int i = 0; i < vertices.Length; ++i)
                {
                    float dy=0f,dz=0f;
                    int slot=i*8+1;
                    for(int j=0;j<7;j++)
                    {
                        float weight=weights[slot+j];
                        dy+=weight*applied[j];
                        dz+=weight*longitudinal[j];
                    }
                    vertices[i].y=initial[i].y+dy;
                    vertices[i].z=initial[i].z+dz;
                }
                track.vertices = vertices;
                track.RecalculateBounds();
                UpdateBelt();
            }
            float distance = Motion.Travel(delta, n == 0 ? 0f : speed / n, dt);
            if (distance == 0f && !dirty)
                return;
            if (Mathf.Abs(distance) > .0005f)
                Moved = true;
            for (int i = 0; i < wheels.Length; ++i)
            {
                angle[i] = Mathf.Repeat(angle[i] + Motion.Roll(distance, radii[i]), 360f);
                wheels[i].Pitch(angle[i] - (i < 7 ? armAngle[i] : 0f));
            }
            if (distance == 0f)
                return;
            phase = Motion.Phase(phase, distance);
            renderer.GetPropertyBlock(properties);
            properties.SetVector(TextureST, new Vector4(1f, 1f, 0f, phase));
            properties.SetVector(NormalST,new Vector4(1f,1f,0f,phase));
            renderer.SetPropertyBlock(properties);
        }


        // The collision belt is a closed strip with one station per authored
        // edge. Share the axle interpolation with the tread vertices. Ignore
        // sub-centimetre residuals so a parked vehicle never recooks at rest.
        MeshCollider beltHit;
        Mesh beltMesh;
        Vector3[] beltRest, beltPose;
        Motion.Blend[] beltWeights;
        float[] lastHeight, lastTravel;

        internal void AttachBelt(MeshCollider value)
        {
            beltHit = value;
            beltMesh = value.sharedMesh;
            beltRest = beltMesh.vertices;
            beltPose = (Vector3[])beltRest.Clone();
            beltWeights = new Motion.Blend[beltRest.Length];
            lastHeight = new float[applied.Length];
            lastTravel = new float[applied.Length];
            int axleCount = applied.Length;
            for (int i = 0; i < beltRest.Length; ++i)
            {
                var v = beltRest[i];
                beltWeights[i] = Motion.TrackBlend(v.y, v.z, stations, centers[axleCount].z, centers[axleCount + 1].z);
            }
            beltHit.cookingOptions = MeshColliderCookingOptions.UseFastMidphase;
        }

        void UpdateBelt()
        {
            if (!beltHit || !beltMesh)
                return;
            bool moved = false;
            for (int j = 0; j < applied.Length; ++j)
            {
                float dy = applied[j] - lastHeight[j], dz = longitudinal[j] - lastTravel[j];
                if (dy * dy + dz * dz > .008f * .008f)
                    moved = true;
            }
            if (!moved)
                return;
            for (int j = 0; j < applied.Length; ++j)
            {
                lastHeight[j] = applied[j];
                lastTravel[j] = longitudinal[j];
            }
            for (int j = 0; j < beltPose.Length; ++j)
            {
                beltPose[j].y = beltRest[j].y + beltWeights[j].Offset(applied);
                beltPose[j].z = beltRest[j].z + beltWeights[j].Offset(longitudinal);
            }
            beltMesh.vertices = beltPose;
            beltMesh.RecalculateBounds();
            beltHit.sharedMesh = beltMesh;
        }

        public void Release()
        {
            if (track == null)
                return;
            if (filter != null)
                filter.sharedMesh = sourceMesh;
            UnityEngine.Object.Destroy(track);
        }
    }
}
