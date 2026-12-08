using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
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

        // ------------------------------------------------------------------ boxes

        /// <summary>Rounded box with a radiusD design px corner (all corners).</summary>
        public static Image Box(Transform parent, string name, Color color, float radiusD)
        {
            var img = Ui.Img(parent, name, Theme.RoundedHD, color);
            img.type = Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = Theme.RoundedHDRadius / Theme.D(Mathf.Max(0.5f, radiusD));
            img.raycastTarget = false;
            return img;
        }

        /// <summary>Vertical gradient on a box (top -> bottom colour over its rect).</summary>
        public static Image Gradient(Image img, Color top, Color bottom)
        {
            img.color = Color.white;
            var g = img.gameObject.AddComponent<VerticalGradient>();
            g.top = top;
            g.bottom = bottom;
            return img;
        }

        /// <summary>Stretches rt over its parent with these insets (design px; negative = outside).</summary>
        public static void Inset(RectTransform rt, float left, float top, float right, float bottom)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(Theme.D(left), Theme.D(bottom));
            rt.offsetMax = new Vector2(-Theme.D(right), -Theme.D(top));
        }

        const int BakePerD = 3; // baked sprite pixels per design px

        static readonly Dictionary<string, Sprite> baked = new Dictionary<string, Sprite>();

        /// <summary>Signed distance to a rounded box of half size (hx, hy) and corner r, centred on 0.</summary>
        static float BoxDistance(float x, float y, float hx, float hy, float r)
        {
            float qx = Mathf.Abs(x) - hx + r, qy = Mathf.Abs(y) - hy + r;
            float ox = Mathf.Max(qx, 0f), oy = Mathf.Max(qy, 0f);
            return Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(qx, qy), 0f) - r;
        }

        static Image Sliced(Transform parent, string name, Sprite sprite, Color color, float perD)
        {
            var img = Ui.Img(parent, name, sprite, color);
            img.type = Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = perD / Theme.K;
            img.raycastTarget = false;
            return img;
        }

        /// <summary>Only the border of a rounded box (for see-through borders such as the HUD pills).</summary>
        public static Image Outline(Transform parent, Color color, float radiusD, float widthD)
        {
            string key = "ring" + radiusD + "/" + widthD;
            Sprite sp;
            if (!baked.TryGetValue(key, out sp) || sp == null)
            {
                float r = radiusD * BakePerD, w = widthD * BakePerD;
                int size = Mathf.CeilToInt(r) * 2 + 2;
                float h = size * 0.5f, b = Mathf.CeilToInt(r);
                baked[key] = sp = Bake(size, size, (x, y) =>
                {
                    float d = BoxDistance(x - h, y - h, h, h, r);
                    return new Color(1f, 1f, 1f, Mathf.Clamp01(0.5f - d) * Mathf.Clamp01(d + w + 0.5f));
                }, new Vector4(b, b, b, b));
            }
            return Sliced(parent, "Outline", sp, color, BakePerD);
        }

        /// <summary>A box rounded at the top only (the raised tab).</summary>
        public static Image TopBox(Transform parent, string name, Color color, float radiusD)
        {
            string key = "top" + radiusD;
            Sprite sp;
            if (!baked.TryGetValue(key, out sp) || sp == null)
            {
                float r = radiusD * BakePerD;
                int b = Mathf.CeilToInt(r), size = b * 2 + 2;
                float h = size * 0.5f;
                baked[key] = sp = Bake(size, size, (x, y) =>
                {
                    float d = y < r ? BoxDistance(x - h, y - h, h, h, r) : Mathf.Max(-x, x - size);
                    return new Color(1f, 1f, 1f, Mathf.Clamp01(0.5f - d));
                }, new Vector4(b, 0f, b, b));
            }
            return Sliced(parent, name, sp, color, BakePerD);
        }

        /// <summary>
        /// The designs' soft drop shadow (CSS "0 dropD blurD") behind a box that fills parent: add it first.
        /// </summary>
        public static Image SoftShadow(Transform parent, float radiusD, float dropD, float blurD, Color color)
        {
            string key = "soft" + radiusD + "/" + blurD;
            float half = blurD * 0.5f;
            Sprite sp;
            if (!baked.TryGetValue(key, out sp) || sp == null)
            {
                int b = Mathf.CeilToInt(radiusD + blurD), size = b * 2 + 2; // 1 px per design px: it is all blur
                float h = size * 0.5f;
                baked[key] = sp = Bake(size, size, (x, y) =>
                {
                    float d = BoxDistance(x - h, y - h, h - half, h - half, radiusD);
                    return new Color(1f, 1f, 1f, Mathf.SmoothStep(0f, 1f, (half - d) / blurD));
                }, new Vector4(b, b, b, b));
            }
            var img = Sliced(parent, "SoftShadow", sp, color, 1f);
            Inset(img.rectTransform, -half, dropD - half, -half, -dropD - half);
            return img;
        }

        // ------------------------------------------------------------------ 3D button and panel

        public const float ButtonBorder = 3f, ButtonBase = 6f, ButtonInnerEdge = 7f;

        /// <summary>
        /// 3D button filling a new rect under parent (place the returned RectTransform): soft shadow, navy block 6 px
        /// below, face with navy border, gradient, darker inner bottom edge and shine. Put icons / labels in content:
        /// it moves with the face when pressed. shineSideD / shineHD: the largest side inset and height of the design's
        /// shine bar; the highlight is kept clear of the face's rounded edge and clipped to it (Highlight).
        /// </summary>
        public static RectTransform Button3D(Transform parent, string name, Color top, Color bottom, Color edge, float radiusD,
                                             float shineSideD, float shineHD, Action onClick, out RectTransform content)
        {
            var root = Ui.New(parent, name);
            SoftShadow(root, radiusD, 12f, 18f, Theme.DropShadow);
            var block = Box(root, "Block", Theme.Navy, radiusD);
            Inset(block.rectTransform, 0f, ButtonBase, 0f, -ButtonBase);

            var press = Ui.New(root, "Press");
            Ui.Fill(press);
            var face = Box(press, "Face", Theme.Navy, radiusD);
            Ui.Fill(face.rectTransform);
            face.raycastTarget = true;
            float inner = radiusD - ButtonBorder;
            Inset(Box(press, "InnerEdge", edge, inner).rectTransform, ButtonBorder, ButtonBorder, ButtonBorder, ButtonBorder);
            var fill = Gradient(Box(press, "Fill", Color.white, inner), top, bottom);
            Inset(fill.rectTransform, ButtonBorder, ButtonBorder, ButtonBorder, ButtonBorder + ButtonInnerEdge);
            Highlight(fill, inner, shineSideD, shineHD);

            content = Ui.New(press, "Content");
            Ui.Fill(content);

            var btn = root.gameObject.AddComponent<Button>();
            btn.targetGraphic = face;
            btn.transition = Selectable.Transition.None;
            root.gameObject.AddComponent<Press3D>().face = press;
            btn.onClick.AddListener(() =>
            {
                Sfx.Play(Sfx.Id.Click);
                onClick();
            });
            return root;
        }

        public const float ShinePeriod = 3f;

        /// <summary>
        /// A soft diagonal sweep across a Button3D every ShinePeriod s, under its label and clipped by its face (so it
        /// follows the press squash). pulse: the whole button also breathes gently, on a child of its root, which leaves
        /// the root's own scale to the screen's layout. phaseSeconds delays the first sweep.
        /// </summary>
        public static void AddShine(RectTransform button, float phaseSeconds = 0f, bool pulse = false)
        {
            var face = (RectTransform)button.GetComponent<Press3D>().face.Find("Fill");
            Ui.AddSweep(face, phaseSeconds).period = ShinePeriod;
            if (!pulse) return;
            var breath = Ui.New(button, "Pulse");
            Ui.Fill(breath);
            while (button.GetChild(0) != breath) button.GetChild(0).SetParent(breath, false); // keeps their order
            breath.gameObject.AddComponent<Pulse>();
        }

        /// <summary>
        /// The glossy bar near the top of a button face of corner radius r. It keeps a margin from the face's edge, also
        /// round the corners (round buttons get a short wide oval), and the face masks it, so it cannot reach outside.
        /// </summary>
        static void Highlight(Image face, float r, float sideD, float heightD)
        {
            face.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            float margin = Mathf.Clamp(r * 0.24f, 2.5f, 7f);
            float h = Mathf.Min(heightD * 0.75f, r * 0.7f), end = h * 0.5f; // end = radius of the bar's round ends
            float top = margin + r * 0.1f;
            // the end circle's centre may be at most "reach" from the corner circle's centre
            float reach = Mathf.Max(0f, r - margin - end), dy = Mathf.Clamp(r - top - end, 0f, reach);
            float side = Mathf.Max(margin, r - end - Mathf.Sqrt(reach * reach - dy * dy));
            side = Mathf.Max(side, sideD * 0.75f);

            var s = Box(face.rectTransform, "Shine", Theme.Shine, end).rectTransform;
            s.anchorMin = new Vector2(0f, 1f);
            s.anchorMax = Vector2.one;
            s.pivot = new Vector2(0.5f, 1f);
            s.offsetMin = new Vector2(Theme.D(side), -Theme.D(top + h));
            s.offsetMax = new Vector2(-Theme.D(side), -Theme.D(top));
        }

        /// <summary>Panel filling parent: soft shadow, navy block 8 px below, navy border, white -> blue gradient.</summary>
        public static Image Panel(RectTransform parent, float radiusD)
        {
            SoftShadow(parent, radiusD, 20f, 34f, Theme.DropShadow);
            var block = Box(parent, "Block", Theme.Navy, radiusD);
            Inset(block.rectTransform, 0f, 8f, 0f, -8f);
            var border = Box(parent, "Border", Theme.Navy, radiusD);
            Ui.Fill(border.rectTransform);
            var fill = Gradient(Box(parent, "Fill", Color.white, radiusD - 4f), Theme.PanelTop, Theme.PanelBottom);
            Inset(fill.rectTransform, 4f, 4f, 4f, 4f);
            return border;
        }

        // ------------------------------------------------------------------ ribbon and icon + label

        /// <summary>
        /// The 58 px ribbon title: a 3D bar barW wide with two darker notched tails behind its ends. The returned rect
        /// is the bar (place its centre; it may be scaled).
        /// </summary>
        public static RectTransform Ribbon(Transform parent, float barW, Color top, Color bottom, Color edge, string title, float fontD)
        {
            const float h = 58f, tailW = 50f, tailH = 52f;
            var root = Ui.New(parent, "Ribbon");
            Ui.PlaceD(root, Ui.TC, Ui.C, Vector2.zero, new Vector2(barW, h));
            for (int side = -1; side <= 1; side += 2)
            {
                var tail = Ui.Img(root, "Tail", Tail(side > 0, edge), Color.white);
                tail.raycastTarget = false;
                Ui.PlaceD(tail.rectTransform, Ui.C, new Vector2(side * (barW * 0.5f + 5f), -11f), new Vector2(tailW, tailH));
            }
            var block = Box(root, "Block", Theme.Navy, 12f);
            Ui.PlaceD(block.rectTransform, Ui.C, new Vector2(0f, -5f), new Vector2(barW, h));
            var bar = Box(root, "Bar", Theme.Navy, 12f);
            Ui.PlaceD(bar.rectTransform, Ui.C, Vector2.zero, new Vector2(barW, h));
            Inset(Box(bar.rectTransform, "Edge", edge, 9f).rectTransform, 3f, 3f, 3f, 3f);
            var fill = Gradient(Box(bar.rectTransform, "Fill", Color.white, 9f), top, bottom);
            Inset(fill.rectTransform, 3f, 3f, 3f, 9f);
            var text = Title(root, title, fontD, Theme.OnColor, 2.5f, 4f);
            Ui.PlaceD(text.rectTransform, Ui.C, new Vector2(0f, 2.5f), new Vector2(barW, 40f));
            return root;
        }

        /// <summary>One end of a ribbon, 50 x 52: the colour with a 3 px navy line and a notch 22 % deep.</summary>
        static Sprite Tail(bool right, Color color)
        {
            string key = "tail" + (right ? "R" : "L") + ColorUtility.ToHtmlStringRGB(color);
            Sprite sp;
            if (baked.TryGetValue(key, out sp) && sp != null) return sp;
            const int w = 150, h = 156; // 3 px per design px
            return baked[key] = Bake(w, h, (x, y) =>
            {
                float u = right ? w - x : x; // 0 = the notched outer end
                float notch = 0.22f * w * (1f - Mathf.Abs(y - h * 0.5f) / (h * 0.5f));
                float inside = u - notch;
                if (inside <= 0f) return Color.clear;
                float line = Mathf.Min(Mathf.Min(inside, w - u), Mathf.Min(y, h - y));
                Color c = line < 9f ? Theme.Navy : color;
                c.a = Mathf.Clamp01(inside);
                return c;
            });
        }

        // ------------------------------------------------------------------ popup frame

        public const float PopupPanelY = 29f; // the panel's top in a popup card; the ribbon sits over this edge

        /// <summary>
        /// A popup in the Settings look: a new 390 x h rect centred on parent (place content in it with At), a 342 wide
        /// panel from PopupPanelY to its bottom and the ribbon title over the panel's top edge.
        /// </summary>
        public static RectTransform PopupCard(Transform parent, float h, float barW, Color top, Color bottom, Color edge,
                                              string title, float fontD)
        {
            var card = Ui.New(parent, "Card");
            Ui.PlaceD(card, Ui.C, Vector2.zero, new Vector2(390f, h));
            var panel = Ui.New(card, "Panel");
            Panel(panel, 30f);
            At(panel, 24f, PopupPanelY, 342f, h - PopupPanelY);
            var ribbon = Ribbon(card, barW, top, bottom, edge, title, fontD);
            ribbon.anchoredPosition = new Vector2(0f, -Theme.D(PopupPanelY - 1f));
            return card;
        }

        /// <summary>The reskin's navy dim for an IsPopup screen: recolours the backdrop GameApp put behind root.</summary>
        public static void DimPopup(RectTransform root)
        {
            root.parent.GetComponent<Image>().color = Theme.WinDim;
        }

        // ------------------------------------------------------------------ tab bar

        public const float TabsH = 110f, TabBarH = 96f; // the selected tab is raised TabsH - TabBarH above the bar

        /// <summary>
        /// The Shapes / Home / Themes tab bar, 390 x TabsH (place the returned rect): the selected tab (0..2) is raised
        /// and gold. onTap gets the tab tapped; the selected one does nothing.
        /// </summary>
        public static RectTransform TabBar(Transform parent, int selected, Action<int> onTap)
        {
            var tabs = Ui.New(parent, "Tabs");

            var bar = Box(tabs, "Bar", Theme.Navy, 0.5f);
            bar.raycastTarget = true;
            At(bar.rectTransform, 0f, TabsH - TabBarH, 390f, TabBarH);
            var blue = Gradient(Box(bar.rectTransform, "Fill", Color.white, 0.5f), Theme.TabTop, Theme.TabBottom);
            Inset(blue.rectTransform, 0f, 4f, 0f, 0f);
            var light = Box(bar.rectTransform, "Light", new Color(1f, 1f, 1f, 0.25f), 0.5f);
            At(light.rectTransform, 0f, 4f, 390f, 3f);

            var on = TopBox(tabs, "Selected", Theme.Navy, 22f);
            At(on.rectTransform, 8f + 130f * selected, 0f, 114f, 104f);
            var shine = Gradient(TopBox(on.rectTransform, "Shine", Color.white, 19f),
                                 Color.Lerp(Theme.TabOnTop, Color.white, 0.5f), Color.Lerp(Theme.TabOnBottom, Color.white, 0.5f));
            Inset(shine.rectTransform, 3f, 3f, 3f, 3f);
            var body = Gradient(TopBox(on.rectTransform, "Body", Color.white, 19f), Theme.TabOnTop, Theme.TabOnBottom);
            Inset(body.rectTransform, 3f, 7f, 3f, 3f);

            string[] labels = { "Shapes", "Home", "Themes" }, icons = { "heart", "house", "palette" };
            float[] sizes = { 28f, 31f, 31f };
            for (int i = 0; i < 3; i++)
            {
                bool sel = i == selected;
                var hit = Ui.Img(tabs, "Tab_" + labels[i], null, Color.clear);
                var rt = hit.rectTransform;
                At(rt, 130f * i, 0f, 130f, TabsH);
                var ic = Icon(rt, icons[i], sizes[i] * (sel ? 1.35f : 1f));
                ic.rectTransform.anchoredPosition = new Vector2(0f, Theme.D(TabsH * 0.5f - (sel ? 34f : 52f)));
                var t = Title(rt, labels[i], sel ? 19f : 16f, Theme.OnColor, 2f, 3.5f);
                Ui.PlaceD(t.rectTransform, Ui.TC, Ui.C, new Vector2(0f, sel ? -74.5f : -80.8f), new Vector2(130f, 26f));

                var btn = hit.gameObject.AddComponent<Button>();
                btn.targetGraphic = hit;
                btn.transition = Selectable.Transition.None;
                hit.gameObject.AddComponent<PressScale>();
                int tab = i;
                btn.onClick.AddListener(() =>
                {
                    Sfx.Play(Sfx.Id.Click);
                    if (tab != selected) onTap(tab);
                });
            }
            return tabs;
        }

        /// <summary>Places rt like the designs' HTML: left / top / width / height from the parent's top-left (centre pivot).</summary>
        public static void At(RectTransform rt, float x, float y, float w, float h)
        {
            Ui.PlaceD(rt, Ui.TL, Ui.C, new Vector2(x + w * 0.5f, -(y + h * 0.5f)), new Vector2(w, h));
        }

        // ------------------------------------------------------------------ star and card

        // the designs' star in its 24 x 24 viewBox (y down)
        static readonly Vector2[] StarPath =
        {
            new Vector2(12f, 1.8f), new Vector2(15.1f, 8.1f), new Vector2(22f, 9.1f), new Vector2(17f, 14f), new Vector2(18.2f, 20.9f),
            new Vector2(12f, 17.6f), new Vector2(5.8f, 20.9f), new Vector2(7f, 14f), new Vector2(2f, 9.1f), new Vector2(8.9f, 8.1f),
        };

        /// <summary>A small star: vertical gradient and a navy outline (1.6 of 24, round joins).</summary>
        public static Sprite Star(Color top, Color bottom)
        {
            string key = "star" + ColorUtility.ToHtmlStringRGB(top) + ColorUtility.ToHtmlStringRGB(bottom);
            Sprite sp;
            if (baked.TryGetValue(key, out sp) && sp != null) return sp;
            const int size = 96; // 4 px per viewBox unit
            const float unit = size / 24f, half = 0.8f;
            return baked[key] = Bake(size, size, (px, py) =>
            {
                var p = new Vector2(px, py) / unit;
                bool inside = false;
                float d = float.MaxValue;
                for (int i = 0, j = StarPath.Length - 1; i < StarPath.Length; j = i++)
                {
                    Vector2 a = StarPath[j], b = StarPath[i];
                    d = Mathf.Min(d, Segment(p, a, b));
                    if ((a.y > p.y) != (b.y > p.y) && p.x < a.x + (b.x - a.x) * (p.y - a.y) / (b.y - a.y)) inside = !inside;
                }
                if (inside) d = -d;
                Color fill = Color.Lerp(top, bottom, Mathf.InverseLerp(1.8f, 20.9f, p.y));
                Color c = Color.Lerp(fill, Theme.Navy, Mathf.Clamp01((d + half) * unit + 0.5f));
                c.a = Mathf.Clamp01((half - d) * unit + 0.5f);
                return c;
            });
        }

        /// <summary>
        /// A whole small card as one sprite, w x (h + lipD) design px: fill (may be see-through), 3 px navy border and
        /// the navy lip below it (CSS "0 lipD 0": only outside the box, so a see-through fill stays see-through).
        /// </summary>
        public static Sprite CardFace(float w, float h, float radiusD, float lipD, Color top, Color bottom)
        {
            string key = "card" + w + "/" + h + "/" + radiusD + "/" + lipD + ColorUtility.ToHtmlStringRGBA(top) + ColorUtility.ToHtmlStringRGBA(bottom);
            Sprite sp;
            if (baked.TryGetValue(key, out sp) && sp != null) return sp;
            float hx = w * 0.5f, hy = h * 0.5f;
            return baked[key] = Bake(Mathf.RoundToInt(w * BakePerD), Mathf.RoundToInt((h + lipD) * BakePerD), (px, py) =>
            {
                float x = px / BakePerD - hx, y = py / BakePerD - hy;
                float d = BoxDistance(x, y, hx, hy, radiusD);
                float box = Mathf.Clamp01(0.5f - d * BakePerD);
                float lip = Mathf.Clamp01(0.5f - BoxDistance(x, y - lipD, hx, hy, radiusD) * BakePerD) * (1f - box);
                Color c = Color.Lerp(Color.Lerp(top, bottom, (y + hy) / h), Theme.Navy,
                                     Mathf.Clamp01((d + ButtonBorder) * BakePerD + 0.5f));
                float a = c.a * box;
                Color o = a + lip > 0f ? Color.Lerp(Theme.Navy, c, a / (a + lip)) : Theme.Navy;
                o.a = a + lip;
                return o;
            });
        }

        // ------------------------------------------------------------------ icons

        const float IconPad = 304f / 256f; // the PNGs have room for the outline around Phosphor's 256 box

        /// <summary>
        /// A Phosphor icon (Resources/Icons/Phosphor/ph_name, colours and navy outline baked in); sizeD = the size of
        /// Phosphor's own box. Centred on its parent; move it with anchoredPosition.
        /// </summary>
        public static Image Icon(Transform parent, string name, float sizeD)
        {
            var sp = Resources.Load<Sprite>("Icons/Phosphor/ph_" + name);
            var img = Ui.Img(parent, "ph_" + name, sp, sp != null ? Color.white : Color.clear);
            img.raycastTarget = false;
            Ui.PlaceD(img.rectTransform, Ui.C, Vector2.zero, Vector2.one * (sizeD * IconPad));
            return img;
        }
    }

    /// <summary>
    /// An icon, an outlined label and an optional tail (a badge), kept centred as one block on parent. Set() changes
    /// the text and centres the block again.
    /// </summary>
    public sealed class IconLabel
    {
        public readonly Image icon;
        public readonly Text text;
        public RectTransform tail;
        readonly float iconD, gapD;
        float tailD;

        public IconLabel(Transform parent, string iconName, float iconSizeD, string label, float fontD, float gap = 8f)
        {
            iconD = iconSizeD;
            gapD = gap;
            icon = ReskinKit.Icon(parent, iconName, iconSizeD);
            text = ReskinKit.Title(parent, label, fontD, Theme.OnColor, 2f, 3.5f);
            Ui.PlaceD(text.rectTransform, Ui.C, Vector2.zero, new Vector2(10f, fontD * 1.4f));
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            Set(label);
        }

        public void SetTail(RectTransform rt, float widthD)
        {
            tail = rt;
            tailD = widthD;
            Set(text.text);
        }

        public void Set(string label)
        {
            text.text = label;
            float textW = text.preferredWidth / Theme.K;
            float x = -(iconD + gapD + textW + (tail != null ? gapD + tailD : 0f)) * 0.5f;
            icon.rectTransform.anchoredPosition = new Vector2(Theme.D(x + iconD * 0.5f), 0f);
            x += iconD + gapD;
            text.rectTransform.anchoredPosition = new Vector2(Theme.D(x + textW * 0.5f), Theme.D(1f));
            if (tail != null) tail.anchoredPosition = new Vector2(Theme.D(x + textW + gapD + tailD * 0.5f), 0f);
        }
    }

    /// <summary>Colours a graphic top -> bottom over its rect (exact on sliced images: the gradient is linear).</summary>
    public class VerticalGradient : BaseMeshEffect
    {
        public Color top = Color.white, bottom = Color.white;

        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive()) return;
            Rect r = graphic.rectTransform.rect;
            var v = new UIVertex();
            for (int i = 0; i < vh.currentVertCount; i++)
            {
                vh.PopulateUIVertex(ref v, i);
                Color c = Color.Lerp(bottom, top, Mathf.InverseLerp(r.yMin, r.yMax, v.position.y));
                c.a *= v.color.a / 255f;
                v.color = c;
                vh.SetUIVertex(v, i);
            }
        }
    }

    /// <summary>
    /// Pressed 3D button: the face goes down 4 px onto its navy block and squashes; on release it springs back.
    /// </summary>
    public class Press3D : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        public RectTransform face;
        const float Down = 4f, SquashX = 1.03f, SquashY = 0.94f, Spring = 0.18f;
        bool held;
        float release = -1f;

        public void OnPointerDown(PointerEventData e)
        {
            held = true;
            release = -1f;
            Pose(Down, SquashX, SquashY);
        }

        public void OnPointerUp(PointerEventData e) { Release(); }
        public void OnPointerExit(PointerEventData e) { Release(); }

        void Release()
        {
            if (!held) return;
            held = false;
            release = 0f;
        }

        void Update()
        {
            if (release < 0f) return;
            release += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(release / Spring);
            float w = Mathf.Cos(k * Mathf.PI * 1.5f) * (1f - k); // 1 -> a small overshoot -> 0
            Pose(Down * Mathf.Max(0f, w), 1f + (SquashX - 1f) * w, 1f + (SquashY - 1f) * w);
            if (k >= 1f) release = -1f;
        }

        void OnDisable()
        {
            held = false;
            release = -1f;
            Pose(0f, 1f, 1f);
        }

        void Pose(float down, float sx, float sy)
        {
            if (face == null) return;
            face.anchoredPosition = new Vector2(0f, -Theme.D(down));
            face.localScale = new Vector3(sx, sy, 1f);
        }
    }

    /// <summary>A gentle, endless scale pulse (unscaled time).</summary>
    public class Pulse : MonoBehaviour
    {
        const float Period = 1.8f, Amount = 0.03f;

        void Update()
        {
            float s = 1f + Amount * (0.5f - 0.5f * Mathf.Cos(Time.unscaledTime * Mathf.PI * 2f / Period));
            transform.localScale = new Vector3(s, s, 1f);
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
