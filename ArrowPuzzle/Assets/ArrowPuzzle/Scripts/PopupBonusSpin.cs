using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace ArrowPuzzle
{
    /// <summary>
    /// Full-screen BONUS SPIN after a win, before Level complete (ScreenGame.OnWon opens it; the win is already saved,
    /// +25 coins included). "Game style" (ReskinDesign/Bonus.html): sky, arrow pattern, dim and slowly turning rays;
    /// the gold title; the eight-slice wheel with a fixed pointer, 16 blinking bulbs and twinkling sparkles; the
    /// "25 -> N" coin pill; green CLAIM xN (rewarded ad); "No thanks" (3 s after the swing starts); and the 300x250
    /// MREC under it (MrecSlot, MrecKind.Bonus; Level complete's MREC preloads meanwhile) - when it has a place,
    /// everything above it is laid out smaller. The wheel swings back and forth under the pointer, the slice under it is
    /// lit, and CLAIM stops it there. Claim completed: base x (N - 1) more coins, "COLLECTED!" for 1 s, then Level
    /// complete with GameApp.BonusMult = N (and its interstitial skipped once). No thanks: Level complete with
    /// BonusMult = 0. The hand-over is Close then Open (never from OnHide), and the banner stays hidden across it.
    /// Unscaled time; everything runs in one coroutine that OnHide stops.
    /// </summary>
    public class PopupBonusSpin : AppScreen
    {
        public override bool IsPopup { get { return true; } }

        // ---- the wheel: Choices multipliers, SwingStep degrees of swing each (a half turn in all), drawn on a full
        // wheel of 45 degree slices (clockwise from the top slice). The eighth slice (bottom) is never under the pointer.
        static readonly int[] Mult = { 1, 2, 8, 10, 8, 2, 1 };
        const int Choices = 7, Middle = 3, Segments = 8, ExtraMult = 2, Bulbs = 16;
        const float SwingStep = 180f / Choices, SegmentDeg = 360f / Segments, Gear = SegmentDeg / SwingStep;

        // ---- sizes (design px; wheel parts around its centre, y up)
        const float DiscR = 129f, RimR = 149f, HubR = 28f, BulbR = 138f, BulbD = 9f, LabelR = 84.5f, LabelFont = 30f;
        const float LitScale = 1.18f, LitAlpha = 0.32f, PointerY = 151f, BulbEvery = 0.6f, BulbDim = 0.35f;
        const float PillW = 170f, PillH = 52f, ClaimW = 300f, ClaimH = 86f, NoW = 150f, NoH = 48f, NoFont = 18f;
        const float PulseAmp = 0.03f, PulseSpeed = 5f;
        const float NoDelay = 3f, NoFade = 0.4f, NoSlide = 14f;
        const float RaySize = 800f, RaySpeed = 8f; // deg per s
        const float ToastW = 280f, ToastH = 40f, ToastIn = 0.15f, ToastHold = 1.4f, ToastOut = 0.3f;
        const string ToastText = "Ad not ready, try again";

        // ---- vertical layout, design px from the safe-area top (ApplyLayout). No ad: Bonus.html on 844, closing up
        // towards 693 (16:9); below that it all scales. With the MREC (top 564, higher only when the screen bottom forces
        // it) "No thanks" ends at 554, or 407 compact: the gap to the frame shrinks first, then the layout (MrecFit.Bonus).
        const float DesignH = 844f, ShortH = 693f;
        const float NoBottom = 554f, CNoBottom = 407f;

        // ---- opening (s since OnShow) and wheel timing
        const float FadeT = 0.25f, TitleT0 = 0.1f, TitleT1 = 0.45f, SubT0 = 0.3f, SubT1 = 0.55f;
        const float WheelT0 = 0.25f, WheelT1 = 0.65f, ClaimT0 = 0.5f, ClaimT1 = 0.8f, OpenDone = 0.8f, AdBeginT = 0.65f;
        const float SwingDeg = 78f, SwingPeriod = 2.2f, CollectedHold = 1f;

        enum Wheel { Idle, Swinging, Waiting, Collected } // Idle = before the opening is done (or after leaving)

        static Sprite discSprite, rimSprite, hubSprite, litSprite, pointerSprite;

        RectTransform safe, stage, rays, title, subtitle, wheel, disc, lit, pill, claimBox, claimRt, noBox, toast;
        CanvasGroup backGroup, titleGroup, subGroup, wheelGroup, pillGroup, claimGroup, noGroup, toastGroup;
        IconLabel claimLabel;
        Text claimAmount;
        readonly Text[] labels = new Text[Choices];
        readonly Image[] bulbs = new Image[Bulbs];
        readonly RectTransform[] sparkles = new RectTransform[6];
        readonly Image[] sparkleImg = new Image[6];
        MrecSlot mrec; // 300x250 MREC (or its shimmer) under "No thanks"

        float titleS = 1f, wheelS = 1f, noY = 752f, screenH; // current layout (ApplyLayout)
        bool adRoom;                                         // the MREC has a place on this show
        Wheel state;
        int highlighted = -1, wheelId;
        float t0, swingT, swingStartT, collectedT0 = -100f, toastT0 = -100f;
        bool noVisible, handingOver;
        Coroutine run;

        protected override void Build()
        {
            // full screen over the game (blocks taps to it): sky, arrow pattern, dim, fading in together
            var back = Ui.New(Root, "Back");
            Ui.Fill(back);
            backGroup = back.gameObject.AddComponent<CanvasGroup>();
            var sky = Ui.Img(back, "Sky", ReskinKit.Sky, Color.white);
            Ui.Fill(sky.rectTransform);
            ReskinKit.ArrowPattern(back);
            var dim = Ui.Img(back, "Dim", null, Theme.WinDim);
            Ui.Fill(dim.rectTransform);
            dim.raycastTarget = false;
            safe = Ui.New(Root, "Safe");
            Ui.FitSafeArea(safe);
            stage = Ui.New(safe, "Stage");
            Ui.Fill(stage);
            stage.pivot = Ui.TC;

            var burst = Ui.Img(stage, "Rays", ReskinKit.Rays, Color.white);
            burst.raycastTarget = false;
            rays = burst.rectTransform;
            Ui.PlaceD(rays, Ui.TC, Ui.C, Vector2.zero, new Vector2(RaySize, RaySize));

            BuildTitles();
            BuildWheel();
            BuildPill();
            BuildClaim();
            BuildNoThanks();
            BuildToast();

            mrec = MrecSlot.Create(safe, MrecKind.Bonus, "PopupBonusSpin", PlanMrec, t => ApplyLayout(t, false));
        }

        /// <summary>
        /// Where the MREC goes on this phone (MrecFit.Bonus): top at 564 (higher only when the bottom forces it), the gap
        /// under "No thanks" down to 24, then the layout compacts. Returns the compact amount t for ApplyLayout.
        /// </summary>
        MrecFit.Result PlanMrec()
        {
            return MrecFit.Bonus(Ads.MrecAvailableDesign, Ads.ScreenWidthDp, MrecFit.BonusAdTopD, NoBottom, CNoBottom);
        }

        // ------------------------------------------------------------------ build

        void BuildTitles()
        {
            var t = ReskinKit.Title(stage, "BONUS SPIN!", 54f, Theme.TitleGold, 4f, 5.5f);
            title = t.rectTransform;
            Ui.PlaceD(title, Ui.TC, Ui.C, Vector2.zero, new Vector2(390f, 66f));
            titleGroup = t.gameObject.AddComponent<CanvasGroup>();

            var sub = ReskinKit.Title(stage, "Win up to x10 coins", 20f, Theme.OnColor, 2f, 3.5f);
            subtitle = sub.rectTransform;
            Ui.PlaceD(subtitle, Ui.TC, Ui.C, Vector2.zero, new Vector2(390f, 28f));
            subGroup = sub.gameObject.AddComponent<CanvasGroup>();
        }

        /// <summary>
        /// Origin = the wheel's centre. The disc (slices, lit wedge, labels) turns; the gold rim, bulbs, hub, pointer and
        /// sparkles stay.
        /// </summary>
        void BuildWheel()
        {
            wheel = Ui.New(stage, "Wheel");
            Ui.PlaceD(wheel, Ui.TC, Ui.C, Vector2.zero, Vector2.one * (2f * RimR));
            wheelGroup = wheel.gameObject.AddComponent<CanvasGroup>();
            wheelGroup.blocksRaycasts = false;

            disc = Art(wheel, "Disc", DiscSprite(), Color.white, Vector2.zero, Vector2.one * (2f * DiscR)).rectTransform;
            var wedge = Art(disc, "Lit", LitSprite(), new Color(1f, 1f, 1f, LitAlpha), Vector2.zero, Vector2.one * (2f * DiscR));
            lit = wedge.rectTransform;

            for (int k = 0; k < Segments; k++)
            {
                int mult = k < Choices ? Mult[k] : ExtraMult;
                float deg = (k - Middle) * SegmentDeg; // clockwise from the top
                var l = ReskinKit.Title(disc, "x" + mult, LabelFont, Theme.OnColor, 2.5f, 2.5f);
                float a = deg * Mathf.Deg2Rad;
                Ui.PlaceD(l.rectTransform, Ui.C, Ui.C, new Vector2(Mathf.Sin(a), Mathf.Cos(a)) * LabelR, new Vector2(70f, 40f));
                l.rectTransform.localEulerAngles = new Vector3(0f, 0f, -deg);
                if (k < Choices) labels[k] = l;
            }

            Art(wheel, "Rim", RimSprite(), Color.white, Vector2.zero, Vector2.one * (2f * RimR));
            for (int b = 0; b < Bulbs; b++)
            {
                float a = b * (360f / Bulbs) * Mathf.Deg2Rad;
                bulbs[b] = Art(wheel, "Bulb" + b, Theme.Circle, BulbColor(b), new Vector2(Mathf.Sin(a), Mathf.Cos(a)) * BulbR,
                               new Vector2(BulbD, BulbD));
            }
            Art(wheel, "Hub", HubSprite(), Color.white, Vector2.zero, Vector2.one * (2f * HubR));
            Art(wheel, "Pointer", PointerSprite(), Color.white, new Vector2(0f, PointerY), new Vector2(48f, 58f));

            // twinkling gold sparkles around the wheel: (x, y, size) from its centre
            float[,] sp = { { -150f, 112f, 22f }, { 148f, 124f, 17f }, { -166f, -34f, 15f }, { 168f, -12f, 20f }, { -136f, -132f, 14f }, { 138f, -128f, 16f } };
            for (int i = 0; i < sparkles.Length; i++)
            {
                sparkleImg[i] = Art(wheel, "Sparkle" + i, WinArt.Sparkle, Theme.TitleGold, new Vector2(sp[i, 0], sp[i, 1]), new Vector2(sp[i, 2], sp[i, 2]));
                sparkles[i] = sparkleImg[i].rectTransform;
            }
        }

        /// <summary>Navy pill: coin, the win's coins, an arrow, and what the lit multiplier would make of them.</summary>
        void BuildPill()
        {
            var img = ReskinKit.Box(stage, "CoinPill", Theme.PillFill, PillH * 0.5f);
            pill = img.rectTransform;
            Ui.PlaceD(pill, Ui.TC, Ui.C, Vector2.zero, new Vector2(PillW, PillH));
            Ui.Fill(ReskinKit.Outline(pill, Theme.Navy, PillH * 0.5f, 3f).rectTransform);
            ReskinKit.Icon(pill, "coin", 32f).rectTransform.anchoredPosition = new Vector2(Theme.D(-56f), 0f);
            var from = ReskinKit.Title(pill, Save.WinCoins.ToString(), 28f, Theme.OnColor, 2f, 3.5f);
            Ui.PlaceD(from.rectTransform, Ui.C, new Vector2(-18f, 1f), new Vector2(44f, 36f));
            ReskinKit.Icon(pill, "caret_right", 18f).rectTransform.anchoredPosition = new Vector2(Theme.D(10f), 0f);
            claimAmount = ReskinKit.Title(pill, "", 28f, Theme.OnColor, 2f, 3.5f);
            claimAmount.alignment = TextAnchor.MiddleLeft;
            Ui.PlaceD(claimAmount.rectTransform, Ui.C, new Vector2(52f, 1f), new Vector2(60f, 36f));
            pillGroup = img.gameObject.AddComponent<CanvasGroup>();
        }

        /// <summary>Green CLAIM xN; pulses inside its box (the layout scales the button in it) and has the shine sweep.</summary>
        void BuildClaim()
        {
            claimBox = Ui.New(stage, "ClaimBox");
            Ui.PlaceD(claimBox, Ui.TC, Ui.C, Vector2.zero, new Vector2(ClaimW, ClaimH));
            RectTransform inside;
            claimRt = ReskinKit.Button3D(claimBox, "Btn_Claim", Theme.GreenTop, Theme.GreenBottom, Theme.GreenEdge, 28f,
                                         27f, 26f, OnClaim, out inside);
            Ui.PlaceD(claimRt, Ui.C, Vector2.zero, new Vector2(ClaimW, ClaimH));
            claimLabel = new IconLabel(inside, "video", 32f, "CLAIM x10", 38f);
            ReskinKit.AddShine(claimRt, OpenDone);
            claimGroup = claimBox.gameObject.AddComponent<CanvasGroup>();
        }

        /// <summary>"No thanks": plain see-through white text.</summary>
        void BuildNoThanks()
        {
            noBox = Ui.New(stage, "NoThanksBox");
            Ui.PlaceD(noBox, Ui.TC, Ui.C, Vector2.zero, new Vector2(NoW, NoH));
            var no = Ui.Btn(noBox, "No thanks", Color.clear, WithAlpha(Theme.OnColor, 0.75f), NoFont, NoH * 0.5f, Color.clear, 0f,
                            OnNoThanks, null, 24f, Weight.Bold);
            Ui.Fill((RectTransform)no.transform);
            noGroup = noBox.gameObject.AddComponent<CanvasGroup>();
        }

        /// <summary>White pill with navy text over the subtitle (covers nothing tappable), fades in, holds, fades out.</summary>
        void BuildToast()
        {
            var img = ReskinKit.Box(stage, "Toast", Theme.PanelTop, ToastH * 0.5f);
            toast = img.rectTransform;
            Ui.PlaceD(toast, Ui.TC, Ui.C, Vector2.zero, new Vector2(ToastW, ToastH));
            Ui.Fill(Ui.Label(toast, ToastText, 16f, Theme.Navy, Weight.Bold).rectTransform);
            toastGroup = img.gameObject.AddComponent<CanvasGroup>();
            toastGroup.blocksRaycasts = false;
            toastGroup.alpha = 0f;
        }

        static Image Art(RectTransform parent, string name, Sprite sprite, Color c, Vector2 posD, Vector2 sizeD)
        {
            var img = Ui.Img(parent, name, sprite, c);
            img.raycastTarget = false;
            Ui.PlaceD(img.rectTransform, Ui.C, Ui.C, posD, sizeD);
            return img;
        }

        // ------------------------------------------------------------------ baked wheel art (Bonus.html's SVG)

        const float PerD = 2.5f; // baked pixels per design px

        /// <summary>A square sprite of radius r design px; paint gets design px from the centre (y up) and the distance.</summary>
        static Sprite Round(float r, System.Func<float, float, float, Color> paint)
        {
            int size = Mathf.CeilToInt(2f * r * PerD);
            float unit = 2f * r / size;
            return ReskinKit.Bake(size, size, (px, py) =>
            {
                float x = px * unit - r, y = r - py * unit;
                return paint(x, y, Mathf.Sqrt(x * x + y * y));
            });
        }

        /// <summary>1 inside (d &lt; 0), 0 outside, one baked pixel soft.</summary>
        static float Cover(float d) { return Mathf.Clamp01(0.5f - d * PerD); }

        /// <summary>Degrees clockwise from the top, 0 .. 360.</summary>
        static float Clock(float x, float y) { return Mathf.Repeat(Mathf.Atan2(x, y) * Mathf.Rad2Deg, 360f); }

        static Color SegmentColor(int k)
        {
            if (k >= Choices) return Theme.PurpleBottom;
            switch (Mult[k])
            {
                case 10: return Theme.GameArrows[0];
                case 8: return Theme.OrangeBottom;
                case 2: return Theme.BlueBottom;
                default: return Theme.GameArrows[2];
            }
        }

        static Sprite DiscSprite()
        {
            if (discSprite != null) return discSprite;
            return discSprite = Round(DiscR, (x, y, r) =>
            {
                float turn = Clock(x, y) + (Middle + 0.5f) * SegmentDeg; // 0 = where choice 0 starts
                int k = (int)(Mathf.Repeat(turn, 360f) / SegmentDeg) % Segments;
                float into = Mathf.Repeat(turn, SegmentDeg);
                float line = Mathf.Min(into, SegmentDeg - into) * Mathf.Deg2Rad * r; // px to the nearest slice edge
                Color c = Color.Lerp(SegmentColor(k), Theme.Navy, Cover(line - 1.5f));
                c.a = Cover(r - DiscR);
                return c;
            });
        }

        /// <summary>The top slice, white (tinted see-through): lights the choice under the pointer.</summary>
        static Sprite LitSprite()
        {
            if (litSprite != null) return litSprite;
            return litSprite = Round(DiscR, (x, y, r) =>
            {
                float off = Mathf.Abs(Mathf.DeltaAngle(Clock(x, y), 0f));
                float side = (off - SegmentDeg * 0.5f) * Mathf.Deg2Rad * r;
                return new Color(1f, 1f, 1f, Cover(side + 1.5f) * Cover(r - (DiscR - 1.5f)));
            });
        }

        /// <summary>Gold ring 129..147 with a navy line inside (3 px) and outside (4 px); the middle is clear.</summary>
        static Sprite RimSprite()
        {
            if (rimSprite != null) return rimSprite;
            return rimSprite = Round(RimR, (x, y, r) =>
            {
                float navy = Mathf.Max(Cover(Mathf.Abs(r - 129f) - 1.5f), Cover(Mathf.Abs(r - 147f) - 2f));
                Color c = Color.Lerp(Theme.YellowBottom, Theme.Navy, navy);
                c.a = Cover(r - RimR) * Cover(127.5f - r);
                return c;
            });
        }

        static Sprite HubSprite()
        {
            if (hubSprite != null) return hubSprite;
            return hubSprite = Round(HubR, (x, y, r) =>
            {
                Color c = Color.Lerp(Theme.YellowBottom, Theme.Navy, Cover(24f - r));
                c.a = Cover(r - HubR);
                return c;
            });
        }

        /// <summary>The red pointer: a triangle (4,4) (44,4) (24,54) in a 48 x 58 box (y down) with a 4 px navy line.</summary>
        static Sprite PointerSprite()
        {
            if (pointerSprite != null) return pointerSprite;
            Vector2[] tri = { new Vector2(4f, 4f), new Vector2(44f, 4f), new Vector2(24f, 54f) };
            return pointerSprite = ReskinKit.Bake(144, 174, (px, py) => // 3 px per design px
            {
                var p = new Vector2(px, py) / 3f;
                float d = float.MaxValue;
                bool inside = true;
                for (int i = 0; i < 3; i++)
                {
                    Vector2 a = tri[i], ab = tri[(i + 1) % 3] - a, ap = p - a;
                    d = Mathf.Min(d, Vector2.Distance(p, a + ab * Mathf.Clamp01(Vector2.Dot(ap, ab) / ab.sqrMagnitude)));
                    if (ab.x * ap.y - ab.y * ap.x < 0f) inside = false;
                }
                if (inside) d = -d;
                Color c = Color.Lerp(Theme.GameArrows[0], Theme.Navy, Mathf.Clamp01((d + 2f) * 3f + 0.5f));
                c.a = Mathf.Clamp01((2f - d) * 3f + 0.5f);
                return c;
            });
        }

        static Color BulbColor(int b) { return b % 2 == 0 ? Theme.OnColor : Theme.YellowTop; }

        // ------------------------------------------------------------------ layout

        /// <summary>
        /// Without an ad: the design, closed up on shorter screens (t is 0). With one: the smaller layout at compact
        /// amount t (0 = "No thanks" ends at 554, 1 = at 407).
        /// </summary>
        void ApplyLayout(float t, bool log = true)
        {
            float titleY, subY, subS, wheelY, pillY, pillS, claimY, claimS, scale = 1f;
            if (adRoom)
            {
                titleY = Mathf.Lerp(44f, 28f, t);
                titleS = Mathf.Lerp(0.8f, 0.6f, t);
                subY = Mathf.Lerp(80f, 56f, t);
                subS = Mathf.Lerp(0.85f, 0.75f, t);
                wheelY = Mathf.Lerp(222f, 154f, t);
                wheelS = Mathf.Lerp(0.72f, 0.5f, t);
                pillY = Mathf.Lerp(362f, 250f, t);
                pillS = Mathf.Lerp(0.8f, 0.75f, t);
                claimY = Mathf.Lerp(442f, 308f, t);
                claimS = Mathf.Lerp(0.8f, 0.72f, t);
                noY = Mathf.Lerp(NoBottom, CNoBottom, t) - NoH * 0.5f;
            }
            else
            {
                float h = screenH > 0f ? screenH / Theme.K : DesignH;
                scale = Mathf.Min(1f, h / ShortH);
                h /= scale;
                float k = Mathf.Clamp01((DesignH - h) / (DesignH - ShortH));
                float down = Mathf.Max(0f, h - DesignH) * 0.5f; // taller than the design: centred
                titleY = down + Mathf.Lerp(93f, 58f, k);
                subY = down + Mathf.Lerp(141f, 101f, k);
                wheelY = down + Mathf.Lerp(356f, 290f, k);
                wheelS = Mathf.Lerp(1f, 0.9f, k);
                pillY = down + Mathf.Lerp(566f, 470f, k);
                claimY = down + Mathf.Lerp(663f, 562f, k);
                noY = down + Mathf.Lerp(752f, 640f, k);
                titleS = subS = pillS = claimS = 1f;
            }

            stage.localScale = new Vector3(scale, scale, 1f);
            SetY(title, titleY);
            SetY(subtitle, subY);
            SetY(toast, subY);
            subtitle.localScale = Vector3.one * subS;
            SetY(wheel, wheelY);
            SetY(rays, wheelY + 24f);
            SetY(pill, pillY);
            pill.localScale = Vector3.one * pillS;
            SetY(claimBox, claimY);
            claimRt.localScale = new Vector3(claimS, claimS, 1f);
            SetY(noBox, noY);
            if (log)
                Debug.Log("[ArrowPuzzle] PopupBonusSpin layout" + (adRoom ? " with MREC, t " + t.ToString("0.##") : "") + ": wheel x" +
                          wheelS.ToString("0.00") + ", No thanks bottom " + (noY + NoH * 0.5f).ToString("0"));
        }

        static void SetY(RectTransform rt, float yD)
        {
            rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, -Theme.D(yD));
        }

        // ------------------------------------------------------------------ show / hide

        public override void OnShow()
        {
            MusicPlayer.Duck(MusicPlayer.WinDuck);
            Ads.Banner(false, "PopupBonusSpin"); // stays hidden into Level complete; given back only on other exits (OnHide)
            Ui.FitSafeArea(safe);
            Canvas.ForceUpdateCanvases();
            screenH = safe.rect.height;
            // does the MREC get a place this time? (the same checks as MrecSlot.Plan) -> the smaller layout above it
            var adState = Ads.GetMrecState(MrecKind.Bonus);
            adRoom = adState != MrecState.Off && adState != MrecState.Failed && PlanMrec().Fits;
            // the ad's place decides how much room the rest has: shrink the gap, then the layout, never the ad
            ApplyLayout(mrec.Plan());
            MrecSlot.Preload(MrecKind.Win); // Level complete's MREC loads while the wheel spins

            wheelId++;
            state = Wheel.Idle;
            swingT = 0f;
            noVisible = false;
            handingOver = false;
            collectedT0 = toastT0 = -100f;
            claimLabel.icon.enabled = true;
            highlighted = -1;
            SetPointer(0f); // x10 under the pointer until the swing starts; sets Claim and the pill

            t0 = Time.unscaledTime;
            Apply(0f);
            if (run != null) GameApp.I.StopCoroutine(run);
            run = GameApp.I.StartCoroutine(Run());
        }

        public override void OnHide()
        {
            MusicPlayer.Duck(1f); // Level complete ducks again in its OnShow
            if (run != null) GameApp.I.StopCoroutine(run); // the swing, bulbs, toast and hand-over timer all live in Run
            run = null;
            if (state == Wheel.Swinging) state = Wheel.Idle;
            toastGroup.alpha = 0f;
            mrec.End(); // destroyed before Level complete shows its own MREC
            if (handingOver) return; // Level complete opens next and keeps the banner hidden
            var game = GameApp.I.Get<ScreenGame>();
            if (game != null) game.RestoreBanner("PopupBonusSpin");
            else Ads.Banner(true, "PopupBonusSpin");
        }

        /// <summary>Back: ignored until "No thanks" is visible (and while the video runs), then it acts like No thanks.</summary>
        public override bool OnBack()
        {
            if (noVisible && state == Wheel.Swinging) OnNoThanks();
            return true;
        }

        // ------------------------------------------------------------------ per frame

        IEnumerator Run()
        {
            while (true) // until OnHide
            {
                Apply(Time.unscaledTime - t0);
                yield return null;
            }
        }

        void Apply(float t)
        {
            float now = Time.unscaledTime;

            // opening: background, title pop, subtitle and pill, wheel scale-in, Claim
            backGroup.alpha = Mathf.Clamp01(t / FadeT);
            float r = Mathf.Clamp01((t - TitleT0) / (TitleT1 - TitleT0));
            titleGroup.alpha = r;
            title.localScale = Vector3.one * (titleS * Mathf.LerpUnclamped(0.6f, 1f, EaseOutBack(r, 2.2f)));
            subGroup.alpha = pillGroup.alpha = Mathf.Clamp01((t - SubT0) / (SubT1 - SubT0));
            float w = Mathf.Clamp01((t - WheelT0) / (WheelT1 - WheelT0));
            wheelGroup.alpha = w;
            float ws = wheelS * Mathf.LerpUnclamped(0.7f, 1f, EaseOutBack(w, 1.6f));
            wheel.localScale = new Vector3(ws, ws, 1f);
            rays.localEulerAngles = new Vector3(0f, 0f, -RaySpeed * t);
            float c = Mathf.Clamp01((t - ClaimT0) / (ClaimT1 - ClaimT0));
            claimGroup.alpha = c;
            if (t >= AdBeginT) mrec.Begin(); // once per show

            // wheel
            if (state == Wheel.Idle && t >= OpenDone && !handingOver)
            {
                state = Wheel.Swinging;
                swingStartT = now;
                AnalyticsService.WinWheelShown(GameApp.I.CurrentLevel);
            }
            if (state == Wheel.Swinging)
            {
                swingT += Time.unscaledDeltaTime;
                SetPointer(SwingDeg * Mathf.Sin(swingT * (2f * Mathf.PI / SwingPeriod)));
            }
            float pulse = state == Wheel.Swinging ? 1f + PulseAmp * Mathf.Sin((now - swingStartT) * PulseSpeed) : 1f;
            claimBox.localScale = new Vector3(pulse, pulse, 1f);
            claimGroup.interactable = claimGroup.blocksRaycasts = state == Wheel.Swinging;

            // No thanks: hidden for NoDelay s after the swing starts, then fades in with a 14 px slide up
            float u = state == Wheel.Idle ? -1f : (now - swingStartT - NoDelay) / NoFade;
            float nk = EaseOutCubic(Mathf.Clamp01(u));
            noVisible = u >= 0f;
            noGroup.alpha = nk;
            noBox.anchoredPosition = new Vector2(0f, -Theme.D(noY + NoSlide * (1f - nk)));
            noGroup.interactable = noGroup.blocksRaycasts = noVisible && state == Wheel.Swinging;

            // bulbs blink alternately (every BulbEvery s), sparkles twinkle
            bool even = Mathf.FloorToInt(now / BulbEvery) % 2 == 0;
            for (int b = 0; b < bulbs.Length; b++)
                bulbs[b].color = WithAlpha(BulbColor(b), (b % 2 == 0) == even ? 1f : BulbDim);
            for (int i = 0; i < sparkles.Length; i++)
            {
                float a = 0.5f + 0.5f * Mathf.Sin(3.6f * now + i * 1.9f);
                sparkles[i].localScale = Vector3.one * (0.4f + 0.6f * a);
                sparkleImg[i].color = WithAlpha(Theme.TitleGold, a);
            }

            // toast
            float tt = now - toastT0;
            toastGroup.alpha = tt < 0f ? 0f : tt < ToastIn ? tt / ToastIn : tt < ToastIn + ToastHold ? 1f
                             : Mathf.Clamp01(1f - (tt - ToastIn - ToastHold) / ToastOut);

            // collected: "COLLECTED!" for CollectedHold s, then Level complete
            if (state == Wheel.Collected && now - collectedT0 >= CollectedHold) HandOver();
        }

        // ------------------------------------------------------------------ wheel

        /// <summary>Which of the Choices multipliers the swing (-90 .. 90 degrees) is on.</summary>
        static int SliceAt(float deg)
        {
            return Mathf.Clamp(Mathf.FloorToInt((deg + 90f) / SwingStep), 0, Choices - 1);
        }

        /// <summary>
        /// Turns the wheel so the swing's slice is under the pointer; when that slice changes: lit wedge, bigger label,
        /// CLAIM xN and its coins.
        /// </summary>
        void SetPointer(float deg)
        {
            disc.localEulerAngles = new Vector3(0f, 0f, deg * Gear);
            int k = SliceAt(deg);
            if (k == highlighted) return;
            highlighted = k;
            lit.localEulerAngles = new Vector3(0f, 0f, -(k - Middle) * SegmentDeg);
            for (int i = 0; i < Choices; i++)
                labels[i].rectTransform.localScale = Vector3.one * (i == k ? LitScale : 1f);
            int mult = Mult[k];
            claimLabel.Set("CLAIM x" + mult);
            claimAmount.text = (Save.WinCoins * mult).ToString();
        }

        /// <summary>Claim: the wheel stops on its slice at once, the buttons lock, one rewarded ad for that multiplier.</summary>
        void OnClaim()
        {
            if (state != Wheel.Swinging) return;
            int mult = Mult[highlighted];
            if (Ads.IsRewardedBusy) { toastT0 = Time.unscaledTime; return; } // ShowRewarded would ignore it: keep swinging
            state = Wheel.Waiting;
            AnalyticsService.WinWheelClaimTap(GameApp.I.CurrentLevel, mult);
            int id = wheelId;
            Ads.ShowRewarded(() => OnReward(id, mult), () => OnFailed(id, mult));
        }

        /// <summary>
        /// Video completed: the level pays base x mult in total, so base x (mult - 1) on top of the base already given
        /// in Save.LevelWon. "COLLECTED!" for CollectedHold s, then Level complete with BonusMult = mult; its NEXT / Home
        /// skip the interstitial once.
        /// </summary>
        void OnReward(int id, int mult)
        {
            if (id != wheelId || state != Wheel.Waiting) return;
            int bonus = Save.WinCoins * (mult - 1);
            if (bonus > 0) Save.AddCoins(bonus, "bonus spin x" + mult + ", level " + GameApp.I.CurrentLevel);
            state = Wheel.Collected;
            GameApp.I.BonusMult = mult;
            GameApp.I.SkipInterstitialOnce = true;
            claimLabel.Set("COLLECTED!");
            claimLabel.icon.enabled = false; // the label alone, centred
            claimLabel.text.rectTransform.anchoredPosition = new Vector2(0f, Theme.D(1f));
            collectedT0 = Time.unscaledTime;
            AnalyticsService.WinWheelAdCompleted(GameApp.I.CurrentLevel, mult, bonus);
        }

        /// <summary>Not ready, failed to show or closed early: nothing is paid, the swing resumes, a short toast.</summary>
        void OnFailed(int id, int mult)
        {
            if (id != wheelId || state != Wheel.Waiting) return;
            state = GameApp.I.IsOpen<PopupBonusSpin>() ? Wheel.Swinging : Wheel.Idle;
            toastT0 = Time.unscaledTime;
            AnalyticsService.WinWheelAdFailed(GameApp.I.CurrentLevel, mult);
        }

        void OnNoThanks()
        {
            if (!noVisible || state != Wheel.Swinging) return;
            GameApp.I.BonusMult = 0;
            HandOver();
        }

        /// <summary>
        /// Close this popup, then open Level complete (never from OnHide, which also runs when another screen takes
        /// over). OnHide sees handingOver and keeps the banner hidden; Level complete hides it in its own OnShow.
        /// </summary>
        void HandOver()
        {
            if (handingOver) return;
            handingOver = true;
            state = Wheel.Idle;
            GameApp.I.Close("PopupBonusSpin");
            bool opened = GameApp.I.Open("PopupWin");
            handingOver = false;
            if (!opened)
            {
                var game = GameApp.I.Get<ScreenGame>();
                if (game != null) game.RestoreBanner("PopupBonusSpin");
            }
        }

        // ------------------------------------------------------------------ helpers

        static Color WithAlpha(Color c, float a)
        {
            c.a = a;
            return c;
        }

        static float EaseOutCubic(float x)
        {
            float a = 1f - x;
            return 1f - a * a * a;
        }

        static float EaseOutBack(float x, float c1)
        {
            float c3 = c1 + 1f, a = x - 1f;
            return 1f + c3 * a * a * a + c1 * a * a;
        }
    }
}
