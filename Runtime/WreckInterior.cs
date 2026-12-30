using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using U = UnityEngine.Object;

namespace Kare.Object195
{
    // Only built after the native detachment event. Reuse the authored
    // mechanical parts with opaque finishes. The inspection renderers, ammo
    // visibility, collision and the undamaged fighting compartment stay intact.
    internal sealed class WreckInterior
    {
        enum Finish { Soot, Plate, Grey, Rim, Enamel, Copper, Rubber, Bolt }
        readonly Material[] metal = new Material[8];
        readonly List<GameObject> parts = new List<GameObject>();
        readonly List<Mesh> trim = new List<Mesh>();
        readonly CompositeView view;
        readonly Transform hull;
        readonly Vector3 socket;
        bool painted;
        readonly MaterialPropertyBlock blast = new MaterialPropertyBlock();
        static readonly int ToBlast = Shader.PropertyToID("_ToBlast");
        bool failed;
        bool visible;
        readonly int layer;

        internal WreckInterior(CompositeView view)
        {
            this.view = view;
            var ring = view.Rig["bone_turret"].joint;
            hull = ring.parent;
            socket = ring.localPosition;
            layer = view.gameObject.layer;
        }

        static bool FinishFor(string name, out Finish finish)
        {
            finish = Finish.Grey;
            switch (name)
            {
                case "autoloader_xray":
                case "autoloader_crown_xray":
                case "cannon_breech":
                case "drive_horizontal_bracket_xray":
                case "electric_distribution_xray":
                case "radio_xray":
                    finish = Finish.Plate;
                    return true;
                case "turret_ring_xray":
                case "autoloader_profile_l_xray":
                case "autoloader_profile_r_xray":
                case "cannon_breech_shoe":
                case "electronics_xray":
                    finish = Finish.Soot;
                    return true;
                case "autoloader_plates_xray":
                case "autoloader_rims_xray":
                case "autoloader_tray_xray":
                case "turret_inside_race":
                case "turret_inside_rims":
                    finish = Finish.Rim;
                    return true;
                case "drive_horizontal_xray":
                case "drive_vertical_xray":
                case "gun_trunnion_195_main":
                case "breech_guard_l":
                case "breech_guard_r":
                case "gun_2a42_breech_xray":
                case "nbc_unit_xray":
                    return true;
                case "crew_bulkhead_xray":
                case "firewall_engine_xray":
                case "ammo_rack_turret_xray":
                case "autoloader_outer_xray":
                    finish = Finish.Enamel;
                    return true;
                default:
                    return name.StartsWith("autoloader_") || name.StartsWith("spare_hull_rack_");
            }
        }

        GameObject Display(Transform parent, string name, Mesh mesh, Material[] materials, Vector3 offset)
        {
            var go = new GameObject("Wreck " + name) { layer = layer };
            go.SetActive(false);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = offset;
            parts.Add(go);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = materials;
            renderer.shadowCastingMode = ShadowCastingMode.On;
            renderer.receiveShadows = true;
            if (painted)
            {
                // Freeze the projected marks in the local frame at release.
                // Hull and loose assembly use independent pivots. No changes to
                // shared inspection meshes, animated joints or undamaged parts.
                var turret = view.Rig["bone_turret"].joint;
                Transform t = go.transform;
                Matrix4x4 basis = t.IsChildOf(turret) ? turret.worldToLocalMatrix :
                    Matrix4x4.Translate(-socket) * hull.worldToLocalMatrix;
                blast.SetMatrix(ToBlast, basis * t.localToWorldMatrix);
                renderer.SetPropertyBlock(blast);
            }
            return go;
        }

        void Build()
        {
            Shader shader = null;
            Texture2D millScale = null;
            try
            {
                shader = Loom.Asset<Shader>("Cinder");
                millScale = Loom.Asset<Texture2D>("MillScale");
            }
            catch (System.Exception ex)
            {
                MelonLoader.MelonLogger.Warning("[Object-195] using plain steel: " + ex.Message);
            }
            painted = shader && shader.isSupported && millScale;
            if (!painted) shader = Shader.Find("Standard");
            void Paint(Finish finish, byte r, byte g, byte b, float metallic, float smooth)
            {
                var mat = new Material(shader) { name = "195 wreck " + finish };
                Color baseColor = new Color32(r, g, b, 255);
                mat.color = painted ? baseColor : Color.Lerp(baseColor, new Color(.042f,.038f,.034f), .72f);
                mat.SetFloat("_Metallic", metallic);
                mat.SetFloat("_Glossiness", painted ? smooth : smooth * .31f);
                if (painted)
                {
                    mat.mainTexture = millScale;
                    mat.SetFloat("_Scorch", finish == Finish.Bolt ? .55f : finish == Finish.Rim ? .76f : .93f);
                }
                metal[(int)finish] = mat;
            }
            Paint(Finish.Soot, 41, 39, 35, .16f, .17f);
            Paint(Finish.Plate, 68, 68, 58, .31f, .24f);
            Paint(Finish.Grey, 109, 108, 96, .34f, .33f);
            Paint(Finish.Rim, 122, 116, 101, .58f, .41f);
            Paint(Finish.Enamel, 93, 99, 84, .12f, .27f);
            Paint(Finish.Copper, 135, 84, 50, .42f, .33f);
            Paint(Finish.Rubber, 30, 31, 29, .06f, .12f);
            Paint(Finish.Bolt, 157, 151, 136, .46f, .35f);

            foreach (var pair in view.InteriorArt)
            {
                var section = pair.Value;
                if (!section || !section.sharedMesh || !FinishFor(pair.Key, out var finish)) continue;
                // The authoring joints include the carousel, tray, gun and
                // turret. The bulkheads and fixed stowage are on the hull.
                Display(section.transform, pair.Key, section.sharedMesh, new[] { metal[(int)finish] }, Vector3.zero);
            }
            var ring = view.Rig["bone_turret"];
            HullDetails(hull, socket);
            BasketDetails(ring.joint);
        }

        internal void Show(bool present)
        {
            if (visible == present || failed || !view) return;
            if (present && parts.Count == 0)
            {
                try { Build(); }
                catch (System.Exception e)
                {
                    failed = true;
                    Dispose();
                    MelonLoader.MelonLogger.Warning("[Object-195] wreck interior unavailable: " + e.Message);
                    return;
                }
            }
            visible = present;
            foreach (var part in parts)
                if (part) part.SetActive(present);
        }

        internal void Dispose()
        {
            foreach (var part in parts) if (part) U.Destroy(part);
            foreach (var mesh in trim) if (mesh) U.Destroy(mesh);
            foreach (var mat in metal) if (mat) U.Destroy(mat);
            parts.Clear();
            trim.Clear();
        }

        // Batch the fixed and rotating details separately. All measurements
        // are in the rest frame of the turret pivot, with +Z toward the nose.
        sealed class Detail
        {
            readonly List<Vector3> vertices = new List<Vector3>();
            readonly List<int>[] groups = new List<int>[8];
            void Face(Finish m, Vector3 p, Vector3 q, Vector3 r, Vector3 s)
            {
                int n = vertices.Count;
                vertices.Add(p); vertices.Add(q); vertices.Add(r); vertices.Add(s);
                var list = groups[(int)m] ?? (groups[(int)m] = new List<int>());
                list.Add(n); list.Add(n + 1); list.Add(n + 2);
                list.Add(n); list.Add(n + 2); list.Add(n + 3);
            }
            public void Box(Finish m, Vector3 centre, Vector3 size, float yaw = 0)
            {
                var t = Quaternion.Euler(0, yaw, 0);
                var x = t * Vector3.right * (.5f * size.x);
                var y = Vector3.up * (.5f * size.y);
                var z = t * Vector3.forward * (.5f * size.z);
                void Pair(Vector3 a, Vector3 b, Vector3 c)
                {
                    Vector3 p = centre + a, q = centre - a;
                    Face(m, p-b-c, p+b-c, p+b+c, p-b+c);
                    Face(m, q-b-c, q-b+c, q+b+c, q+b-c);
                }
                Pair(x, y, z); Pair(y, z, x); Pair(z, x, y);
            }
            public void Rim(Finish m, float inner, float outer, float lo, float hi, int n = 64,
                            float from = 0, float span = 360, Vector3 offset = default)
            {
                var u = offset + Vector3.up * lo;
                var dy = Vector3.up * (hi - lo);
                Vector3 a = Radial(from);
                for (int i = 1; i <= n; i++)
                {
                    Vector3 b = Radial(from + span * i / n);
                    Vector3 p = u + a * inner, q = u + a * outer;
                    Vector3 r = u + b * outer, s = u + b * inner;
                    Face(m, p+dy, q+dy, r+dy, s+dy);
                    Face(m, p, s, r, q);
                    Face(m, q, r, r+dy, q+dy);
                    Face(m, s, p, p+dy, s+dy);
                    if (span < 360f && i == 1) Face(m, p, q, q+dy, p+dy);
                    if (span < 360f && i == n) Face(m, r, s, s+dy, r+dy);
                    a = b;
                }
            }
            public void Shard(Finish m, Vector3 origin, float size, float yaw)
            {
                var a = Radial(yaw) * size;
                var b = Radial(yaw+90) * (size*.48f);
                var u = Vector3.up * size;
                var p = origin - a*.84f;
                var r = origin + a;
                var back = p + u*.32f;
                var tip = r + u*.58f;
                Face(m, p-b*.56f, r-b, tip, back);
                Face(m, back, tip, r+b*.4f-a*.18f, p+b*.68f);
            }

            public void Stud(Finish m, Vector3 foot, float radius, float height)
            {
                Rim(m, .0001f, radius, 0f, height, 6, 0, 360, foot);
            }
            public void FinishMesh(WreckInterior owner, Transform frame, Vector3 offset, string name)
            {
                var mesh = new Mesh { name = "195 " + name };
                owner.trim.Add(mesh);
                mesh.SetVertices(vertices);
                var used = new List<Material>();
                for (int i = 0; i < groups.Length; i++)
                    if (groups[i] != null) used.Add(owner.metal[i]);
                mesh.subMeshCount = used.Count;
                int at = 0;
                for (int i = 0; i < groups.Length; i++)
                    if (groups[i] != null)
                    {
                        mesh.SetTriangles(groups[i], at++, false);
                    }
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                owner.Display(frame, name, mesh, used.ToArray(), offset);
            }
        }
        static Vector3 Radial(float angle) => Quaternion.Euler(0, angle, 0) * Vector3.forward;

        // Collapsed strips of plating among small piles of scale on the floor.
        // A local generator keeps the layout stable across AAR replays and
        // avoids touching Unity's random stream. These share the deck mesh.
        static void Scatter(Detail d)
        {
            var random = new System.Random(195);
            float Rand(float lo, float hi) => Mathf.Lerp(lo, hi, (float)random.NextDouble());
            for (int group = 0; group < 14; group++)
            {
                float yaw = Rand(0, 360);
                var centre = Radial(yaw) * Rand(.47f, .76f);
                int n = random.Next(8, 22);
                for (int j = 0; j < n; j++)
                {
                    var p = centre + Radial(Rand(0,360)) * Rand(.01f,.215f);
                    if (Mathf.Abs(p.x) > .805f || Mathf.Abs(p.z) > .915f ||
                        p.sqrMagnitude < .109f || Mathf.Abs(Mathf.Abs(p.z)-.605f)<.041f) continue;
                    float s = Rand(.008f,.038f);
                    p.y = -1.052f + .12f * s;
                    var mat = j%11==0 ? Finish.Grey : j%4==0 ? Finish.Plate : Finish.Soot;
                    d.Shard(mat,p,s,Rand(0,360));
                }
            }
            foreach (float a in new[] {36f, 85f, 194f, 256f, 344f})
            {
                var p = Radial(a) * .69f - Vector3.up * 1.049f;
                d.Shard(Finish.Rim,p,.076f, a+73);
                for (int i=0; i<6; i++)
                {
                    var q = p + Radial(a+109) * (.018f*i);
                    d.Box(Finish.Soot,q + Vector3.up*(.003f*i),new Vector3(.027f,.009f,.022f),a+109);
                }
            }
        }

        void HullDetails(Transform frame, Vector3 center)
        {
            var d = new Detail();
            // The roof opening is real. Keep the entire bore open to the
            // existing floor, with a machined step and a recessed rack of teeth.
            d.Rim(Finish.Soot, .986f, 1.074f, -.134f, .105f, 96);
            d.Rim(Finish.Plate, .959f, 1.075f, .056f, .113f, 96);
            d.Rim(Finish.Rim, .965f, .990f, .104f, .120f, 96);
            d.Rim(Finish.Rubber, 1.000f, 1.028f, .108f, .115f, 96);
            d.Rim(Finish.Rim, 1.032f, 1.071f, .107f, .118f, 96);
            d.Rim(Finish.Plate, .949f, .993f, -.123f, -.089f, 96);
            for (int i = 0; i < 112; i++)
            {
                float a = i * (360f / 112);
                Vector3 at = Radial(a) * .963f;
                if (i != 19 && i != 20 && i != 76) d.Box(i%7 == 2 ? Finish.Plate : Finish.Grey, at + Vector3.down * .024f,
                    new Vector3(.031f, .127f, .055f), a);
                if (i % 4 == 0)
                    d.Stud(Finish.Soot, Radial(a) * 1.053f + Vector3.up * .117f, .0135f, .008f);
            }

            // Structural floor at Y=.579. Low ribs and hatch bolting, with
            // fixed conduits leading out to the side bays. No second carousel.
            d.Box(Finish.Soot, new Vector3(0, -1.083f, .045f), new Vector3(2.07f, .024f, 2.19f));
            for (int i = -2; i <= 2; i++)
            {
                float x = i * .351f;
                d.Box(i%2 == 0 ? Finish.Plate : Finish.Soot, new Vector3(x, -1.061f, 0), new Vector3(.337f, .024f, 2.065f));
                foreach (int side in new[] {-1,1})
                {
                    d.Box(Finish.Grey, new Vector3(x, -1.043f, side * .605f), new Vector3(.276f, .014f, .039f));
                    for (int j = -1; j <= 1; j++)
                        d.Stud(Finish.Rim, new Vector3(x+side*.129f,-1.052f,j*.526f), .014f, .014f);
                }
            }
            d.Rim(Finish.Rubber, .146f, .294f, -1.05f, -1.034f, 36);
            d.Rim(Finish.Grey, .134f, .248f, -1.036f, -1.014f, 36);
            d.Rim(Finish.Soot, .024f, .135f, -1.045f, -1.029f, 36);
            d.Rim(Finish.Copper, .105f, .122f, -1.032f, -1.024f, 36);
            for (int i = 0; i < 10; i++)
                d.Stud(Finish.Bolt, Radial(36*i) * .203f - Vector3.up*1.018f, .017f, .016f);

            foreach (int s in new[] {-1,1})
            {
                // Cover the original painted sill between the floor pans
                // and the bulkheads. Carry the dark return round both ends.
                d.Box(Finish.Soot, new Vector3(.944f*s,-1.023f,0),new Vector3(.152f,.088f,2.116f));
                d.Box(Finish.Plate, new Vector3(.978f*s,-.958f,0),new Vector3(.087f,.106f,2.132f));
                d.Box(Finish.Soot, new Vector3(0,-1.016f,1.042f*s),new Vector3(1.758f,.077f,.086f));
                d.Box(Finish.Plate, new Vector3(0,-.945f,1.062f*s),new Vector3(1.931f,.095f,.065f));
                for (int j=-3; j<=3; j++)
                {
                    d.Stud(Finish.Grey,new Vector3(.903f*s,-.982f,j*.295f+.026f),.015f,.0135f);
                    if (j%2==0)
                        d.Shard(Finish.Rubber,new Vector3(.908f*s,-.98f,j*.295f-.053f),.038f,28*j);
                }
                d.Box(Finish.Plate, new Vector3(1.04f*s,-.563f,.063f),new Vector3(.071f,1.015f,2.24f));
                for(int j=-2;j<=2;j++)
                    d.Box(Finish.Grey,new Vector3(.994f*s,-.559f,j*.392f+.07f),new Vector3(.04f,.959f,.066f));
                for (int i = 0; i < 3; i++)
                {
                    float y = -.372f - i*.05f;
                    d.Box(i == 0 ? Finish.Copper : Finish.Rubber, new Vector3(.962f*s,y,.04f),new Vector3(.032f,.032f,2.18f));
                    for (int j=-1;j<=1;j++)
                        d.Box(Finish.Grey, new Vector3(.937f*s,y,.58f*j-.02f), new Vector3(.041f,.054f,.044f));
                }
            }
            for(int j=-2;j<=2;j++)
                d.Box(Finish.Plate,new Vector3(.366f*j,-.536f,-1.038f),new Vector3(.046f,.954f,.04f));
            Scatter(d);
            d.FinishMesh(this, frame, center, "turret well");
        }

        void BasketDetails(Transform frame)
        {
            // The original carousel, lift, tray and breech move on their own
            // joints. Only the fixed hangers and edge guards ride on the race.
            var d = new Detail();
            d.Rim(Finish.Plate, .864f, .964f, -.068f, -.011f, 96);
            d.Rim(Finish.Grey, .950f, .972f, -.055f, -.007f, 96);
            d.Rim(Finish.Soot, .881f, .950f, -.538f, -.485f, 80);
            d.Rim(Finish.Rim, .928f, .962f, -.523f, -.498f, 80);
            foreach (int a in new[] { 31, 90, 145, 215, 270, 329 })
            {
                Vector3 r = Radial(a);
                d.Box(Finish.Grey, r * .921f - Vector3.up*.279f, new Vector3(.073f,.477f,.052f), a);
                d.Box(Finish.Plate, r * .888f - Vector3.up*.279f, new Vector3(.026f,.455f,.058f), a);
                foreach (float y in new[] {-.085f,-.483f})
                {
                    d.Box(Finish.Enamel,r*.919f + Vector3.up*y,new Vector3(.144f,.048f,.090f),a);
                    foreach (int s in new[] { -1, 1 })
                    {
                        var p = r*.922f + Vector3.up*(y-.033f) + Radial(a+90) * (.051f*s);
                        d.Stud(Finish.Bolt, p, .013f, .012f);
                    }
                }
            }
            // The open hub is visible from below. The lower wear strips and
            // reinforcement ribs are inside the wreck's contact envelope.
            d.Rim(Finish.Plate, .830f, .944f, -1.043f, -.997f, 96);
            d.Rim(Finish.Rim, .919f, .954f, -1.032f, -1.013f, 96);
            d.Rim(Finish.Grey, .311f, .392f, -1.049f, -.992f, 64);
            d.Rim(Finish.Rubber, .294f, .329f, -1.056f, -.982f, 64);
            d.Rim(Finish.Copper, .303f, .324f, -1.059f, -1.054f, 64);
            for (int i=0; i<24; i++)
            {
                float a = i * 15;
                var r = Radial(a);
                d.Box(Finish.Plate,r*.606f-Vector3.up*1.034f,new Vector3(.046f,.039f,.473f),a);
                if (i != 2 && i != 12 && i != 13 && i != 21)
                    d.Box(Finish.Grey,r*.606f-Vector3.up*1.047f,new Vector3(.022f,.018f,.425f),a);
                else
                    d.Box(Finish.Soot,r*.451f-Vector3.up*1.047f,new Vector3(.021f,.017f,.114f),a+7);
                d.Stud(Finish.Rim, r*.884f-Vector3.up*1.055f, .021f, .016f);
                if (i%2==0) d.Stud(Finish.Bolt, r*.362f-Vector3.up*1.062f, .016f, .014f);
            }
            d.FinishMesh(this, frame, Vector3.zero, "basket hangers");
        }
    }
}
