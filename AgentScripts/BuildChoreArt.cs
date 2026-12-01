using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Illustrated sprites for the chore mini-games (Assets/Resources/UI/ChoreArt.png), drawn from signed-distance shapes in
/// the game's cartoon style: navy outline, soft top-light shading, highlights. Run:
///   unity command script run --file AgentScripts/BuildChoreArt.cs --entry BuildChoreArt.All
/// Sprites drawn in greys are tinted at runtime (blade dull→shiny, bells, coins, chain links).
/// Shapes are authored in "units" and rendered at 2 px per unit.
/// </summary>
public static class BuildChoreArt
{
    const string Path = "Assets/Resources/UI/ChoreArt.png";
    const int W = 2048, H = 2048, PX = 2;
    const float Outline = 3.5f;                      // units
    static readonly Color Navy = Hex("14112a");
    static Color[] px;
    static readonly List<(string name, RectInt r)> rects = new List<(string, RectInt)>();
    static int penX, penY, rowH;

    static Color Hex(string h) { ColorUtility.TryParseHtmlString("#" + h, out var c); return c; }

    // a layer: distance function in units (y up) + colour; shade = top-light gradient; outline = include in the navy outline
    struct L
    {
        public Func<Vector2, float> sd; public Color c; public bool shade; public bool outline;
        public L(Func<Vector2, float> s, Color col, bool sh = true, bool ol = true) { sd = s; c = col; shade = sh; outline = ol; }
    }

    static L F(Func<Vector2, float> s, string hex, bool shade = true) => new L(s, Hex(hex), shade);
    static L Hi(Func<Vector2, float> s, float alpha = 0.55f) => new L(s, new Color(1, 1, 1, alpha), false, false);   // highlight, no outline
    static L Dk(Func<Vector2, float> s, string hex) => new L(s, Hex(hex), false, false);                            // inner detail, no outline

    public static string All()
    {
        px = new Color[W * H];
        rects.Clear(); penX = penY = 0; rowH = 0;
        foreach (var (name, w, h, layers) in Sprites().OrderByDescending(s => s.Item3)) Draw(name, w, h, layers);   // tallest first: tight shelves
        var tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
        tex.SetPixels(px); tex.Apply();
        File.WriteAllBytes(Path, tex.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(Path, ImportAssetOptions.ForceSynchronousImport);
        var ti = (TextureImporter)AssetImporter.GetAtPath(Path);
        ti.textureType = TextureImporterType.Sprite;
        ti.spriteImportMode = SpriteImportMode.Multiple;
        ti.mipmapEnabled = false; ti.alphaIsTransparency = true; ti.filterMode = FilterMode.Bilinear;
        ti.wrapMode = TextureWrapMode.Clamp; ti.textureCompression = TextureImporterCompression.Uncompressed;
#pragma warning disable 618
        ti.spritesheet = rects.Select(s => new SpriteMetaData
        {
            name = s.name, rect = new Rect(s.r.x, s.r.y, s.r.width, s.r.height), alignment = (int)SpriteAlignment.Center, pivot = new Vector2(0.5f, 0.5f)
        }).ToArray();
#pragma warning restore 618
        ti.SaveAndReimport();
        return $"chore art: {rects.Count} sprites, atlas filled to y={penY + rowH}";
    }

    static void Draw(string name, float wu, float hu, L[] layers)
    {
        int pad = 4;
        int w = Mathf.CeilToInt(wu * PX) + pad * 2, h = Mathf.CeilToInt(hu * PX) + pad * 2;
        if (penX + w > W) { penX = 0; penY += rowH + 2; rowH = 0; }
        if (penY + h > H) throw new Exception("atlas full at " + name);
        int ox = penX, oy = penY;
        penX += w + 2; rowH = Mathf.Max(rowH, h);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                var p = new Vector2((x - pad + 0.5f) / PX, (y - pad + 0.5f) / PX);
                float du = float.MaxValue;
                foreach (var l in layers) if (l.outline) du = Mathf.Min(du, l.sd(p));
                var col = new Color(Navy.r, Navy.g, Navy.b, Mathf.Clamp01(0.5f - (du - Outline) * PX));
                foreach (var l in layers)
                {
                    float a = Mathf.Clamp01(0.5f - l.sd(p) * PX) * l.c.a;
                    if (a <= 0) continue;
                    var c = l.c;
                    if (l.shade)
                    {
                        float t = Mathf.Clamp01(p.y / Mathf.Max(1f, hu));
                        float k = Mathf.Lerp(0.82f, 1.06f, t);
                        c = new Color(Mathf.Clamp01(c.r * k), Mathf.Clamp01(c.g * k), Mathf.Clamp01(c.b * k), c.a);
                    }
                    float outA = a + col.a * (1 - a);
                    var rgb = (new Vector3(c.r, c.g, c.b) * a + new Vector3(col.r, col.g, col.b) * col.a * (1 - a)) / Mathf.Max(outA, 1e-5f);
                    col = new Color(rgb.x, rgb.y, rgb.z, outA);
                }
                px[(oy + y) * W + ox + x] = col;
            }
        rects.Add((name, new RectInt(ox, oy, w, h)));
    }

    // ------------------------------------------------------------------ SDF primitives (units, y up)
    static Func<Vector2, float> Box(float cx, float cy, float hw, float hh, float r = 0) => p =>
    {
        var q = new Vector2(Mathf.Abs(p.x - cx), Mathf.Abs(p.y - cy)) - new Vector2(hw, hh) + new Vector2(r, r);
        return new Vector2(Mathf.Max(q.x, 0), Mathf.Max(q.y, 0)).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0) - r;
    };
    static Func<Vector2, float> Circ(float cx, float cy, float r) => p => (p - new Vector2(cx, cy)).magnitude - r;
    static Func<Vector2, float> Ell(float cx, float cy, float rx, float ry) => p =>
    {
        var q = new Vector2((p.x - cx) / rx, (p.y - cy) / ry);
        return (q.magnitude - 1f) * Mathf.Min(rx, ry);
    };
    static Func<Vector2, float> Seg(float ax, float ay, float bx, float by, float r) => p =>
    {
        var a = new Vector2(ax, ay); var b = new Vector2(bx, by); var pa = p - a; var ba = b - a;
        float h = Mathf.Clamp01(Vector2.Dot(pa, ba) / Mathf.Max(1e-6f, ba.sqrMagnitude));
        return (pa - ba * h).magnitude - r;
    };
    static Func<Vector2, float> Poly(params float[] xy)
    {
        var v = new Vector2[xy.Length / 2];
        for (int i = 0; i < v.Length; i++) v[i] = new Vector2(xy[2 * i], xy[2 * i + 1]);
        return p =>
        {
            float d = (p - v[0]).sqrMagnitude; float s = 1;
            for (int i = 0, j = v.Length - 1; i < v.Length; j = i, i++)
            {
                var e = v[j] - v[i]; var w = p - v[i];
                var b = w - e * Mathf.Clamp01(Vector2.Dot(w, e) / e.sqrMagnitude);
                d = Mathf.Min(d, b.sqrMagnitude);
                bool c1 = p.y >= v[i].y, c2 = p.y < v[j].y, c3 = e.x * w.y > e.y * w.x;
                if ((c1 && c2 && c3) || (!c1 && !c2 && !c3)) s = -s;
            }
            return s * Mathf.Sqrt(d);
        };
    }
    static Func<Vector2, float> Round(Func<Vector2, float> f, float r) => p => f(p) - r;
    static Func<Vector2, float> U(params Func<Vector2, float>[] fs) => p => { float m = float.MaxValue; foreach (var f in fs) m = Mathf.Min(m, f(p)); return m; };
    static Func<Vector2, float> Sub(Func<Vector2, float> a, Func<Vector2, float> b) => p => Mathf.Max(a(p), -b(p));
    static Func<Vector2, float> Inter(Func<Vector2, float> a, Func<Vector2, float> b) => p => Mathf.Max(a(p), b(p));
    static Func<Vector2, float> Ring(float cx, float cy, float r, float w) => p => Mathf.Abs((p - new Vector2(cx, cy)).magnitude - r) - w;
    static Func<Vector2, float> Rot(Func<Vector2, float> f, float cx, float cy, float deg) => p =>
    {
        float a = -deg * Mathf.Deg2Rad; var q = p - new Vector2(cx, cy);
        return f(new Vector2(cx + q.x * Mathf.Cos(a) - q.y * Mathf.Sin(a), cy + q.x * Mathf.Sin(a) + q.y * Mathf.Cos(a)));
    };
    /// <summary>Lens-shaped leaf of length len and half-width wid, pointing up, rotated by deg (clockwise) about its centre.</summary>
    static Func<Vector2, float> Leaf(float cx, float cy, float len, float wid, float deg)
    {
        float R = (len * len / 4f + wid * wid) / (2f * wid);
        return Rot(Inter(Circ(cx + (R - wid), cy, R), Circ(cx - (R - wid), cy, R)), cx, cy, deg);
    }
    static Func<Vector2, float> Flame(float cx, float by, float w, float h) =>
        U(Circ(cx, by + w * 0.5f, w * 0.5f), Poly(cx - w * 0.5f, by + w * 0.5f, cx + w * 0.5f, by + w * 0.5f, cx + w * 0.08f, by + h, cx - w * 0.04f, by + h));

    // ------------------------------------------------------------------ the sprites
    static IEnumerable<(string, float, float, L[])> Sprites()
    {
        // --- Water the Herbs
        yield return ("pot", 90, 72, new[]
        {
            F(Round(Poly(14, 2, 76, 2, 82, 54, 8, 54), 3), "b8623a"),
            F(Box(45, 58, 44, 11, 4), "d47a4a"),
            Hi(Box(45, 63, 38, 3, 2), 0.35f),
            Dk(Box(45, 22, 26, 2.5f, 2), "9c4f2d"),
            Dk(Box(45, 48, 34, 3, 2), "5a3a22"),
        });
        var leaves = new List<L>();
        leaves.Add(F(U(Seg(50, 4, 50, 46, 2.5f), Seg(50, 30, 30, 52, 2f), Seg(50, 30, 70, 54, 2f)), "4b8a32"));
        foreach (var (x, y, len, wid, deg, col) in new[]
                 {
                     (26f, 58f, 34f, 13f, 45f, "4fae46"), (74f, 60f, 34f, 13f, -45f, "4fae46"), (50f, 74f, 38f, 14f, 0f, "62c255"),
                     (34f, 82f, 30f, 11f, 30f, "6fd15e"), (66f, 84f, 30f, 11f, -30f, "6fd15e"), (50f, 46f, 30f, 12f, 90f, "3f9a3a"),
                     (20f, 40f, 26f, 10f, 70f, "3f9a3a"), (80f, 40f, 26f, 10f, -70f, "3f9a3a"),
                 })
            leaves.Add(F(Leaf(x, y, len, wid, deg), col));
        leaves.Add(Hi(Seg(48, 66, 50, 86, 1.2f), 0.5f));
        leaves.Add(F(Circ(38, 92, 4), "b48ee0")); leaves.Add(F(Circ(60, 95, 4), "b48ee0"));
        yield return ("herb", 100, 100, leaves.ToArray());
        yield return ("can", 110, 80, new[]
        {
            F(Seg(70, 52, 104, 74, 4), "5f9dd6"),
            F(Round(Poly(14, 6, 72, 6, 76, 56, 10, 56), 4), "4d8fd1"),
            F(U(Sub(Circ(40, 60, 22), Circ(40, 60, 15)), Box(40, 60, 1, 1)), "3a6fa8"),
            Hi(Box(24, 32, 4, 20, 3), 0.35f),
            F(Box(104, 74, 7, 5, 2), "3a6fa8"),
        });

        // --- Stir the Stew (top view)
        yield return ("cauldron", 128, 128, new[]
        {
            F(Box(4, 64, 8, 14, 5), "2f2e38"), F(Box(124, 64, 8, 14, 5), "2f2e38"),
            F(Circ(64, 64, 60), "34333e"),
            F(Ring(64, 64, 55, 4), "5d5c6c"),
            Dk(Circ(64, 64, 51), "1d1c24"),
            Hi(Inter(Ring(64, 64, 56, 2), Box(40, 96, 40, 30)), 0.45f),
        });
        yield return ("stew", 128, 128, new[]
        {
            F(Circ(64, 64, 62), "a8622c", false),
            Dk(Circ(64, 64, 62), "a8622c"),
            Dk(Circ(40, 84, 9), "bf7a3c"), Dk(Circ(84, 40, 7), "bf7a3c"), Dk(Circ(90, 88, 5), "c98a46"), Dk(Circ(30, 40, 6), "c98a46"),
            Hi(Circ(42, 87, 3), 0.5f), Hi(Circ(86, 42, 2.5f), 0.5f),
            Dk(Leaf(70, 70, 16, 6, 30), "5fae46"), Dk(Leaf(50, 30, 14, 5, -40), "5fae46"),
            Dk(Box(96, 62, 6, 6, 2), "f0dcae"), Dk(Box(30, 70, 5, 5, 2), "f0dcae"),
        });
        yield return ("swirl", 100, 100, new[]
        {
            Dk(Inter(Ring(50, 50, 40, 4), Box(50, 75, 50, 25)), "d3965a"),
            Dk(Inter(Ring(56, 50, 34, 4), Box(50, 25, 50, 25)), "d3965a"),
            Dk(Inter(Ring(50, 50, 28, 3.5f), Box(50, 75, 50, 25)), "d3965a"),
            Dk(Inter(Ring(56, 50, 22, 3.5f), Box(50, 25, 50, 25)), "d3965a"),
            Dk(Inter(Ring(50, 50, 16, 3), Box(50, 75, 50, 25)), "d3965a"),
        });
        yield return ("carrot", 50, 50, new[]
        {
            F(Circ(25, 25, 22), "f28a1e"), Dk(Ring(25, 25, 14, 1.5f), "ffb35c"), Dk(Circ(25, 25, 6), "ffb35c"), Hi(Circ(18, 32, 4), 0.4f),
        });
        yield return ("ladle", 80, 80, new[]
        {
            F(Seg(40, 40, 40, 78, 5), "a86b38"),
            F(Circ(40, 32, 24), "d39552"),
            Dk(Circ(40, 30, 17), "a86b38"),
            Hi(Circ(32, 40, 5), 0.45f),
        });

        // --- Sharpen the Sword
        yield return ("blade", 330, 40, new[]
        {
            F(Poly(0, 4, 296, 4, 330, 20, 296, 36, 0, 36), "e8ecf2"),
            Dk(Poly(0, 17, 290, 17, 306, 20, 290, 23, 0, 23), "aeb6c4"),
            Hi(Poly(4, 29, 294, 29, 318, 22, 296, 33, 4, 33), 0.8f),
        });
        yield return ("crossguard", 20, 100, new[]
        {
            F(Box(10, 50, 8, 48, 6), "f2b92e"), Hi(Box(7, 50, 2.5f, 40, 2), 0.5f), F(Circ(10, 50, 6), "e8343f"), Hi(Circ(8, 52, 2), 0.7f),
        });
        yield return ("grip", 56, 24, new[]
        {
            F(Box(28, 12, 27, 10, 5), "6b3f22"),
            Dk(U(Seg(8, 2, 16, 22, 1.5f), Seg(20, 2, 28, 22, 1.5f), Seg(32, 2, 40, 22, 1.5f), Seg(44, 2, 52, 22, 1.5f)), "4a2a14"),
            Hi(Box(28, 18, 22, 1.5f, 1), 0.3f),
        });
        yield return ("pommel", 26, 26, new[] { F(Circ(13, 13, 12), "f2b92e"), Hi(Circ(9, 17, 4), 0.6f) });
        yield return ("whetstone", 50, 64, new[]
        {
            F(Box(25, 32, 23, 30, 6), "8d8679"), Dk(Box(25, 54, 19, 5, 3), "a9a294"),
            Dk(Circ(14, 20, 2), "6f695e"), Dk(Circ(34, 30, 2.5f), "6f695e"), Dk(Circ(22, 40, 1.5f), "6f695e"), Dk(Circ(36, 14, 2), "6f695e"),
        });

        // --- Ring the Bells (grey, tinted at runtime)
        yield return ("bell", 100, 100, new[]
        {
            F(Sub(Ring(50, 88, 9, 3.5f), Box(50, 80, 12, 4)), "e6e6ea"),
            F(Round(Poly(24, 22, 76, 22, 68, 62, 60, 80, 40, 80, 32, 62), 5), "f2f2f5"),
            F(Ell(50, 20, 34, 8), "d8d8de"),
            F(Circ(50, 9, 8), "c9c9d0"),
            Dk(Box(50, 34, 24, 2.5f, 1), "c9c9d0"),
            Hi(Round(Poly(36, 30, 42, 30, 44, 70, 40, 70), 2), 0.6f),
        });

        // --- Light the Chandelier
        yield return ("chain", 20, 80, new[]
        {
            F(Ring(10, 10, 6, 2), "6a6a74"), F(Ring(10, 30, 6, 2), "84848e"), F(Ring(10, 50, 6, 2), "6a6a74"), F(Ring(10, 70, 6, 2), "84848e"),
        });
        yield return ("woodring", 310, 26, new[]
        {
            F(Box(155, 13, 150, 9, 8), "a8642e"), Dk(Box(155, 9, 146, 2, 1), "7a4a26"), Hi(Box(155, 18, 144, 2, 1), 0.35f),
            F(Box(14, 13, 10, 12, 4), "f2b92e"), F(Box(296, 13, 10, 12, 4), "f2b92e"), F(Box(155, 13, 10, 12, 4), "f2b92e"),
        });
        yield return ("hub", 40, 54, new[] { F(Round(Poly(8, 6, 32, 6, 26, 40, 14, 40), 3), "f2b92e"), F(Circ(20, 46, 7), "f2b92e"), Hi(Box(15, 24, 2, 14, 1), 0.5f) });
        yield return ("candle", 30, 80, new[]
        {
            F(Box(15, 38, 12, 36, 4), "f6eedb"),
            F(U(Circ(8, 70, 4), Box(8, 63, 3.5f, 8, 3), Circ(21, 72, 3.5f), Box(21, 66, 3, 7, 3)), "fffaf0"),
            Dk(Box(15, 4, 13, 3, 2), "e0c98c"),
            Hi(Box(9, 38, 2, 28, 1), 0.5f),
        });
        yield return ("flame", 40, 60, new[]
        {
            new L(Flame(20, 2, 36, 58), Hex("ff8a24"), false, true),
            Dk(Flame(20, 4, 26, 42), "ffc83d"),
            Dk(Flame(20, 6, 14, 24), "fff2b0"),
        });
        yield return ("torch", 30, 120, new[]
        {
            F(Round(Poly(11, 2, 19, 2, 21, 96, 9, 96), 2), "8c5a34"),
            F(Round(Poly(3, 96, 27, 96, 23, 116, 7, 116), 2), "3b3a46"),
            Dk(Box(15, 60, 6, 2, 1), "3b3a46"), Dk(Box(15, 30, 5.5f, 2, 1), "3b3a46"),
            Hi(Box(13, 50, 1.5f, 40, 1), 0.3f),
        });

        // --- Copy the Scroll
        yield return ("parchment", 230, 210, new[]
        {
            F(Box(115, 105, 100, 90, 4), "f1e2bd"),
            F(Box(115, 196, 112, 12, 11), "dcc48e"), F(Box(115, 14, 112, 12, 11), "dcc48e"),
            Dk(Box(115, 196, 104, 3, 2), "c9ad74"), Dk(Box(115, 14, 104, 3, 2), "c9ad74"),
            Hi(Box(115, 200, 100, 2.5f, 2), 0.45f),
            Dk(Circ(40, 60, 9), "ecd6a6"), Dk(Circ(180, 140, 12), "ecd6a6"),
        });
        yield return ("quill", 60, 90, new[]
        {
            F(Round(Poly(10, 6, 16, 12, 56, 86, 40, 88, 22, 50), 2), "ffffff"),
            Dk(Seg(12, 8, 50, 84, 1.3f), "b9b4c8"),
            Dk(U(Seg(30, 44, 40, 40, 0.8f), Seg(36, 56, 46, 52, 0.8f), Seg(42, 68, 51, 64, 0.8f)), "d8d4e4"),
            F(Poly(4, 0, 12, 8, 9, 11), "3b3a46"),
        });

        // --- Count the Coins (grey coin tinted gold / silver / copper)
        yield return ("coin", 64, 64, new[]
        {
            F(Circ(32, 32, 30), "dcdcdc"), Dk(Ring(32, 32, 23, 1.8f), "b0b0b0"),
            Dk(Round(Poly(StarPts(32, 31, 14, 6)), 1), "f4f4f4"),
            Hi(Inter(Ring(32, 32, 27, 2), Box(20, 46, 18, 16)), 0.7f),
        });
        yield return ("purse", 100, 110, new[]
        {
            F(Round(Poly(22, 64, 78, 64, 94, 30, 86, 8, 14, 8, 6, 30), 6), "8f5a33"),
            F(Round(Poly(30, 64, 70, 64, 82, 92, 18, 92), 4), "a96d3f"),
            F(Box(50, 66, 28, 4, 2), "e0c48c"),
            F(U(Seg(50, 66, 38, 50, 2), Seg(50, 66, 62, 50, 2)), "e0c48c"),
            Dk(Circ(50, 34, 11), "f2b92e"), Dk(Circ(50, 34, 6), "d39b1d"),
            Hi(Box(26, 36, 4, 18, 3), 0.25f),
        });

        // --- Pump the Bellows
        yield return ("bellows", 100, 70, new[]
        {
            F(Box(88, 35, 12, 6, 2), "3b3a46"),
            F(Round(Poly(10, 6, 76, 26, 76, 44, 10, 64), 3), "6b3f22"),
            Dk(U(Seg(26, 12, 26, 58, 1.5f), Seg(42, 17, 42, 53, 1.5f), Seg(58, 22, 58, 48, 1.5f)), "4a2a14"),
            F(Round(Poly(6, 54, 72, 40, 76, 46, 10, 68), 2), "a8642e"),
            F(Round(Poly(6, 16, 72, 30, 76, 24, 10, 2), 2), "a8642e"),
            F(Box(4, 35, 4, 14, 2), "8c5a34"),
        });
        yield return ("coals", 150, 30, new[]
        {
            F(U(Ell(20, 12, 18, 10), Ell(48, 14, 20, 12), Ell(80, 12, 22, 11), Ell(110, 14, 20, 12), Ell(134, 11, 15, 9), Ell(64, 22, 16, 8), Ell(98, 22, 14, 7)), "3a2a28"),
            Dk(U(Seg(40, 14, 54, 18, 1.5f), Seg(76, 10, 88, 14, 1.5f), Seg(104, 18, 116, 14, 1.5f), Seg(16, 10, 26, 14, 1.2f)), "ff8a24"),
            Dk(U(Circ(62, 22, 2.5f), Circ(96, 22, 2)), "ffc83d"),
        });

        // --- Oil the Chains
        yield return ("link", 40, 30, new[] { F(Sub(Ell(20, 15, 18, 13), Ell(20, 15, 9, 5)), "c8c8d0"), Hi(Inter(Ring(20, 15, 15, 2), Box(14, 24, 10, 6)), 0.6f) });
        yield return ("oilcan", 100, 80, new[]
        {
            F(Seg(56, 40, 96, 70, 3.5f), "c9922c"),
            F(Round(Poly(14, 4, 62, 4, 66, 46, 10, 46), 4), "e0a93a"),
            F(Round(Poly(22, 46, 54, 46, 44, 60, 32, 60), 3), "e0a93a"),
            F(Box(38, 64, 6, 5, 2), "3b3a46"),
            F(Sub(Ell(12, 26, 12, 16), Ell(12, 26, 6, 10)), "c9922c"),
            Hi(Box(24, 24, 4, 16, 3), 0.45f),
            Dk(Circ(98, 72, 3), "2f2a20"),
        });

        // --- Nail the Horseshoe
        yield return ("hoof", 190, 100, new[]
        {
            F(Ell(95, 50, 92, 48), "5a3a22"),
            Dk(Ell(95, 46, 70, 34), "7a5232"),
            Dk(Poly(95, 20, 120, 62, 95, 50, 70, 62), "4a2e1a"),
        });
        yield return ("horseshoe", 150, 80, new[]
        {
            F(Sub(Inter(Ell(75, 30, 72, 50), Box(75, 40, 80, 40)), Ell(75, 26, 46, 34)), "b9bec8"),
            Dk(U(Circ(14, 22, 2.5f), Circ(20, 46, 2.5f), Circ(38, 66, 2.5f), Circ(136, 22, 2.5f), Circ(130, 46, 2.5f), Circ(112, 66, 2.5f)), "3b3a46"),
            Hi(Inter(Ring(75, 30, 66, 2.5f), Box(75, 74, 40, 6)), 0.6f),
        });
        yield return ("nail", 26, 60, new[] { F(Poly(10, 46, 16, 46, 14, 2, 12, 2), "c3cad6"), F(Box(13, 52, 12, 6, 3), "d8dde6"), Hi(Box(9, 54, 5, 1.5f, 1), 0.7f) });
        yield return ("hammer", 50, 100, new[]
        {
            F(Box(25, 62, 5, 36, 3), "a8642e"),
            Hi(Box(23, 62, 1.5f, 30, 1), 0.35f),
            F(Box(25, 18, 23, 14, 4), "6f7480"),
            Dk(Box(25, 8, 21, 3, 2), "4d515b"),
            Hi(Box(25, 28, 20, 2, 1), 0.5f),
        });

        // --- Raise the Portcullis
        yield return ("stonearch", 190, 210, new[]
        {
            F(Sub(Box(95, 105, 94, 104, 4), U(Box(95, 90, 80, 90), Circ(95, 180, 80))), "8f879a"),
            Dk(U(Box(10, 60, 10, 1.2f), Box(10, 120, 10, 1.2f), Box(180, 60, 10, 1.2f), Box(180, 120, 10, 1.2f), Box(95, 196, 90, 1.2f)), "6b6378"),
        });
        var grid = new List<Func<Vector2, float>>();
        for (int i = 0; i < 7; i++) grid.Add(Box(14 + i * 22, 100, 4.5f, 92));
        for (int i = 0; i < 4; i++) grid.Add(Box(80, 30 + i * 50, 76, 4.5f));
        for (int i = 0; i < 7; i++) grid.Add(Poly(9.5f + i * 22, 8, 18.5f + i * 22, 8, 14 + i * 22, -6));
        yield return ("portcullis", 160, 200, new[]
        {
            F(U(grid.ToArray()), "5b5d68"),
            Hi(U(Enumerable.Range(0, 7).Select(i => Box(12 + i * 22, 100, 1.2f, 88)).ToArray()), 0.35f),
            Dk(U(Enumerable.Range(0, 28).Select(i => Circ(14 + (i % 7) * 22, 30 + (i / 7) * 50, 2.2f)).ToArray()), "c3cad6"),
        });
        yield return ("wheel", 130, 130, new[]
        {
            F(Ring(65, 65, 56, 7), "a8642e"),
            F(U(Box(65, 65, 52, 5, 2), Box(65, 65, 5, 52, 2), Rot(Box(65, 65, 52, 4, 2), 65, 65, 45), Rot(Box(65, 65, 4, 52, 2), 65, 65, 45)), "8c5a34"),
            F(Circ(65, 65, 13), "3b3a46"), Hi(Circ(61, 69, 4), 0.4f),
            Hi(Inter(Ring(65, 65, 58, 2), Box(40, 100, 40, 30)), 0.4f),
        });
        yield return ("knob", 40, 40, new[] { F(Circ(20, 20, 18), "d39552"), Hi(Circ(14, 26, 6), 0.45f) });

        // --- Raise the Banner
        yield return ("pole", 14, 240, new[] { F(Box(7, 120, 5, 119, 3), "8c5a34"), Hi(Box(5.5f, 120, 1.3f, 112, 1), 0.35f) });
        yield return ("finial", 34, 34, new[] { F(Circ(17, 17, 15), "f2b92e"), Hi(Circ(12, 22, 5), 0.6f) });
        var rope = new List<Func<Vector2, float>>();
        for (int i = 0; i < 24; i++) rope.Add(Seg(2, i * 10, 8, i * 10 + 8, 1.2f));
        yield return ("rope", 10, 240, new[] { F(Box(5, 120, 4, 119, 3), "d8c49a"), Dk(U(rope.ToArray()), "a88a5a") });
        yield return ("banner", 130, 100, new[]
        {
            F(Poly(2, 98, 128, 98, 128, 4, 65, 24, 2, 4), "d0283a"),
            Dk(Poly(2, 98, 128, 98, 128, 88, 2, 88), "f2b92e"),
            Dk(Poly(10, 80, 120, 80, 120, 16, 65, 33, 10, 16), "e8343f"),
            Hi(Poly(10, 80, 120, 80, 120, 74, 10, 74), 0.25f),
        });
        yield return ("crest", 46, 46, new[] { F(Round(Poly(6, 42, 40, 42, 40, 20, 23, 4, 6, 20), 2), "f2b92e"), Dk(Poly(23, 36, 30, 24, 23, 12, 16, 24), "d0283a") });

        // --- Draw the Water
        var wallBlocks = new List<L> { F(Box(150, 20, 148, 19, 4), "8f879a") };
        wallBlocks.Add(Dk(U(Box(150, 20, 146, 1.2f), Box(50, 30, 1.2f, 9), Box(110, 30, 1.2f, 9), Box(170, 30, 1.2f, 9), Box(230, 30, 1.2f, 9),
                             Box(80, 10, 1.2f, 9), Box(140, 10, 1.2f, 9), Box(200, 10, 1.2f, 9), Box(260, 10, 1.2f, 9)), "6b6378"));
        wallBlocks.Add(Hi(Box(150, 37, 144, 1.5f, 1), 0.35f));
        yield return ("wellwall", 300, 40, wallBlocks.ToArray());
        yield return ("wellshaft", 220, 160, new[]
        {
            F(Box(110, 80, 108, 78, 6), "2a2440"),
            Dk(Box(110, 80, 96, 68, 6), "16122a"),
            Dk(U(Box(30, 120, 14, 1.2f), Box(190, 110, 14, 1.2f), Box(40, 50, 12, 1.2f), Box(180, 40, 12, 1.2f)), "3a3356"),
            Dk(Ell(110, 20, 70, 10), "24506b"),
        });
        yield return ("beam", 300, 20, new[] { F(Box(150, 10, 148, 8, 4), "8c5a34"), Dk(Box(150, 6, 144, 1.5f, 1), "6b3f22"), Hi(Box(150, 14, 144, 1.5f, 1), 0.3f) });
        yield return ("bucket", 90, 80, new[]
        {
            F(Sub(Ring(45, 50, 30, 3), Box(45, 30, 40, 22)), "3b3a46"),
            F(Round(Poly(14, 6, 76, 6, 82, 54, 8, 54), 3), "a8642e"),
            Dk(U(Box(45, 16, 34, 3, 1), Box(45, 44, 37, 3, 1)), "3b3a46"),
            Dk(U(Box(28, 30, 1.2f, 22), Box(45, 30, 1.2f, 22), Box(62, 30, 1.2f, 22)), "7a4a26"),
            Hi(Box(20, 30, 2.5f, 18, 1), 0.3f),
        });
        yield return ("trough", 220, 80, new[]
        {
            F(Round(Poly(4, 76, 216, 76, 200, 6, 20, 6), 3), "a8642e"),
            Dk(Box(110, 66, 100, 7, 3), "3d7fd0"),
            Hi(Box(110, 69, 96, 2, 1), 0.6f),
            Dk(U(Box(110, 40, 98, 1.5f), Box(110, 22, 92, 1.5f)), "7a4a26"),
            F(Box(30, 3, 10, 4, 2), "6b3f22"), F(Box(190, 3, 10, 4, 2), "6b3f22"),
        });
        yield return ("water", 80, 20, new[] { F(Ell(40, 10, 38, 8), "3d7fd0", false), Hi(Ell(32, 12, 18, 2.5f), 0.6f) });
        yield return ("stream", 16, 140, new[] { new L(Box(8, 70, 5, 68, 5), new Color(0.45f, 0.7f, 1f, 0.85f), false, false), Hi(Box(6, 70, 1.5f, 60, 1), 0.6f) });
    }

    static float[] StarPts(float cx, float cy, float R, float r)
    {
        var l = new List<float>();
        for (int i = 0; i < 10; i++)
        {
            float a = Mathf.PI / 2 + i * Mathf.PI / 5; float rr = i % 2 == 0 ? R : r;
            l.Add(cx + Mathf.Cos(a) * rr); l.Add(cy + Mathf.Sin(a) * rr);
        }
        return l.ToArray();
    }
}
