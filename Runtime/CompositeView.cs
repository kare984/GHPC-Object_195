using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Kare.Object195
{
    internal sealed class CompositeView : MonoBehaviour
    {
        internal readonly Dictionary<string, MeshFilter> InteriorArt = new Dictionary<string, MeshFilter>();
        internal readonly Dictionary<string, MeshFilter> HitArt = new Dictionary<string, MeshFilter>();
        internal readonly Dictionary<string, Mesh> Query = new Dictionary<string, Mesh>();
        internal ExteriorRig Rig
        {
            get; private set;
        }
        internal bool CompositeBound;
        public bool Inspecting
        {
            get; private set;
        }
        readonly List<Material> palette = new List<Material>();
        readonly Dictionary<Color, Material> finishes = new Dictionary<Color, Material>();
        readonly List<Renderer> sections = new List<Renderer>();
        readonly Dictionary<Renderer, Material[]> exterior = new Dictionary<Renderer, Material[]>();
        readonly Dictionary<int, Material[]> veil = new Dictionary<int, Material[]>();
        readonly Dictionary<string, Transform> groups = new Dictionary<string, Transform>();
        int showingLayer = -1;
        Shader shader;
        Material Make(Shader shader, string name, Color tint, bool ghost)
        {
            var m = new Material(shader) { name = Rig.Variant.Key + "_" + name };
            palette.Add(m);
            if (!ghost)
                tint = new Color(tint.r * .84f, tint.g * .84f, tint.b * .84f, tint.a);
            m.color = tint;
            m.SetFloat("_Metallic", ghost ? 0f : .16f);
            m.SetFloat("_Glossiness", ghost ? .12f : .32f);
            if (tint.a < .999f)
            {
                m.SetFloat("_Mode", 2);
                m.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                m.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                m.SetInt("_ZWrite", 0);
                m.SetOverrideTag("RenderType", "Transparent");
                m.DisableKeyword("_ALPHATEST_ON");
                m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                m.EnableKeyword("_ALPHABLEND_ON");
                m.renderQueue = (int)RenderQueue.Transparent + (ghost ? 0 : 5);
            }
            // Preserve the collection colours under the dim lighting in the showcase.
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", tint.linear * (ghost ? .09f : .165f));
            return m;
        }

        internal static Color Tint(string name, bool composite)
        {
            if (composite) {
                int i=int.Parse(name.Substring("composite_armor_hull_01_".Length,2));
                if(name.Contains("steel"))return new Color(.40f,.58f,.66f);
                if(name.Contains("rubber"))return new Color(.20f,.30f,.34f);
                if(name.Contains("air_gap"))return new Color(.41f,.74f,.74f);
                return i%2==0 ? new Color(.73f,.64f,.50f) : new Color(.29f,.43f,.51f);
            }
            if(name.StartsWith("ex_era_"))return new Color(.85f,.38f,.19f);
            if(name.StartsWith("aps_round"))return new Color(.98f,.67f,.25f);
            if(name.StartsWith("ammo_")||name.StartsWith("reserve_")||name.StartsWith("spare_")) {
                if(name.Contains("rack")||name.Contains("box"))return new Color(.42f,.51f,.54f);
                return name.Contains("case")||name.Contains("body")?new Color(.94f,.65f,.29f):new Color(.88f,.43f,.16f);
            }
            if(name.StartsWith("fuel"))return new Color(.78f,.69f,.22f);
            if(name=="commander_xray"||name=="driver_xray"||name=="gunner_xray")return new Color(.52f,.77f,.39f);
            if(name.StartsWith("optic")||name.StartsWith("laser_warning")||name.StartsWith("camera"))return new Color(.26f,.71f,.96f);
            if(name.Contains("bulkhead")||name.StartsWith("firewall"))return new Color(.53f,.71f,.74f);
            if(name.Contains("2a42")||name.Contains("breech"))return new Color(.55f,.60f,.65f);
            if(name.StartsWith("engine"))return new Color(.68f,.52f,.42f);
            return new Color(.55f,.58f,.57f);
        }
        internal Transform Frame(string group)
        {
            if (groups.TryGetValue(group, out var t))
                return t;
            var joint = Rig[group];
            t = new GameObject("Sections " + group).transform;
            joint.Mount(t, Vector3.zero);
            groups.Add(group, t);
            return t;
        }
        internal MeshFilter Part(string name, string group, Vector3 pivot, Mesh display, Mesh hit, bool composite)
        {
            var go = new GameObject(name);
            go.transform.SetParent(Frame(group), false);
            go.transform.localPosition = pivot;
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = display;
            var r = go.AddComponent<MeshRenderer>();
            var tint = Tint(name, composite);
            // Per face, so the entire stack still reveals the modules behind it.
            if (composite)
            {
                tint.a = name.Contains("air_gap") ? .065f : name.Contains("steel") ? .245f : .135f;
            }
            if (!finishes.TryGetValue(tint, out var mat))
                finishes[tint] = mat = Make(shader, name, tint, false);
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.enabled = Inspecting;
            go.layer = Inspecting ? showingLayer : gameObject.layer;
            sections.Add(r);
            (composite ? HitArt : InteriorArt).Add(name, mf);
            Query.Add(name, hit);
            return mf;
        }
        public void Initialize(AssetSet.Model armor, AssetSet.Model inside, AssetSet.Model reactive, ExteriorRig rig, Func<AssetSet.Part, Mesh> load, Dictionary<string, Mesh> queries)
        {
            Rig = rig;
            shader = Shader.Find("Standard");
            var glass = Make(shader, "InspectionShell", new Color(.41f, .54f, .63f, .054f), true);
            // At this stage the hierarchy contains only exterior surfaces, including the flexible cover.
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                var materials = exterior[r] = r.sharedMaterials;
                if (!veil.ContainsKey(materials.Length))
                {
                    var v = veil[materials.Length] = new Material[materials.Length];
                    for (int i = 0; i < v.Length; i++)
                        v[i] = glass;
                }
            }
            foreach (var block in new[] { inside, armor, reactive })
                foreach (var p in block.parts)
                {
                    if (!rig.Includes(p.kit))
                        continue;
                    var display = load(p);
                    var pivot = new Vector3(p.pivot[0], p.pivot[1], p.pivot[2]);
                    Part(p.name, p.bone, pivot, display, queries[p.file], block == armor);
                }
        }
        public void SetNativeInspection(bool show, int layer)
        {
            if (show && (layer < 0 || layer > 31) || Inspecting == show && (!show || layer == showingLayer))
                return;
            Inspecting = show;
            showingLayer = show ? layer : -1;
            foreach (var r in sections)
                if (r)
                {
                    r.gameObject.layer = show ? layer : gameObject.layer;
                    r.enabled = show;
                }
            foreach (var pair in exterior)
                if (pair.Key)
                {
                    if(pair.Key.name=="spent_bustle"||pair.Key.name=="spent_feed")
                        pair.Key.forceRenderingOff=show;
                    pair.Key.sharedMaterials = show ? veil[pair.Value.Length] : pair.Value;
                    pair.Key.shadowCastingMode = show ? ShadowCastingMode.Off : ShadowCastingMode.On;
                }
        }
        void OnDestroy()
        {
            foreach (var mat in palette)
                if (mat)
                    Destroy(mat);
        }
    }
}
