using System.Collections.Generic;
using Reticle;
using UnityEngine;

namespace Kare.Object195
{
    internal static class SosnaDisplay
    {
        // The reticle is monochrome. Cache only its alpha coverage and tint
        // it at draw time. Limit reuse by pixel count as well as number of stops.
        static readonly List<(string name, float angle, Texture2D mask)> cache =
            new List<(string, float, Texture2D)>(18);
        const int MaxPixels = 96 * 1024 * 1024;
        internal static readonly string[] digits =
        {
            "11111100011000110001100011000111111",
            "00100011000010000100001000010001110",
            "11111000010000111111100001000011111",
            "11111000010000101111000010000111111",
            "10001100011000111111000010000100001",
            "11111100001000011111000010000111111",
            "11111100001000011111100011000111111",
            "11111000010001000100010000100001000",
            "11111100011000111111100011000111111",
            "11111100011000111111000010000111111"
        };
        internal static float Scale(bool day, float fov, int height)
        {
            return day ? height / (2000f * Mathf.Tan(fov * Mathf.Deg2Rad * .5f)) : height / 182f;
        }

        static IEnumerable<ReticleTree.Line> Lines(ReticleTree.TransformElement element)
        {
            if (element is ReticleTree.Line line)
                yield return line;
            if (element is ReticleTree.GroupBase group)
                foreach (var child in group.elements)
                    foreach (var stroke in Lines(child))
                        yield return stroke;
        }

        static readonly Color32 DayInk = new Color32(8, 8, 8, 255);
        static readonly Color32 LitInk = new Color32(255, 74, 43, 250);
        static Texture2D Raster(ReticleSO tree, bool day, float fov, int width, int height)
        {
            var pixels = new byte[width * height];
            float scale = Scale(day, fov, height);
            foreach (var plane in tree.planes)
                foreach (var element in plane.elements)
                    foreach (var stroke in Lines(element))
                    {
                        if (!day && (Mathf.Abs(stroke.position.x) > 80 || Mathf.Abs(stroke.position.y) > 50))
                            continue; // Outer framing follows the original screen aperture, not angular zoom.
                        Vector2 centre = new Vector2(width * .5f + stroke.position.x * scale, height * .5f - stroke.position.y * scale);
                        float angle = stroke.rotation.DEGS * Mathf.Deg2Rad;
                        Vector2 extent = new Vector2(Mathf.Cos(angle), -Mathf.Sin(angle)) * stroke.length.MRADS * scale * .5f;
                        Vector2 a = centre - extent, b = centre + extent;
                        float radius = Mathf.Max(.8f, stroke.thickness.MRADS * scale * .5f);
                        if (Mathf.Max(a.x, b.x) + radius < 0 || Mathf.Min(a.x, b.x) - radius > width || Mathf.Max(a.y, b.y) + radius < 0 || Mathf.Min(a.y, b.y) - radius > height)
                            continue;
                        int steps = Mathf.Clamp(Mathf.CeilToInt((b - a).magnitude * 1.5f), 1, 16000), reach = Mathf.CeilToInt(radius + .5f);
                        for (int i = 0; i <= steps; i++)
                        {
                            Vector2 p = Vector2.Lerp(a, b, i / (float)steps);
                            int px = Mathf.RoundToInt(p.x), py = Mathf.RoundToInt(p.y);
                            for (int y = Mathf.Max(0, py - reach); y <= Mathf.Min(height - 1, py + reach); y++)
                                for (int x = Mathf.Max(0, px - reach); x <= Mathf.Min(width - 1, px + reach); x++)
                                {
                                    float coverage = Mathf.Clamp01(radius + .5f - Vector2.Distance(new Vector2(x, y), p));
                                    int index = y * width + x;
                                    byte alpha = (byte)(coverage * 255);
                                    if (alpha > pixels[index])
                                        pixels[index] = alpha;
                                }
                        }
                    }

            var texture = new Texture2D(width, height, TextureFormat.Alpha8, false)
            {
                name = tree.name + " screen reticle",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            texture.LoadRawTextureData(pixels);
            texture.Apply(false, true);
            return texture;
        }

        internal static void Draw(ReticleSO tree, bool day, float fov, float range, bool valid, bool showRange = true, bool lit = false)
        {
            if (tree == null)
                return;
            string name = tree.name;
            float angle = day ? fov : 0;
            int w = Screen.width, h = Screen.height;
            Texture2D texture = null;
            for (int i = cache.Count - 1; i >= 0; i--)
            {
                var entry = cache[i];
                if (!entry.mask || entry.mask.width != w || entry.mask.height != h)
                {
                    if (entry.mask)
                        Object.Destroy(entry.mask);
                    cache.RemoveAt(i);
                    continue;
                }
                if (entry.angle != angle || entry.name != name)
                    continue;
                texture = entry.mask;
                if (i != cache.Count - 1)
                {
                    cache.RemoveAt(i);
                    cache.Add(entry);
                }
                break;
            }
            if (!texture)
            {
                while (cache.Count > 0 && (cache.Count >= 18 || (cache.Count + 1L) * w * h > MaxPixels))
                {
                    Object.Destroy(cache[0].mask);
                    cache.RemoveAt(0);
                }
                texture = Raster(tree, day, fov, w, h);
                cache.Add((name, angle, texture));
            }

            // Tint cached coverage only. The scope mask, panel, and thermal
            // channel retain their own colours when the player toggles the light.
            Color ink = day ? (Color)(lit ? LitInk : DayInk) : Color.white;
            SosnaHud.DrawOriginalReticle(texture, ink);
            if (!showRange)
                return;
            var items = SosnaHud.Preview;
            items.Add(new SosnaHud.DrawItem { Rect = new Rect(Screen.width * .57f, Screen.height * .79f, Screen.width * .16f, Screen.height * .055f), Text = valid ? Mathf.RoundToInt(range).ToString("0000") + " m" : "---- m", FontSize = Mathf.Max(18, Screen.height / 58), Color = day ? new Color(1, .18f, .16f) : Color.white });
        }
    }
}
