using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using MelonLoader;
using UnityEngine;

namespace Kare.Object195
{
    internal sealed partial class AssetSet
    {
        // Atlas data stays in the vehicle's rest UVs through all animations.
        // The same mask is used by summer, autumn, whitewash and parade paint.
        readonly Dictionary<string, FinishMaps> relief = new Dictionary<string, FinishMaps>();
        FinishMaps Details(string key)
        {
            if (relief.TryGetValue(key, out var value))
                return value;
            try
            {
                if (!int.TryParse(key.Substring(0, 2), out var page)) throw new InvalidDataException(key);
                var loaded = FinishMaps.Read(page);
                var ao = new Texture2D(1024, 1024, TextureFormat.DXT1, 11, true);
                try
                {
                    ao.name = "Object-195 AO " + key;
                    ao.filterMode = FilterMode.Trilinear;
                    ao.anisoLevel = 8;
                    ao.wrapMode = TextureWrapMode.Repeat;
                    ao.LoadRawTextureData(loaded.occlusion);
                    ao.Apply(false, true);
                    textures.Add("occlusion/" + key, ao);
                }
                catch
                {
                    UnityEngine.Object.Destroy(ao);
                    throw;
                }
                loaded.ambient = ao;
                loaded.occlusion = null;
                value = loaded;
            }
            catch (Exception ex)
            {
                MelonLogger.Warning("[Object-195] Base surface retained for " + key + " (" + ex.Message + ")");
            }
            return relief[key] = value;
        }
    }

    internal sealed class FinishMaps
    {
        // Colour blocks start at 1024 squared, normal and gloss blocks at
        // 512 squared. Each of the last three colour mips owns a full byte.
        const int LayerSize = 699053;
        const int AmbientSize = 699064;
        readonly byte[] wear = new byte[LayerSize];
        internal byte[] occlusion = new byte[AmbientSize];
        internal Texture2D ambient;

        internal static FinishMaps Read(int page)
        {
            using (var src = typeof(FinishMaps).Assembly.GetManifestResourceStream("finish195.bin"))
            using (var file = new BinaryReader(src ?? throw new FileNotFoundException("finish195.bin")))
            {
                if (file.ReadInt32() != 0x39315450) throw new InvalidDataException("finish header");
                while (src.Position < src.Length)
                {
                    int id = file.ReadInt32(), length = file.ReadInt32();
                    if (length < 32 || length > 1600000 || length > src.Length - src.Position)
                        throw new InvalidDataException("finish page");
                    if (id != page)
                    {
                        src.Seek(length, SeekOrigin.Current);
                        continue;
                    }
                    var result = new FinishMaps();
                    using (var chunk = new MemoryStream(file.ReadBytes(length), false))
                    using (var input = new GZipStream(chunk, CompressionMode.Decompress))
                    {
                        Fill(input, result.wear);
                        Fill(input, result.occlusion);
                        if (input.ReadByte() != -1) throw new InvalidDataException("finish length");
                    }
                    return result;
                }
            }
            throw new InvalidDataException("missing finish page " + page);
        }

        static void Fill(Stream source, byte[] bytes)
        {
            int read;
            for (int n = 0; n < bytes.Length; n += read)
            {
                read = source.Read(bytes, n, bytes.Length - n);
                if (read <= 0) throw new EndOfStreamException();
            }
        }

        static int Bound(int n, int upper) => n < 0 ? 0 : n > upper ? upper : n;
        static int Word(byte[] a, int i) => a[i] | (a[i + 1] << 8);
        static void Set(byte[] a, int i, int value)
        {
            a[i] = (byte)value;
            a[i + 1] = (byte)(value >> 8);
        }
        static int Rgb(int r, int g, int b) =>
            ((Bound(r * 31 + 127, 7905) / 255) << 11) |
            ((Bound(g * 63 + 127, 16065) / 255) << 5) |
            (Bound(b * 31 + 127, 7905) / 255);

        static int Mix(int a, int b, int blend) => (a * (256 - blend) + b * blend + 128) >> 8;

        // Change DXT endpoints, retaining the four full-resolution selectors.
        // Source blocks were baked opaque. Endpoint order must stay descending.
        static void RemapBlock(byte[] d, int i, int a, int b)
        {
            if (a < b)
            {
                int temp = a; a = b; b = temp;
                d[i+4] ^= 85; d[i+5] ^= 85; d[i+6] ^= 85; d[i+7] ^= 85;
            }
            else if (a == b)
                d[i+4] = d[i+5] = d[i+6] = d[i+7] = 0;
            Set(d, i, a);
            Set(d, i+2, b);
        }


        // One lookup for the active finish. No 4K decompression, no per-vehicle
        // copies and no tint applied to lenses, tyres, canvas or stencilled text.
        static int liveCoat = -1;
        static ushort[] palette;
        static ushort[] Lookup(int coat, ushort[] source)
        {
            if (coat == liveCoat) return palette;
            var map = palette ?? new ushort[16 * 65536];
            bool winter = coat == 3, parade = coat == 2 || coat == 4;
            for (int code = 0; code < 65536; code++)
            {
                int u = (code >> 11) * 255 / 31, v = ((code >> 5) & 63) * 255 / 63, w = (code & 31) * 255 / 31;
                int tint = source == null ? code : source[code];
                int r = (tint >> 11) * 255 / 31, g = ((tint >> 5) & 63) * 255 / 63, b = (tint & 31) * 255 / 31;
                // Original light lettering, the vermilion and amber parade
                // emblems, true black, glass and bare metal stay untouched.
                bool paint = winter ? (v > 29 && Math.Abs(v-u) < 34 && Math.Abs(v-w) < 47) :
                    (v > 27 && v < 140 && u < v + 14 && w + 3 < v && v - w < 78);
                map[code] = (ushort)code;
                for (int j = 1; j < 16; j++)
                {
                    int pos = (j << 16) + code;
                    if (!paint) { map[pos] = (ushort)code; continue; }
                    // 1 = optics housings/tubes, 2 = fittings, 3..5 = plates,
                    // 7 = castings. Only rolled plates vary with broad exposure.
                    int tone = j == 2 ? -3 : j == 7 ? -2 : j >= 3 && j <= 5 ? (j-4) * (winter ? 2 : 1) : 0;
                    int scale = winter ? 251 : coat == 1 ? 228 : parade ? 237 : 235;
                    int ar = ((r * scale + 127) >> 8) + tone;
                    int ag = ((g * scale + 127) >> 8) + tone;
                    int ab = ((b * scale + 127) >> 8) + tone;
                    if (coat == 1) { ar -= 2; ag += 1; ab -= 2; }
                    if (j >= 8 && j < 12)
                    {
                        // Ochre road film collects on low metal and in recesses.
                        int dust = (j - 8) * 15 + 35;
                        if (parade) dust /= 2;
                        ar = Mix(ar, 105, dust);
                        ag = Mix(ag, 88, dust);
                        ab = Mix(ab, 65, dust);
                    }
                    if (j >= 12)
                    {
                        // Flecks of dark primer, interrupted by bare rubbed steel.
                        int rub = j - 12;
                        int amount = parade ? 35 + rub * 5 : winter ? 54 + rub * 15 : 58 + rub * 9;
                        int edge = rub == 0 ? 38 : rub == 1 ? 59 : rub == 2 ? 87 : 122;
                        ar = Mix(ar, edge + 3, amount);
                        ag = Mix(ag, edge, amount);
                        ab = Mix(ab, edge - 9, amount);
                    }
                    map[pos] = (ushort)Rgb(ar, ag, ab);
                }
            }
            liveCoat = coat;
            return palette = map;
        }

        internal void Colour(byte[] bytes, int coat, ushort[] tint)
        {
            // Parade_05c is already tinted by the vector emblem compiler.
            var map = tint == null && coat == 2 ? Lookup(4, null) : Lookup(coat, tint);
            int pixels = 0;
            for (int p = 0; p < bytes.Length; p += 8)
            {
                int mask = (wear[pixels >> 1] >> ((pixels & 1) << 2)) & 15;
                pixels += p >= bytes.Length-24 ? 2 : 1;
                if (mask == 0) continue;
                int offset = mask << 16;
                int a = map[offset | Word(bytes, p)];
                int b = map[offset | Word(bytes, p+2)];
                RemapBlock(bytes, p, a, b);
            }
        }


        static readonly int[] alphaSelectors = BuildAlphaTable();
        static int[] BuildAlphaTable()
        {
            var table = new int[512];
            for (int i = 0; i < table.Length; i++)
                for (int pixel = 0; pixel < 4; pixel++)
                {
                    int c = (i >> (pixel*2)) & 3;
                    // DXT1 endpoints and the two thirds -> BC3 alpha selectors.
                    int index = c < 2 ? c : i < 256 ? (c == 2 ? 3 : 6) : (c == 2 ? 4 : 5);
                    table[i] |= index << (pixel * 3);
                }
            return table;
        }

        static uint Hash(uint n)
        {
            unchecked
            {
                n = (n ^ (n >> 16)) * 0x7feb352du;
                n = (n ^ (n >> 15)) * 0x846ca68bu;
                return n ^ (n >> 16);
            }
        }

        int Surface(int block)
        {
            // 2K detail mips start one level below the 4K colour texture.
            int index = block + 1024*1024 + Math.Max(0, block - 349524);
            return (wear[index >> 1] >> ((index & 1) << 2)) & 15;
        }

        internal byte[] Normal(byte[] src)
        {
            // GHPC's native normal samples have white R and tangent X in A,
            // Y in G. Convert the artist's RGB normals to AG block-by-block.
            // Preserve the form and soft reflections of intact paint.
            var result = new byte[src.Length * 2];
            int w = 512, first = 0;
            for (int p = 0, block = 0; p < src.Length; p += 8, block++)
            {
                if (block - first == w*w)
                {
                    first = block;
                    w = Math.Max(1, w >> 1);
                }
                int i = p*2;
                int a = Word(src, p), b = Word(src, p+2);
                int x0 = ((a >> 11) * 255 + 15) / 31, x1 = ((b >> 11) * 255 + 15) / 31;
                int y0 = (a >> 5) & 63, y1 = (b >> 5) & 63;
                int mask = Surface(block);
                uint selector = (uint)(Word(src, p+4) | (Word(src, p+6) << 16));
                uint sx = selector, sy = selector;
                // Keep the artist normals of enamel plates, sight housings,
                // antenna feet and tubes. Grain belongs to casting and nicks,
                // never a pattern over every painted panel.
                if ((mask == 7 || mask >= 12) && w >= 256 &&
                    Math.Abs(x0-x1)<16 && Math.Abs(y0-y1)<4 &&
                    Math.Abs(x0-128)<28 && Math.Abs(y0-32)<7)
                {
                    uint seed = Hash((uint)(block+883));
                    int gain = (mask >= 12 ? 7 : 5) * w / 512;
                    int x = (x0+x1)/2, y = (y0+y1)/2;
                    x0 = x + gain; x1 = x - gain;
                    y0 = y + (gain+1)/4; y1 = y - (gain+1)/4;
                    sx = seed;
                    sy = Hash(seed ^ 0x9e3779b9U);
                }
                x0 = Bound(x0,255); x1 = Bound(x1,255);
                y0 = Bound(y0,63); y1 = Bound(y1,63);
                result[i] = (byte)x0; result[i+1] = (byte)x1;
                int alt = x0 > x1 ? 0 : 256;
                for (int t = 0; t < 2; t++)
                {
                    int word = alphaSelectors[alt | (int)(sx&255)] |
                        (alphaSelectors[alt | (int)((sx>>8)&255)] << 12);
                    int k = i+2+t*3;
                    result[k] = (byte)word;
                    result[k+1] = (byte)(word>>8);
                    result[k+2] = (byte)(word>>16);
                    sx >>= 16;
                }
                Set(result,i+8,0xf800 | (y0<<5) | (y0>>1));
                Set(result,i+10,0xf800 | (y1<<5) | (y1>>1));
                Set(result,i+12,(int)sy);
                Set(result,i+14,(int)(sy>>16));
            }
            return result;
        }

        // Both GHPC VehicleShader and the Standard fallback use RGB metal
        // with smoothness in alpha. Worn steel takes a sharper highlight than
        // enamel, chalk and dirt. Leave non-paint BC3 selectors unchanged.
        internal void Gloss(byte[] data, int coat)
        {
            int finish = coat == 2 ? 9 : coat == 3 ? -12 : coat == 1 ? 1 : -2;
            for (int i = 0; i < data.Length; i += 16)
            {
                int k = Surface(i >> 4);
                if (k == 0) continue;
                int shift = k == 1 ? finish - 4 : k == 2 ? finish + 6 : k == 7 ? finish - 7 :
                    k < 8 ? finish + k - 4 : k < 12 ? -11 - (k-8)*4 : 9 + (k-12)*8;
                int a = data[i], b = data[i+1];
                int u = Bound(a + shift, 223);
                int v = Bound(b + shift, 223);
                if (u < 15) u = 15;
                if (v < 15) v = 15;
                if (a > b && u == v)
                {
                    if (u < 223) u++; else v--;
                }
                data[i] = (byte)u;
                data[i+1] = (byte)v;
                int steel = k < 12 ? 0 : (k-12)*17;
                int p = Word(data,i+8), q = Word(data,i+10);
                int factor = k >= 12 ? 165 : k >= 8 ? 38 : k == 2 ? 186 : k == 1 ? 136 : coat == 3 ? 47 : 87;
                int hi = ((p >> 11) * 8 * factor >> 8) + steel;
                int lo = ((q >> 11) * 8 * factor >> 8) + steel;
                RemapBlock(data, i+8, Rgb(hi,hi,hi), Rgb(lo,lo,lo));
            }
        }
    }
}
