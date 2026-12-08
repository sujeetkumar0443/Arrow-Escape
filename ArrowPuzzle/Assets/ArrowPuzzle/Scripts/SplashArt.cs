using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.UI;

namespace ArrowPuzzle
{
    /// <summary>
    /// The splash's sun made of arrows (ReskinDesign/Splash.html, 280 x 300 design px). Apply(t, dt) animates it: the
    /// arrows slide in along their own paths, then now and then one whose way is clear escapes straight off, like in
    /// the game, and later slides back in.
    /// </summary>
    public class SplashSun
    {
        public const float WidthD = 280f, HeightD = 300f;
        public const float EscapeFrom = 1.3f;          // first escape (s)
        const float EscapeEvery = 0.4f;
        const float GrowTime = 0.45f, GrowStagger = 0.03f, GrowFrom = 0.05f;
        const float RayD = 600f;                       // the straight run off the picture
        const float FadeFromD = 110f, FadeToD = 260f;  // an escaping arrow fades over this travel
        const float AwayTime = 1.1f;                   // gone this long before it slides back in
        const float ClearD = 8f;                       // an arrow this close to the way out blocks it

        enum State { Growing, Idle, Escaping, Away }

        class Arrow
        {
            public ArrowGraphic g;
            public List<Vector2> path;      // design px, y down, tail to head, then the way out
            public float[] cum;
            public float len;               // length of the arrow itself
            public State state;
            public float t;                 // time in this state
            public readonly List<int> blockers = new List<int>();
        }

        readonly List<Arrow> arrows = new List<Arrow>();
        readonly List<Vector2> slice = new List<Vector2>(), draw = new List<Vector2>();
        readonly System.Random rng = new System.Random(5);
        float nextEscape;

        public static SplashSun Build(RectTransform parent)
        {
            var sun = new SplashSun();
            foreach (var row in Data)
            {
                var part = row.Split(';');
                var a = new Arrow { path = Parse(part[1]) };
                var head = part[2].Split(' ');
                Vector2 end = a.path[a.path.Count - 1], tip = new Vector2(Num(head[0]), Num(head[1]));
                if (Mathf.Abs(tip.x - end.x) > Mathf.Abs(tip.y - end.y)) tip.y = end.y; else tip.x = end.x; // straight on
                a.path.Add(tip);
                a.len = Poly.Length(a.path);

                var rt = Ui.New(parent, "Arrow");
                Ui.PlaceD(rt, Ui.TL, Ui.TL, Vector2.zero, Vector2.zero);
                a.g = rt.gameObject.AddComponent<ArrowGraphic>();
                a.g.raycastTarget = false;
                a.g.color = Theme.SplashArrows[part[0][0] - '0'];
                a.g.thickness = Theme.D(6f);
                a.g.headSize = Theme.D(10.5f);
                a.g.widthFactor = 0.59f;
                sun.arrows.Add(a);
            }
            sun.FindBlockers();
            foreach (var a in sun.arrows)
            {
                Vector2 end = a.path[a.path.Count - 1], dir = (end - a.path[a.path.Count - 2]).normalized;
                a.path.Add(end + dir * RayD);
                a.cum = Poly.Cum(a.path);
            }
            sun.Reset();
            return sun;
        }

        /// <summary>For each arrow: which others lie on the straight line out from its head.</summary>
        void FindBlockers()
        {
            var near = new List<Vector2>();
            for (int i = 0; i < arrows.Count; i++)
            {
                var p = arrows[i].path;
                Vector2 head = p[p.Count - 1], dir = (head - p[p.Count - 2]).normalized;
                for (int j = 0; j < arrows.Count; j++)
                {
                    if (i == j) continue;
                    var q = arrows[j].path;
                    var cum = Poly.Cum(q);
                    for (float s = 0f; s <= cum[cum.Length - 1]; s += 3f)
                    {
                        Vector2 d = Poly.PointAt(q, cum, s) - head;
                        float along = Vector2.Dot(d, dir);
                        if (along <= 0f || (d - dir * along).magnitude > ClearD) continue;
                        arrows[i].blockers.Add(j);
                        break;
                    }
                }
            }
        }

        public void Reset()
        {
            nextEscape = EscapeFrom;
            for (int i = 0; i < arrows.Count; i++)
            {
                var a = arrows[i];
                a.state = State.Growing;
                a.t = -(GrowFrom + (i * 7 % arrows.Count) * GrowStagger); // a scattered order
                Show(a, 0f, 0f, 0f);
            }
        }

        public void Apply(float t, float dt)
        {
            if (t >= nextEscape)
            {
                nextEscape += EscapeEvery;
                Escape();
            }
            foreach (var a in arrows)
            {
                if (a.state == State.Idle) continue;
                a.t += dt;
                if (a.state == State.Growing)
                {
                    float k = Mathf.Clamp01(a.t / GrowTime);
                    Show(a, 0f, a.len * (1f - (1f - k) * (1f - k)), 1f);
                    if (k >= 1f) a.state = State.Idle;
                }
                else if (a.state == State.Escaping)
                {
                    float go = 60f * a.t + 700f * a.t * a.t; // speeds up
                    Show(a, go, go + a.len, Mathf.InverseLerp(FadeToD, FadeFromD, go));
                    if (go >= FadeToD) { a.state = State.Away; a.t = 0f; }
                }
                else if (a.t >= AwayTime) { a.state = State.Growing; a.t = 0f; }
            }
        }

        void Escape()
        {
            var free = new List<Arrow>();
            foreach (var a in arrows)
            {
                if (a.state != State.Idle) continue;
                bool clear = true;
                foreach (int j in a.blockers) clear &= arrows[j].state == State.Away || arrows[j].state == State.Escaping;
                if (clear) free.Add(a);
            }
            if (free.Count == 0) return;
            var pick = free[rng.Next(free.Count)];
            pick.state = State.Escaping;
            pick.t = 0f;
        }

        /// <summary>Draws the part of the arrow's path from s0 to s1.</summary>
        void Show(Arrow a, float s0, float s1, float alpha)
        {
            bool on = s1 - s0 > 3f && alpha > 0f;
            a.g.enabled = on;
            if (!on) return;
            var c = a.g.color;
            c.a = alpha;
            a.g.color = c;
            Poly.Slice(a.path, a.cum, s0, s1, slice);
            draw.Clear();
            foreach (var p in slice) draw.Add(new Vector2(Theme.D(p.x), -Theme.D(p.y)));
            a.g.SetPoints(draw);
        }

        static float Num(string s) { return float.Parse(s, CultureInfo.InvariantCulture); }

        /// <summary>"x y Lx y Qcx cy x y ..." (the SVG path without its M); curves become 5 straight pieces.</summary>
        static List<Vector2> Parse(string d)
        {
            var s = d.Replace("L", "L ").Replace("Q", "Q ").Split(' ');
            var res = new List<Vector2> { new Vector2(Num(s[0]), Num(s[1])) };
            for (int i = 2; i < s.Length; )
            {
                if (s[i] == "L")
                {
                    res.Add(new Vector2(Num(s[i + 1]), Num(s[i + 2])));
                    i += 3;
                    continue;
                }
                Vector2 a = res[res.Count - 1], c = new Vector2(Num(s[i + 1]), Num(s[i + 2])), b = new Vector2(Num(s[i + 3]), Num(s[i + 4]));
                for (int k = 1; k <= 5; k++)
                {
                    float u = k / 5f;
                    res.Add(Vector2.Lerp(Vector2.Lerp(a, c, u), Vector2.Lerp(c, b, u), u));
                }
                i += 5;
            }
            return res;
        }

        // "colour index ; path ; head centre", copied from Splash.html
        static readonly string[] Data =
        {
            "0;26.2 237.5 L54.6 237.5 Q61.2 237.5 61.2 230.8 L61.2 226.7 Q61.2 220.0 54.6 220.0 L43.8 220.0;42.2 220",
            "1;218.8 255.0 L218.8 244.2 Q218.8 237.5 225.4 237.5 L236.2 237.5;237.8 237.5",
            "2;201.2 237.5 L201.2 226.7 Q201.2 220.0 207.9 220.0 L218.8 220.0;220.3 220",
            "3;131.2 255.0 L142.1 255.0 Q148.8 255.0 148.8 261.6 L148.8 265.9 Q148.8 272.5 142.1 272.5 L137.9 272.5 Q131.2 272.5 131.2 279.1 L131.2 290.0;131.22 291.55",
            "0;113.8 255.0 L113.8 272.5;113.78 274.05",
            "1;236.2 62.5 L225.4 62.5 Q218.8 62.5 218.8 55.9 L218.8 45.0;218.78 43.45",
            "2;78.8 80.0 L107.1 80.0 Q113.8 80.0 113.8 73.3 L113.8 34.1 Q113.8 27.5 120.4 27.5 L124.6 27.5 Q131.2 27.5 131.2 20.9 L131.2 10.0;131.22 8.45",
            "3;61.2 62.5 L61.2 73.3 Q61.2 80.0 54.6 80.0 L50.4 80.0 Q43.8 80.0 43.8 73.3 L43.8 45.0;43.77 43.45",
            "0;148.8 185.0 L148.8 104.2 Q148.8 97.5 142.1 97.5 L137.9 97.5 Q131.2 97.5 131.2 90.8 L131.2 86.7 Q131.2 80.0 137.9 80.0 L142.1 80.0 Q148.8 80.0 148.8 73.3 L148.8 69.2 Q148.8 62.5 142.1 62.5 L137.9 62.5 Q131.2 62.5 131.2 55.9 L131.2 51.6 Q131.2 45.0 137.9 45.0 L142.1 45.0 Q148.8 45.0 148.8 38.4 L148.8 27.5;148.78 25.95",
            "1;131.2 237.5 L142.1 237.5 Q148.8 237.5 148.8 230.8 L148.8 202.5;148.78 200.95",
            "2;131.2 150.0 L131.2 213.3 Q131.2 220.0 124.6 220.0 L120.4 220.0 Q113.8 220.0 113.8 226.7 L113.8 237.5;113.78 239.05",
            "3;131.2 132.5 L131.2 121.7 Q131.2 115.0 124.6 115.0 L120.4 115.0 Q113.8 115.0 113.8 108.3 L113.8 104.2 Q113.8 97.5 107.1 97.5 L78.8 97.5;77.2 97.5",
            "0;61.2 97.5 L61.2 108.3 Q61.2 115.0 67.9 115.0 L72.1 115.0 Q78.8 115.0 78.8 121.7 L78.8 132.5;78.78 134.05",
            "1;96.2 115.0 L96.2 125.8 Q96.2 132.5 102.9 132.5 L107.1 132.5 Q113.8 132.5 113.8 139.2 L113.8 195.8 Q113.8 202.5 107.1 202.5 L102.9 202.5 Q96.2 202.5 96.2 209.2 L96.2 213.3 Q96.2 220.0 89.6 220.0 L85.4 220.0 Q78.8 220.0 78.8 213.3 L78.8 209.2 Q78.8 202.5 72.1 202.5 L67.9 202.5 Q61.2 202.5 61.2 195.8 L61.2 191.7 Q61.2 185.0 67.9 185.0 L89.6 185.0 Q96.2 185.0 96.2 178.3 L96.2 156.7 Q96.2 150.0 89.6 150.0 L85.4 150.0 Q78.8 150.0 78.8 156.7 L78.8 160.8 Q78.8 167.5 72.1 167.5 L26.2 167.5;24.7 167.5",
            "2;43.8 132.5 L54.6 132.5 Q61.2 132.5 61.2 139.2 L61.2 143.3 Q61.2 150.0 54.6 150.0 L32.9 150.0 Q26.2 150.0 26.2 143.3 L26.2 139.2 Q26.2 132.5 19.6 132.5 L15.4 132.5 Q8.8 132.5 8.8 139.2 L8.8 167.5;8.78 169.05",
            "3;218.8 80.0 L207.9 80.0 Q201.2 80.0 201.2 73.3 L201.2 62.5;201.22 60.95",
            "0;201.2 132.5 L247.1 132.5 Q253.8 132.5 253.8 139.2 L253.8 143.3 Q253.8 150.0 260.4 150.0 L271.2 150.0;272.8 150",
            "1;201.2 115.0 L201.2 104.2 Q201.2 97.5 194.6 97.5 L190.4 97.5 Q183.8 97.5 183.8 90.8 L183.8 86.7 Q183.8 80.0 177.1 80.0 L166.2 80.0;164.7 80",
            "2;166.2 97.5 L166.2 202.5;166.22 204.05",
            "3;166.2 220.0 L177.1 220.0 Q183.8 220.0 183.8 213.3 L183.8 115.0;183.78 113.45",
            "0;201.2 202.5 L201.2 174.2 Q201.2 167.5 207.9 167.5 L253.8 167.5;255.3 167.5",
            "1;201.2 150.0 L236.2 150.0;237.8 150",
        };
    }
}
