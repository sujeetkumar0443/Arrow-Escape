using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ArrowPuzzle
{
    /// <summary>Shared pieces of the "game style" reskin (ReskinDesign/RESKIN_SPEC.md): outlined titles and baked sprites.</summary>
    public static class ReskinKit
    {
        /// <summary>A Lilita One label with a navy outline (outlineD design px) and a navy drop shadow (dropD down).</summary>
        public static Text Title(Transform parent, string text, float sizeD, Color color, float outlineD, float dropD)
        {
            var t = Ui.Label(parent, text, sizeD, color, Weight.Title);
            var o = t.gameObject.AddComponent<TitleOutline>();
            o.radius = Theme.D(outlineD);
            o.drop = Theme.D(dropD);
            return t;
        }

        /// <summary>A sprite painted pixel by pixel; paint gets (x, y) in pixels with y DOWN, like the HTML designs.</summary>
        public static Sprite Bake(int w, int h, Func<float, float, Color> paint, Vector4 border = default(Vector4),
                                  TextureWrapMode wrap = TextureWrapMode.Clamp)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.wrapMode = wrap;
            tex.filterMode = FilterMode.Bilinear;
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    px[(h - 1 - y) * w + x] = paint(x + 0.5f, y + 0.5f);
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
        }

        static Sprite sky, pattern, rays;

        /// <summary>Background gradient: SkyTop, SkyMid at 55 %, SkyBottom. Stretch it over the screen.</summary>
        public static Sprite Sky
        {
            get
            {
                if (sky == null)
                    sky = Bake(2, 256, (x, y) =>
                    {
                        float v = (y - 0.5f) / 255f;
                        return v < 0.55f ? Color.Lerp(Theme.SkyTop, Theme.SkyMid, v / 0.55f)
                                         : Color.Lerp(Theme.SkyMid, Theme.SkyBottom, (v - 0.55f) / 0.45f);
                    });
                return sky;
            }
        }

        public const float PatternTileD = 70f;
        const int PatternPx = 210; // 3 px per design px

        /// <summary>One arrow of the background pattern in a 70 px tile (white; tint with 12 % alpha).</summary>
        static Sprite PatternTile
        {
            get
            {
                if (pattern == null)
                    pattern = Bake(PatternPx, PatternPx, (px, py) =>
                    {
                        var p = new Vector2(px, py) / 3f;
                        float d = Mathf.Min(Segment(p, new Vector2(14f, 35f), new Vector2(44f, 35f)),
                                  Mathf.Min(Segment(p, new Vector2(36f, 26f), new Vector2(45f, 35f)),
                                            Segment(p, new Vector2(45f, 35f), new Vector2(36f, 44f))));
                        return new Color(1f, 1f, 1f, Mathf.Clamp01((3f - d) * 3f + 0.5f)); // 6 px stroke, round ends
                    }, default(Vector4), TextureWrapMode.Repeat);
                return pattern;
            }
        }

        static float Segment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            return Vector2.Distance(p, a + ab * Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude));
        }

        /// <summary>
        /// The faint arrow pattern over a whole screen: tiled from the screen's top-left corner and turned 25 degrees
        /// about it (the design's patternTransform="rotate(-25)").
        /// </summary>
        public static void ArrowPattern(Transform screen)
        {
            const int half = 18; // tiles each way from the corner: covers the far corner of any phone
            var img = Ui.Img(screen, "ArrowPattern", PatternTile, new Color(1f, 1f, 1f, 0.12f));
            img.type = Image.Type.Tiled;
            img.pixelsPerUnitMultiplier = PatternPx / Theme.D(PatternTileD);
            img.raycastTarget = false;
            Ui.PlaceD(img.rectTransform, Ui.TL, Ui.C, Vector2.zero, Vector2.one * (2 * half * PatternTileD));
            img.rectTransform.localEulerAngles = new Vector3(0f, 0f, 25f);
        }

        /// <summary>
        /// Soft sun rays (16 wedges) fading out from the centre, for an 800 px square: solid to 25 %, gone at 68 % of
        /// the corner distance. Tint is built in (Theme.SunRay); rotate the Image to animate.
        /// </summary>
        public static Sprite Rays
        {
            get
            {
                if (rays == null)
                {
                    const int size = 512;
                    const float step = 360f / 16f, wedge = 9f;
                    rays = Bake(size, size, (px, py) =>
                    {
                        float x = px - size * 0.5f, y = py - size * 0.5f;
                        float r = Mathf.Sqrt(x * x + y * y);
                        float deg = Mathf.Repeat(Mathf.Atan2(x, -y) * Mathf.Rad2Deg, step); // 0 = up, clockwise
                        float edge = r * Mathf.Deg2Rad;                                      // pixels per degree here
                        float inside = Mathf.Clamp01(Mathf.Min(deg, wedge - deg) * edge + 0.5f);
                        float fade = Mathf.InverseLerp(0.68f, 0.25f, r / (size * 0.5f * 1.41421356f));
                        var c = Theme.SunRay;
                        c.a *= inside * fade;
                        return c;
                    });
                }
                return rays;
            }
        }
    }

    /// <summary>
    /// The designs' text outline: the glyphs drawn again in navy at 8 directions plus one copy straight down (the drop
    /// shadow), all behind the text. Follows the text's alpha.
    /// </summary>
    public class TitleOutline : BaseMeshEffect
    {
        public float radius = 8f, drop = 10f; // canvas units

        static readonly List<UIVertex> src = new List<UIVertex>(), dst = new List<UIVertex>();

        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive()) return;
            src.Clear();
            dst.Clear();
            vh.GetUIVertexStream(src);

            float d = radius * 0.7f;
            Copy(0f, -drop);
            Copy(radius, 0f); Copy(-radius, 0f); Copy(0f, radius); Copy(0f, -radius);
            Copy(d, d); Copy(-d, d); Copy(d, -d); Copy(-d, -d);
            dst.AddRange(src);

            vh.Clear();
            vh.AddUIVertexTriangleStream(dst);
        }

        static void Copy(float dx, float dy)
        {
            for (int i = 0; i < src.Count; i++)
            {
                var v = src[i];
                var p = v.position;
                p.x += dx;
                p.y += dy;
                v.position = p;
                Color32 c = Theme.Navy;
                c.a = v.color.a;
                v.color = c;
                dst.Add(v);
            }
        }
    }
}
