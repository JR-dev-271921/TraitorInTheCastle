using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

/// <summary>
/// Generates the UI kit assets (run: unity command script run --file AgentScripts/BuildUIAssets.cs --entry BuildUIAssets.All):
///  - Assets/Resources/UI/UIAtlas.png: one sprite sheet (9-sliced rounded rects, candy fill with darker inner bottom edge,
///    gloss, ribbon, circle) + cartoon icons drawn from signed-distance shapes with a #14112a outline.
///  - Assets/Resources/UI/LilitaOne SDF.asset + materials "LilitaOne Outline" (navy stroke + drop shadow) and "LilitaOne Plain".
/// </summary>
public static class BuildUIAssets
{
    const string Dir = "Assets/Resources/UI";
    const string AtlasPath = Dir + "/UIAtlas.png";
    const int W = 1024, H = 1024;
    static readonly Color Navy = Hex("14112a");
    const float Outline = 7f;   // px, icon outline at 128 px cells

    public static string All()
    {
        Directory.CreateDirectory(Dir);
        string a = Atlas();
        string f = Font();
        AssetDatabase.SaveAssets();
        return a + "\n" + f;
    }

    // ------------------------------------------------------------------ font
    public static string Font()
    {
        var ttf = AssetDatabase.LoadAssetAtPath<Font>("Assets/Fonts/LilitaOne-Regular.ttf");
        string path = Dir + "/LilitaOne SDF.asset";
        var old = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
        if (old) AssetDatabase.DeleteAsset(path);
        var fa = TMP_FontAsset.CreateFontAsset(ttf, 90, 14, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, false);
        fa.name = "LilitaOne SDF";
        fa.TryAddCharacters(Enumerable.Range(32, 95).Aggregate("", (s, c) => s + (char)c) + "•×…–—’‘“”", out string missing);
        fa.atlasPopulationMode = AtlasPopulationMode.Static;
        AssetDatabase.CreateAsset(fa, path);
        fa.atlasTexture.name = "LilitaOne Atlas";
        AssetDatabase.AddObjectToAsset(fa.atlasTexture, fa);
        var shader = Shader.Find("TextMeshPro/Mobile/Distance Field");
        fa.material.shader = shader;
        fa.material.name = "LilitaOne SDF Material";
        AssetDatabase.AddObjectToAsset(fa.material, fa);

        // White face, navy stroke, solid navy drop shadow below.
        var outline = new Material(fa.material) { name = "LilitaOne Outline" };
        outline.SetColor("_OutlineColor", Navy);
        outline.SetFloat("_OutlineWidth", 0.32f);
        outline.SetFloat("_FaceDilate", 0.28f);
        outline.EnableKeyword("OUTLINE_ON");
        outline.EnableKeyword("UNDERLAY_ON");
        outline.SetColor("_UnderlayColor", Navy);
        outline.SetFloat("_UnderlayOffsetX", 0f);
        outline.SetFloat("_UnderlayOffsetY", -0.85f);
        outline.SetFloat("_UnderlayDilate", 0.6f);
        outline.SetFloat("_UnderlaySoftness", 0f);
        SaveMat(outline, Dir + "/LilitaOne Outline.mat");
        var plain = new Material(fa.material) { name = "LilitaOne Plain" };
        SaveMat(plain, Dir + "/LilitaOne Plain.mat");
        EditorUtility.SetDirty(fa);
        return $"font: glyphs={fa.characterTable.Count} missing='{missing}'";
    }

    static void SaveMat(Material m, string path)
    {
        var old = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (old) { old.shader = m.shader; old.CopyPropertiesFromMaterial(m); old.shaderKeywords = m.shaderKeywords; EditorUtility.SetDirty(old); }
        else AssetDatabase.CreateAsset(m, path);
    }

    // ------------------------------------------------------------------ atlas
    class Spr { public string name; public RectInt r; public Vector4 border; }

    static Color[] px;
    static readonly List<Spr> sprites = new List<Spr>();

    public static string Atlas()
    {
        px = new Color[W * H];
        sprites.Clear();

        // --- 9-slice shapes (white; tinted by Image.color / UIGradient)
        int x = 0;
        Shape("RR", x, 0, 160, 160, 40, p => SdRoundBox(p, new Vector2(80, 80), new Vector2(80, 80), 40), new Vector4(44, 44, 44, 44)); x += 168;
        // fill with darker inner bottom edge (crescent = inside the shape but not inside the shape moved up)
        Shape("RRFill", x, 0, 160, 160, 0, p =>
        {
            float d = SdRoundBox(p, new Vector2(80, 80), new Vector2(80, 80), 33);
            return d;
        }, new Vector4(40, 40, 40, 40), (p, a) =>
        {
            float up = SdRoundBox(p - new Vector2(0, 11), new Vector2(80, 80), new Vector2(80, 80), 33);
            float shade = Mathf.Clamp01(up + 0.5f);              // 1 in the bottom crescent
            float v = Mathf.Lerp(1f, 0.74f, shade);
            return new Color(v, v, v, a);
        }); x += 168;
        // gloss: soft white highlight for the top third (alpha fades downwards)
        Shape("Gloss", x, 0, 160, 80, 0, p => SdRoundBox(p, new Vector2(80, 40), new Vector2(80, 40), 30),
            new Vector4(34, 14, 34, 34), (p, a) => new Color(1, 1, 1, a * Mathf.Lerp(0.2f, 0.62f, p.y / 80f))); x += 168;
        Shape("Circle", x, 0, 128, 128, 0, p => (p - new Vector2(64, 64)).magnitude - 63, Vector4.zero); x += 136;
        Shape("RR16", x, 0, 64, 64, 0, p => SdRoundBox(p, new Vector2(32, 32), new Vector2(32, 32), 16), new Vector4(18, 18, 18, 18)); x += 72;
        Shape("Ribbon", x, 0, 256, 96, 0, p => SdRibbon(p, 256, 96), new Vector4(52, 8, 52, 8)); x += 264;
        // soft glow (for the PLAY button halo)
        Shape("Glow", 0, 168, 160, 160, 0, p => SdRoundBox(p, new Vector2(80, 80), new Vector2(80, 80), 60),
            new Vector4(70, 70, 70, 70), (p, a) =>
            {
                float d = SdRoundBox(p, new Vector2(80, 80), new Vector2(40, 40), 30);
                float k = Mathf.Clamp01(1f - d / 42f);
                return new Color(1, 1, 1, k * k);
            }, aa: false);
        Shape("Confetti", 168, 168, 32, 16, 0, p => SdRoundBox(p, new Vector2(16, 8), new Vector2(16, 8), 3), Vector4.zero);
        // round candy fill (inner bottom crescent) + round gloss for circular buttons
        Shape("CircleFill", 208, 168, 128, 128, 0, p => (p - new Vector2(64, 64)).magnitude - 63, Vector4.zero, (p, a) =>
        {
            float up = (p - new Vector2(64, 74)).magnitude - 63;
            float v = Mathf.Lerp(1f, 0.74f, Mathf.Clamp01(up + 0.5f));
            return new Color(v, v, v, a);
        });
        Shape("GlossRound", 344, 168, 128, 64, 0, p => ((p - new Vector2(64, 0)) / new Vector2(1f, 0.95f)).magnitude - 62,
            Vector4.zero, (p, a) => new Color(1, 1, 1, a * Mathf.Lerp(0.15f, 0.6f, p.y / 64f)));
        // cartoon blood splat (white, tinted red in game): blob + droplets
        Shape("Splat", 744, 168, 128, 128, 0, p => Mathf.Min(Mathf.Min(
                (p - new Vector2(64, 64)).magnitude - (34 + 7 * Mathf.Sin(Mathf.Atan2(p.y - 64, p.x - 64) * 5f)),
                (p - new Vector2(112, 86)).magnitude - 9), Mathf.Min((p - new Vector2(22, 30)).magnitude - 7,
                Mathf.Min((p - new Vector2(100, 24)).magnitude - 6, (p - new Vector2(24, 104)).magnitude - 8))), Vector4.zero);
        // cartoon cloud (white, navy outline) for the Home sky
        Shape("Cloud", 480, 168, 256, 128, 0, p => Mathf.Min(Mathf.Min((p - new Vector2(80, 52)).magnitude - 42, (p - new Vector2(136, 70)).magnitude - 52),
            Mathf.Min((p - new Vector2(190, 50)).magnitude - 38, SdRoundBox(p, new Vector2(128, 34), new Vector2(110, 26), 24))) + 7f, Vector4.zero,
            (p, a) =>
            {
                float d = Mathf.Min(Mathf.Min((p - new Vector2(80, 52)).magnitude - 42, (p - new Vector2(136, 70)).magnitude - 52),
                    Mathf.Min((p - new Vector2(190, 50)).magnitude - 38, SdRoundBox(p, new Vector2(128, 34), new Vector2(110, 26), 24)));
                float inner = Mathf.Clamp01(0.5f - d);
                var c = Color.Lerp(Navy, Color.white, inner);
                return new Color(c.r, c.g, c.b, a);
            });

        // --- icons (full colour, navy outline baked)
        var icons = Icons();
        int i = 0;
        foreach (var kv in icons)
        {
            int cx = (i % 8) * 128, cy = 336 + (i / 8) * 128;
            Icon(kv.Key, cx, cy, kv.Value);
            i++;
        }

        var tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
        tex.SetPixels(px);
        tex.Apply();
        File.WriteAllBytes(AtlasPath, tex.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(AtlasPath, ImportAssetOptions.ForceSynchronousImport);
        var ti = (TextureImporter)AssetImporter.GetAtPath(AtlasPath);
        ti.textureType = TextureImporterType.Sprite;
        ti.spriteImportMode = SpriteImportMode.Multiple;
        ti.mipmapEnabled = false;
        ti.alphaIsTransparency = true;
        ti.filterMode = FilterMode.Bilinear;
        ti.wrapMode = TextureWrapMode.Clamp;
        ti.textureCompression = TextureImporterCompression.Uncompressed;
        ti.spritePixelsPerUnit = 100;
#pragma warning disable 618
        ti.spritesheet = sprites.Select(s => new SpriteMetaData
        {
            name = s.name, rect = new Rect(s.r.x, s.r.y, s.r.width, s.r.height), border = s.border,
            alignment = (int)SpriteAlignment.Center, pivot = new Vector2(0.5f, 0.5f)
        }).ToArray();
#pragma warning restore 618
        ti.SaveAndReimport();
        return $"atlas: {sprites.Count} sprites ({icons.Count} icons)";
    }

    static void Shape(string name, int ox, int oy, int w, int h, float unused, Func<Vector2, float> sd, Vector4 border,
        Func<Vector2, float, Color> shade = null, bool aa = true)
    {
        for (int y = 0; y < h; y++)
            for (int xx = 0; xx < w; xx++)
            {
                var p = new Vector2(xx + 0.5f, y + 0.5f);
                float d = sd(p);
                float a = aa ? Mathf.Clamp01(0.5f - d) : 1f;
                var c = shade != null ? shade(p, a) : new Color(1, 1, 1, a);
                px[(oy + y) * W + ox + xx] = c;
            }
        sprites.Add(new Spr { name = name, r = new RectInt(ox, oy, w, h), border = border });
    }

    // A layer: signed distance (px, y up, 128 cell) + fill colour.
    struct L { public Func<Vector2, float> sd; public Color c; public L(Func<Vector2, float> s, Color col) { sd = s; c = col; } }

    static void Icon(string name, int ox, int oy, L[] layers)
    {
        for (int y = 0; y < 128; y++)
            for (int x = 0; x < 128; x++)
            {
                var p = new Vector2(x + 0.5f, y + 0.5f);
                float du = float.MaxValue;
                foreach (var l in layers) du = Mathf.Min(du, l.sd(p));
                float ao = Mathf.Clamp01(0.5f - (du - Outline));
                var col = new Color(Navy.r, Navy.g, Navy.b, ao);
                foreach (var l in layers)
                {
                    float a = Mathf.Clamp01(0.5f - l.sd(p)) * l.c.a;
                    if (a <= 0) continue;
                    // "over" composite
                    float outA = a + col.a * (1 - a);
                    var rgb = (new Vector3(l.c.r, l.c.g, l.c.b) * a + new Vector3(col.r, col.g, col.b) * col.a * (1 - a)) / Mathf.Max(outA, 1e-5f);
                    col = new Color(rgb.x, rgb.y, rgb.z, outA);
                }
                px[(oy + y) * W + ox + x] = col;
            }
        sprites.Add(new Spr { name = "icon_" + name, r = new RectInt(ox, oy, 128, 128), border = Vector4.zero });
    }

    // ------------------------------------------------------------------ SDF primitives (pixels, y up)
    static float SdRoundBox(Vector2 p, Vector2 c, Vector2 half, float r)
    {
        var q = new Vector2(Mathf.Abs(p.x - c.x), Mathf.Abs(p.y - c.y)) - half + new Vector2(r, r);
        return new Vector2(Mathf.Max(q.x, 0), Mathf.Max(q.y, 0)).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0) - r;
    }

    static Func<Vector2, float> Box(float cx, float cy, float hw, float hh, float r = 0) => p => SdRoundBox(p, new Vector2(cx, cy), new Vector2(hw, hh), r);
    static Func<Vector2, float> Circ(float cx, float cy, float r) => p => (p - new Vector2(cx, cy)).magnitude - r;

    static Func<Vector2, float> Seg(float ax, float ay, float bx, float by, float r) => p =>
    {
        var a = new Vector2(ax, ay); var b = new Vector2(bx, by);
        var pa = p - a; var ba = b - a;
        float h = Mathf.Clamp01(Vector2.Dot(pa, ba) / ba.sqrMagnitude);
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
    static Func<Vector2, float> Union(params Func<Vector2, float>[] fs) => p => fs.Min(f => f(p));
    static Func<Vector2, float> Sub(Func<Vector2, float> a, Func<Vector2, float> b) => p => Mathf.Max(a(p), -b(p));

    static float SdRibbon(Vector2 p, float w, float h)
    {
        // banner with notched (swallow-tail) ends
        float body = SdRoundBox(p, new Vector2(w / 2, h / 2), new Vector2(w / 2 - 2, h / 2 - 6), 6);
        float notchL = Poly(0, 6, 30, h / 2, 0, h - 6)(p);
        float notchR = Poly(w, 6, w, h - 6, w - 30, h / 2)(p);
        return Mathf.Max(body, -Mathf.Min(notchL, notchR));
    }

    // ------------------------------------------------------------------ icons
    static Color Hex(string h) { ColorUtility.TryParseHtmlString("#" + h, out var c); return c; }

    static Dictionary<string, L[]> Icons()
    {
        Color gold = Hex("ffc83d"), goldD = Hex("f2a922"), goldL = Hex("ffe88e"), white = Color.white, navy = Navy,
            red = Hex("e8343f"), green = Hex("31c26b"), blue = Hex("2e7bf0"), pink = Hex("ff4fd8"), pinkL = Hex("ff9be9"),
            brown = Hex("b7743f"), brownD = Hex("7a4a26"), steel = Hex("c3cad6"), purple = Hex("8a5cf0"), paper = Hex("f3e3bf"),
            lavender = Hex("c9b8ec");
        var d = new Dictionary<string, L[]>();
        d["coin"] = new[] { new L(Circ(64, 64, 48), goldD), new L(Circ(64, 68, 44), gold), new L(Circ(64, 68, 28), goldD), new L(Circ(64, 70, 24), gold) };
        d["gem"] = new[] { new L(Poly(64, 14, 114, 74, 92, 104, 36, 104, 14, 74), pink), new L(Poly(36, 104, 92, 104, 110, 78, 18, 78), pinkL) };
        d["plus"] = new[] { new L(Union(Seg(64, 30, 64, 98, 11), Seg(30, 64, 98, 64, 11)), white) };
        d["minus"] = new[] { new L(Seg(32, 64, 96, 64, 11), white) };
        d["play"] = new[] { new L(Round(Poly(42, 26, 42, 102, 104, 64), 6), white) };
        d["crown"] = new[] { new L(Round(Poly(18, 34, 110, 34, 112, 96, 88, 66, 64, 104, 40, 66, 16, 96), 4), gold), new L(Circ(64, 56, 10), red), new L(Box(64, 30, 46, 6), goldD) };
        d["bag"] = new[] { new L(Union(Seg(46, 82, 46, 98, 6), Seg(82, 82, 82, 98, 6), Seg(46, 100, 82, 100, 6)), white), new L(Box(64, 52, 36, 36, 10), white), new L(Circ(64, 56, 9), gold) };
        d["shirt"] = new[] { new L(Round(Poly(40, 104, 22, 92, 10, 66, 30, 56, 36, 64, 36, 20, 92, 20, 92, 64, 98, 56, 118, 66, 106, 92, 88, 104, 76, 94, 52, 94), 4), white), new L(Box(64, 64, 14, 30, 3), Hex("dfe6f5")) };
        d["key"] = new[] { new L(Sub(Circ(36, 64, 24), Circ(36, 64, 10)), gold), new L(Union(Box(78, 64, 36, 8, 3), Box(100, 50, 6, 12, 2), Box(86, 52, 5, 10, 2)), gold) };
        d["friends"] = new[] { new L(Union(Circ(80, 82, 16), Box(80, 40, 26, 24, 18)), gold), new L(Union(Circ(46, 76, 19), Box(46, 32, 30, 26, 20)), white) };
        d["gear"] = new[] { new L(Sub(Union(Circ(64, 64, 34),
                Box(64, 64, 9, 50, 3), Box(64, 64, 50, 9, 3),
                p => SdRoundBox(Rot(p, 45), new Vector2(64, 64), new Vector2(9, 50), 3),
                p => SdRoundBox(Rot(p, -45), new Vector2(64, 64), new Vector2(9, 50), 3)), Circ(64, 64, 14)), white) };
        d["broom"] = new[] { new L(Seg(92, 108, 58, 58, 7), brown), new L(Round(Poly(58, 66, 70, 52, 50, 12, 14, 30), 3), gold), new L(Seg(62, 64, 52, 54, 5), brownD) };
        d["bell"] = new[] { new L(Union(Round(Poly(30, 34, 98, 34, 88, 66, 84, 92, 44, 92, 40, 66), 6), Circ(64, 92, 20)), gold), new L(Circ(64, 24, 11), goldD), new L(Box(64, 36, 40, 6, 3), goldD) };
        d["dagger"] = new[] { new L(Round(Poly(58, 58, 70, 58, 72, 104, 64, 120, 56, 104), 2), steel), new L(Box(64, 54, 26, 6, 3), gold), new L(Box(64, 34, 7, 18, 3), brown), new L(Circ(64, 14, 7), gold) };
        d["whatsapp"] = new[] { new L(Union(Circ(66, 66, 44), Poly(20, 14, 52, 26, 32, 50)), white), new L(Circ(66, 66, 34), green),
            new L(Union(Seg(50, 80, 56, 86, 7), Seg(76, 46, 82, 52, 7), Seg(54, 82, 78, 50, 4)), white) };
        d["back"] = new[] { new L(Union(Seg(78, 104, 38, 64, 12), Seg(38, 64, 78, 24, 12)), white) };
        d["chat"] = new[] { new L(Union(Box(64, 70, 46, 34, 14), Poly(36, 40, 60, 40, 30, 16)), white), new L(Union(Circ(44, 70, 6), Circ(64, 70, 6), Circ(84, 70, 6)), navy) };
        d["sun"] = new[] { new L(Union(Seg(64, 12, 64, 116, 6), Seg(12, 64, 116, 64, 6), Seg(28, 28, 100, 100, 6), Seg(28, 100, 100, 28, 6)), goldD), new L(Circ(64, 64, 30), gold) };
        d["moon"] = new[] { new L(Sub(Circ(60, 64, 44), Circ(86, 80, 38)), gold) };
        d["question"] = new[] { new L(Union(Sub(Sub(Circ(64, 80, 30), Circ(64, 80, 13)), Box(40, 62, 26, 20)), Box(64, 54, 9, 14, 4)), white), new L(Circ(64, 22, 11), white) };
        d["shieldcheck"] = new[] { new L(Round(Poly(22, 104, 64, 116, 106, 104, 104, 58, 64, 12, 24, 58), 4), green), new L(Union(Seg(42, 66, 58, 50, 9), Seg(58, 50, 88, 82, 9)), white) };
        d["mask"] = new[] { new L(Sub(Round(Poly(14, 82, 40, 96, 64, 88, 88, 96, 114, 82, 104, 46, 82, 34, 64, 42, 46, 34, 24, 46), 6), Union(Box(44, 66, 13, 8, 7), Box(84, 66, 13, 8, 7))), purple) };
        d["clock"] = new[] { new L(Circ(64, 64, 48), white), new L(Union(Seg(64, 64, 64, 98, 6), Seg(64, 64, 88, 52, 6)), navy) };
        d["check"] = new[] { new L(Circ(64, 64, 50), green), new L(Union(Seg(36, 66, 56, 46, 10), Seg(56, 46, 94, 84, 10)), white) };
        d["castle"] = new[] { new L(Union(Box(64, 44, 44, 32, 2), Box(26, 84, 10, 14, 1), Box(64, 84, 10, 14, 1), Box(102, 84, 10, 14, 1)), brown), new L(Box(64, 32, 12, 20, 8), brownD) };
        d["star"] = new[] { new L(Round(Poly(StarPts(64, 62, 52, 22)), 3), gold) };
        // knight portrait = helmet_fill (white, tinted with the player colour) + helmet_face (slit + eyes) on top
        d["helmet_fill"] = new[] { new L(Union(Sub(Circ(64, 58, 40), Box(64, 22, 60, 36)), Round(Poly(12, 62, 116, 62, 108, 48, 20, 48), 3)), white),
            new L(Box(64, 82, 5, 16, 3), Hex("ffffff")) };
        d["helmet_face"] = new[] { new L(Box(64, 36, 34, 11, 4), navy), new L(Sub(Circ(50, 41, 7), Box(50, 48, 8, 7)), goldL), new L(Sub(Circ(78, 41, 7), Box(78, 48, 8, 7)), goldL) };
        d["copy"] = new[] { new L(Box(54, 72, 28, 32, 8), white), new L(Box(78, 54, 28, 32, 8), white), new L(Box(78, 54, 18, 22, 4), Hex("dfe6f5")) };
        d["home"] = new[] { new L(Round(Poly(16, 64, 64, 108, 112, 64, 98, 64, 98, 20, 30, 20, 30, 64), 4), white), new L(Box(64, 32, 12, 14, 4), gold) };
        d["trophy"] = new[] { new L(Union(Round(Poly(34, 104, 94, 104, 88, 62, 64, 48, 40, 62), 6), Box(64, 34, 8, 16), Box(64, 18, 26, 8, 3),
            Sub(Circ(30, 84, 16), Circ(30, 84, 8)), Sub(Circ(98, 84, 16), Circ(98, 84, 8))), gold) };
        d["vote"] = new[] { new L(Box(64, 44, 44, 28, 6), white), new L(Box(64, 76, 30, 26, 3), paper), new L(Box(64, 66, 34, 4, 2), navy) };
        d["hand"] = new[] { new L(Union(Box(64, 52, 30, 32, 16), Box(42, 86, 8, 18, 8), Box(58, 92, 8, 22, 8), Box(74, 90, 8, 20, 8), Box(90, 80, 8, 16, 8)), white) };
        _ = blue; _ = lavender;
        return d;
    }

    static Vector2 Rot(Vector2 p, float deg)
    {
        var c = new Vector2(64, 64); var q = p - c;
        float r = deg * Mathf.Deg2Rad;
        return c + new Vector2(q.x * Mathf.Cos(r) - q.y * Mathf.Sin(r), q.x * Mathf.Sin(r) + q.y * Mathf.Cos(r));
    }

    static float[] StarPts(float cx, float cy, float R, float r)
    {
        var l = new List<float>();
        for (int i = 0; i < 10; i++)
        {
            float a = Mathf.PI / 2 + i * Mathf.PI / 5;
            float rr = i % 2 == 0 ? R : r;
            l.Add(cx + Mathf.Cos(a) * rr); l.Add(cy + Mathf.Sin(a) * rr);
        }
        return l.ToArray();
    }
}
