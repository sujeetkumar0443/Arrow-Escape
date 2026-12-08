using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ArrowPuzzle
{
    /// <summary>
    /// Full-screen Level complete, opened by PopupBonusSpin after the bonus wheel ("game style",
    /// ReskinDesign/Complete.html: sky, arrow pattern, dim and slowly turning rays; three stars; the red ribbon over a
    /// white panel with the cleared picture, "You freed the X!" and the coin pill; round blue Home + green NEXT).
    /// Opening: an arrow sweeps across, the ribbon stamps down (shake + gold ring) and moves up, the content slides in,
    /// the earned stars pop in one by one (confetti), the coin pill pops in, then Home / NEXT fade in. The pill shows
    /// what this win paid: "+25", or "+(25 x N)" with a gold xN badge after the bonus wheel. The medium 300x250 MREC
    /// (MrecSlot, MrecKind.Win) goes under the row; when it has a place, everything above it is laid out smaller.
    /// Tapping before the buttons appear skips to the end. Unscaled time, t = s since OnShow; the one-shot timeline is
    /// a pure function of t (Apply), the idle life (rays, wiggle, sparkles, "z") runs every frame after it (ApplyLife).
    /// NEXT / Home: interstitial (today's rules), skipped once right after the bonus wheel's rewarded ad
    /// (GameApp.SkipInterstitialOnce).
    /// </summary>
    public class PopupWin : AppScreen
    {
        public override bool IsPopup { get { return true; } }

        // ---- timeline (s) and sizes (design px)
        const float SweepT0 = 0.15f, SweepT1 = 0.75f, SweepFrom = -260f, SweepTo = 520f;   // arrow tail x from the screen left
        const float SweepBody = 300f, SweepThick = 26f, SweepHead = 56f, GhostLag = 0.04f;
        const int Ghosts = 3;
        const float BannerYFrac = 0.43f;                                                    // banner / sweep y while stamping, of the safe height
        const float BannerW = 330f, BannerH = 58f, BarW = 270f, TailW = 50f, TailH = 52f, BannerTilt = 6f, BannerFont = 28f;
        const float BannerBig = 440f / 330f;                                                // stamp size: about 440 wide
        const float StampT0 = 0.7f, StampT1 = 0.95f, StampScale = 1.6f, StampBack = 2.4f;
        const float ShakeT0 = 0.95f, ShakeT1 = 1.3f, ShakeAmp = 7f, ShakeFreq = 70f;
        const float RingT0 = 0.95f, RingT1 = 1.45f, RingR0 = 60f, RingR1 = 360f, RingW0 = 8f, RingW1 = 1f;
        const float MoveT0 = 1.5f, MoveT1 = 2.0f;
        const float CardT0 = 1.7f, CardT1 = 2.3f;                                           // the content body slides up from below the screen
        // stars: 80 / 100 / 80, the centre one 30 higher
        const float MidD = 100f, SideD = 80f, SideX = 100f;
        const float PopT0 = 2.05f, PopEvery = 0.5f, PopTime = 0.42f, PopPeak = 1.28f, PopPeakAt = 0.6f;
        const float WiggleDeg = 4f, WiggleScale = 0.03f, WiggleRamp = 0.4f;
        const float ZLoop = 2.4f, ZRise = 12f;
        const float StarRingR0 = 24f, StarRingR1 = 90f, StarRingW0 = 5f, StarRingW1 = 1f, StarRingTime = 0.5f;
        const float LandShake = 3f, LandShakeTime = 0.2f;
        // panel 342 wide; picture box 182; coin pill 160 x 54; gold xN badge on the pill's top-right end
        const float PanelW = 342f, PicD = 182f, PreviewD = 166f;
        const float PillW = 160f, PillH = 54f, CoinD = 36f, CoinGap = 10f, AmountFont = 30f, CaptionFont = 18f;
        const float BadgeW = 52f, BadgeH = 30f, BadgeEdgeD = 3f, BadgeFont = 20f, BadgeTilt = -8f, BadgeX = -2f;
        const float CoinCardT0 = 2.6f, CoinCardT1 = 2.95f;
        // the row: round Home (84) + 16 + NEXT (218), centres from the screen centre
        const float HomeD = 84f, NextW = 218f, RowH = 84f, HomeX = -117f, NextX = 50f;
        const float RaySize = 800f, RaySpeed = 8f; // deg per s
        const float ButtonsT0 = 3.0f, ButtonsT1 = 3.4f;
        const float SkipBefore = 3.0f;
        const int ConfettiCount = 50;
        const float ConfettiT0 = 2.0f, ConfettiLife = 2.0f, ConfettiFade = 0.4f, ConfettiSpread = 1.3f;
        const float ConfettiSpeed = 500f, ConfettiGravity = 700f;
        const int ConfettiSeed = 7;
        // sound: the fanfare on the ribbon's stamp, the crowd as the body arrives (1.5 s, over when the buttons turn
        // tappable), firecrackers with the confetti and the star pops (each moved by up to PopJitter), coin with the pill
        const float FanfareAt = ShakeT0, CheerAt = CardT0, PopJitter = 0.07f, SoundLate = 0.3f;
        static readonly float[] PopsAt = { ConfettiT0, PopT0 + 0.3f, PopT0 + PopEvery + 0.25f, PopT0 + 2f * PopEvery };

        // ---- vertical layout, design px from the safe-area top (ApplyLayout).
        // No ad: Complete.html on 844 (stars 110 / 140, ribbon 235, panel 236..616, row 642..726), closing up towards
        // 693 (16:9); below 670 the picture gives way.
        // With the MREC (top 444, or 384 compact): everything ends above its frame.
        const float DesignH = 844f, ShortH = 693f;
        const float NextTop = 340f, CNextTop = 280f; // the row with an ad under it; the MREC moves up by the same 60

        const float End = ConfettiT0 + ConfettiLife + 0.05f;                                // last one-shot thing done

        static Sprite starGold, starDim, tailLeft, tailRight;

        RectTransform safe, content, card, banner;
        CanvasGroup bannerGroup, buttonsGroup;
        bool waitingForAd; // a Next / Home tap is waiting for the interstitial
        readonly ArrowGraphic[] sweep = new ArrowGraphic[Ghosts + 1]; // [0] = the arrow, [1..3] = ghosts
        ArrowGraphic bigRing;
        readonly ArrowGraphic[] starRings = new ArrowGraphic[3];
        readonly StarView[] happy = new StarView[3], sleepy = new StarView[3];
        readonly bool[] popped = new bool[3], landed = new bool[3];
        readonly float[] landT = new float[3], popScale = new float[3], popEnd = new float[3];
        readonly Image[] confetti = new Image[ConfettiCount];
        readonly Vector2[] cVel = new Vector2[ConfettiCount];
        readonly float[] cSpin = new float[ConfettiCount];
        readonly List<Vector2> pts = new List<Vector2>(65);
        GameObject skipCatcher;
        MrecSlot mrec; // 300x250 MREC (or its shimmer) under the button row, once the body is in place

        // panel and coin pill
        RectTransform rays, panel, picture;
        Image pictureFill;
        Text captionText;
        GameObject preview;
        RectTransform coinCard, coinRt, amountRt;
        CanvasGroup coinCardGroup;
        Text amountText;
        GameObject badge;
        Text badgeText;

        RectTransform homeRt, nextRt;

        float midY = 110f, sideY = 140f, bannerCY = 235f, bannerRest = 1f, starScale = 1f; // current layout (ApplyLayout)
        bool adRoom; // the MREC has a place on this show
        float screenH, t0; // screenH = safe-area height (canvas units)
        int earned;
        bool confettiOn, skipped, settled;
        Vector2 confettiOrigin;
        Coroutine run;
        bool fanfareDone, cheerDone, coinDone;
        readonly float[] popTimes = new float[4];
        int nextPop;
        static readonly System.Random soundRng = new System.Random(); // not the game's UnityEngine.Random

        sealed class StarView
        {
            public RectTransform root, z;
            public Text zText;
            public readonly List<RectTransform> sparkles = new List<RectTransform>();
            public readonly List<Image> sparkleG = new List<Image>();
            public Vector2 zBase;
        }

        protected override void Build()
        {
            // full screen over the game (blocks taps to it): sky, arrow pattern, dim; content inside the safe area
            var bg = Ui.Img(Root, "Sky", ReskinKit.Sky, Color.white);
            Ui.Fill(bg.rectTransform);
            ReskinKit.ArrowPattern(Root);
            var dim = Ui.Img(Root, "Dim", null, Theme.WinDim);
            Ui.Fill(dim.rectTransform);
            dim.raycastTarget = false;
            safe = Ui.New(Root, "Safe");
            Ui.FitSafeArea(safe);
            var burst = Ui.Img(safe, "Rays", ReskinKit.Rays, Color.white);
            burst.raycastTarget = false;
            rays = burst.rectTransform;
            Ui.PlaceD(rays, Ui.TC, Ui.C, new Vector2(0f, -300f), new Vector2(RaySize, RaySize));
            content = Ui.New(safe, "Content");
            Ui.Fill(content);

            BuildCard();

            // confetti pool above the body
            var layer = Ui.New(content, "Confetti");
            Ui.Fill(layer);
            for (int i = 0; i < ConfettiCount; i++)
            {
                bool round = i % 2 == 0;
                var c = Ui.Img(layer, "c", round ? Theme.Circle : Theme.Rounded, Theme.Confetti[i % Theme.Confetti.Length], round ? 0f : 2f);
                c.raycastTarget = false;
                c.rectTransform.anchorMin = c.rectTransform.anchorMax = Ui.TC;
                c.rectTransform.pivot = Ui.C;
                c.gameObject.SetActive(false);
                confetti[i] = c;
            }

            // arrow sweep (ghosts behind the arrow)
            for (int g = Ghosts; g >= 0; g--)
            {
                var rt = Ui.New(content, g == 0 ? "Sweep" : "Ghost" + g);
                Ui.PlaceD(rt, Ui.TL, Vector2.zero, Vector2.zero); // points are measured from the screen's top-left
                var a = rt.gameObject.AddComponent<ArrowGraphic>();
                a.raycastTarget = false;
                a.thickness = Theme.D(SweepThick);
                a.headSize = Theme.D(SweepHead);
                var col = Theme.TitleGold;
                col.a = g == 0 ? 1f : 0.5f / g;
                a.color = col;
                sweep[g] = a;
            }

            BuildRibbon();

            bigRing = Ring(content, Ui.TC, Vector2.zero);

            // tap anywhere before the buttons show = skip
            var catcher = Ui.Img(Root, "Skip", null, Color.clear);
            Ui.Fill(catcher.rectTransform);
            var skipBtn = catcher.gameObject.AddComponent<Button>();
            skipBtn.transition = Selectable.Transition.None;
            skipBtn.onClick.AddListener(Skip);
            skipCatcher = catcher.gameObject;
        }

        void BuildCard()
        {
            // transparent body over the whole safe area (top = safe-area top); slides up from below the screen
            card = Ui.New(content, "Body");
            card.anchorMin = Vector2.zero;
            card.anchorMax = Vector2.one;
            card.pivot = Ui.TC;
            card.offsetMin = card.offsetMax = Vector2.zero;

            // stars: a dim sleeping and a gold one per slot (OnShow shows one of them); left, middle, right
            for (int i = 0; i < 3; i++)
            {
                float d = i == 1 ? MidD : SideD;
                sleepy[i] = BuildSleepyStar(card, i, d);
                happy[i] = BuildHappyStar(card, i, d);
                starRings[i] = Ring(card, Ui.TC, Vector2.zero);
            }

            BuildPanel(card);

            var buttons = Ui.New(card, "Buttons");
            Ui.Fill(buttons);
            buttonsGroup = buttons.gameObject.AddComponent<CanvasGroup>();

            // round blue Home on the left of the row (same interstitial rule)
            RectTransform inside;
            homeRt = ReskinKit.Button3D(buttons, "Btn_Home", Theme.BlueTop, Theme.BlueBottom, Theme.BlueEdge, HomeD * 0.5f,
                                        8f, 25f, () => AfterAd(GoHome), out inside);
            Ui.PlaceD(homeRt, Ui.TC, new Vector2(HomeX, -NextTop), new Vector2(HomeD, RowH));
            ReskinKit.Icon(inside, "house", 36f);

            nextRt = ReskinKit.Button3D(buttons, "Btn_Next", Theme.GreenTop, Theme.GreenBottom, Theme.GreenEdge, 28f,
                                        19f, 25f, OnNextTap, out inside);
            Ui.PlaceD(nextRt, Ui.TC, new Vector2(NextX, -NextTop), new Vector2(NextW, RowH));
            var label = ReskinKit.Title(inside, "NEXT", 36f, Theme.OnColor, 2f, 3.5f);
            Ui.PlaceD(label.rectTransform, Ui.C, new Vector2(-19f, 1f), new Vector2(110f, 46f));
            var arrow = ReskinKit.Icon(inside, "play", 32f);
            arrow.rectTransform.anchoredPosition = new Vector2(Theme.D(46f), 0f);
            ReskinKit.AddShine(nextRt, ButtonsT1, true); // first sweep once the button is in

            // MREC frame under the row, in the safe rect (not the body: the ad is a native view and never slides or
            // shakes); placed per show (OnShow), shown once the body is in place
            mrec = MrecSlot.Create(safe, MrecKind.Win, "PopupWin", PlanMrec, t => ApplyLayout(t, false));
        }

        /// <summary>White panel: the cleared level's picture, "You freed the X!" and the coin pill.</summary>
        void BuildPanel(RectTransform parent)
        {
            panel = Ui.New(parent, "Panel");
            ReskinKit.Panel(panel, 30f);

            var edge = ReskinKit.Box(panel, "Picture", Theme.PictureEdge, 24f);
            picture = edge.rectTransform;
            pictureFill = ReskinKit.Box(picture, "Fill", Theme.PanelTop, 21f);
            ReskinKit.Inset(pictureFill.rectTransform, 3f, 3f, 3f, 3f);

            captionText = Ui.Label(panel, "", CaptionFont, Theme.BodyText, Weight.Bold);

            BuildCoinPill(panel);
        }

        /// <summary>Navy coin pill: coin + "+N", centred as one block (SetCoins); a gold xN badge on its top-right end.</summary>
        void BuildCoinPill(RectTransform parent)
        {
            // see-through navy (over the white panel, as designed) with a solid navy border
            var img = ReskinKit.Box(parent, "CoinPill", Theme.PillFill, PillH * 0.5f);
            coinCard = img.rectTransform;
            coinCardGroup = img.gameObject.AddComponent<CanvasGroup>();
            Ui.Fill(ReskinKit.Outline(coinCard, Theme.Navy, PillH * 0.5f, 3f).rectTransform);

            coinRt = ReskinKit.Icon(coinCard, "coin", CoinD).rectTransform;

            amountText = ReskinKit.Title(coinCard, "+25", AmountFont, Theme.OnColor, 2f, 3.5f);
            amountText.alignment = TextAnchor.MiddleLeft;
            amountRt = amountText.rectTransform;
            Ui.PlaceD(amountRt, Ui.C, new Vector2(0f, 0.5f), new Vector2(0f, 1f), new Vector2(100f, 40f));

            var b = ReskinKit.Box(coinCard, "Badge", Theme.Navy, BadgeH * 0.5f);
            Ui.PlaceD(b.rectTransform, Ui.TR, Ui.C, new Vector2(BadgeX, 0f), new Vector2(BadgeW, BadgeH));
            b.rectTransform.localEulerAngles = new Vector3(0f, 0f, BadgeTilt);
            var gold = ReskinKit.Gradient(ReskinKit.Box(b.rectTransform, "Fill", Color.white, BadgeH * 0.5f - BadgeEdgeD),
                                          Theme.YellowTop, Theme.YellowBottom);
            ReskinKit.Inset(gold.rectTransform, BadgeEdgeD, BadgeEdgeD, BadgeEdgeD, BadgeEdgeD);
            badgeText = ReskinKit.Title(b.rectTransform, "x10", BadgeFont, Theme.OnColor, 1.5f, 2f);
            Ui.Fill(badgeText.rectTransform);
            badge = b.gameObject;
        }

        /// <summary>
        /// What this win paid: BonusMult 0 = "+25"; N = "+(25 x N)" and the xN badge. Coin + text are centred as one
        /// block on the pill (measured from the text's preferred width).
        /// </summary>
        void SetCoins(int mult)
        {
            bool bonus = mult > 0;
            amountText.text = "+" + Save.WinCoins * (bonus ? mult : 1);
            badge.SetActive(bonus);
            badgeText.text = "x" + mult;

            float textW = amountText.preferredWidth / Theme.K;
            float left = -(CoinD + CoinGap + textW) * 0.5f;
            coinRt.anchoredPosition = new Vector2(Theme.D(left + CoinD * 0.5f), 0f);
            amountRt.anchoredPosition = new Vector2(Theme.D(left + CoinD + CoinGap), Theme.D(1f));
        }

        /// <summary>The level just cleared, as on Home's card (arrows only; the default theme uses the reskin colours).</summary>
        void SetPicture()
        {
            int level = GameApp.I.CurrentLevel;
            captionText.text = "You freed the " + Campaign.TypeTitle(level) + "!";
            ClearPicture();
            var data = Levels.TryGet(level);
            if (data == null) return;
            var theme = Theme.Current ?? Themes.Get(Themes.Default);
            var look = new ThemeData
            {
                Id = theme.Id, Card = theme.Card, Ink = theme.Ink, Tile = Color.clear,
                Lines = theme.Id == Themes.Default ? Theme.GameArrows : theme.Lines, LineMode = theme.LineMode, Glow = theme.Glow,
            };
            pictureFill.color = theme.Card; // dark themes keep their light arrows readable
            preview = LevelPreview.Create(picture, data, look, new Vector2(PreviewD, PreviewD), false).gameObject;
        }

        void ClearPicture()
        {
            if (preview != null) Object.Destroy(preview); // frees the preview meshes
            preview = null;
        }

        // ------------------------------------------------------------------ ribbon

        /// <summary>The red LEVEL COMPLETE! ribbon (two notched tails behind the bar): stamps at the centre, then rests.</summary>
        void BuildRibbon()
        {
            banner = Ui.New(content, "Banner");
            Ui.PlaceD(banner, Ui.TC, Ui.C, Vector2.zero, new Vector2(BannerW, BannerH));
            bannerGroup = banner.gameObject.AddComponent<CanvasGroup>();
            bannerGroup.blocksRaycasts = false;

            for (int side = -1; side <= 1; side += 2)
            {
                var tail = Ui.Img(banner, "Tail", Tail(side > 0), Color.white);
                tail.raycastTarget = false;
                Ui.PlaceD(tail.rectTransform, Ui.C, new Vector2(side * (BannerW - TailW) * 0.5f, -11f), new Vector2(TailW, TailH));
            }
            var block = ReskinKit.Box(banner, "Block", Theme.Navy, 12f);
            Ui.PlaceD(block.rectTransform, Ui.C, new Vector2(0f, -5f), new Vector2(BarW, BannerH));
            var bar = ReskinKit.Box(banner, "Bar", Theme.Navy, 12f);
            Ui.PlaceD(bar.rectTransform, Ui.C, Vector2.zero, new Vector2(BarW, BannerH));
            var low = ReskinKit.Box(bar.rectTransform, "Edge", Theme.RedEdge, 9f);
            ReskinKit.Inset(low.rectTransform, 3f, 3f, 3f, 3f);
            var fill = ReskinKit.Gradient(ReskinKit.Box(bar.rectTransform, "Fill", Color.white, 9f), Theme.RedTop, Theme.RedBottom);
            ReskinKit.Inset(fill.rectTransform, 3f, 3f, 3f, 9f);
            var title = ReskinKit.Title(banner, "LEVEL COMPLETE!", BannerFont, Theme.OnColor, 2.5f, 4f);
            Ui.PlaceD(title.rectTransform, Ui.C, new Vector2(0f, 2.5f), new Vector2(BarW, 40f));
        }

        /// <summary>One end of the ribbon, 50 x 52: dark red with a 3 px navy line and a notch 22 % deep.</summary>
        static Sprite Tail(bool right)
        {
            var cached = right ? tailRight : tailLeft;
            if (cached != null) return cached;
            const int w = 150, h = 156; // 3 px per design px
            var sp = ReskinKit.Bake(w, h, (x, y) =>
            {
                float u = right ? w - x : x; // 0 = the notched outer end
                float notch = 0.22f * w * (1f - Mathf.Abs(y - h * 0.5f) / (h * 0.5f));
                float inside = u - notch;
                if (inside <= 0f) return Color.clear;
                float edge = Mathf.Min(Mathf.Min(inside, w - u), Mathf.Min(y, h - y));
                Color c = edge < 9f ? Theme.Navy : Theme.RedEdge;
                c.a = Mathf.Clamp01(inside);
                return c;
            });
            if (right) tailRight = sp; else tailLeft = sp;
            return sp;
        }

        // ------------------------------------------------------------------ stars

        /// <summary>Gold star with three twinkling 4-point sparkles around it.</summary>
        StarView BuildHappyStar(RectTransform parent, int i, float s)
        {
            var v = StarRoot(parent, "Happy" + i, s, StarSprite(true));

            // sparkles around the star: (x, y, size) relative to the star size
            float[,] sp = { { -0.5f, 0.38f, 0.2f }, { 0.5f, 0.42f, 0.15f }, { 0.54f, -0.24f, 0.16f } };
            for (int k = 0; k < sp.GetLength(0); k++)
            {
                var img = Ui.Img(v.root, "Sparkle" + k, WinArt.Sparkle, Theme.OnColor);
                img.raycastTarget = false;
                Ui.PlaceD(img.rectTransform, Ui.C, Ui.C, new Vector2(sp[k, 0] * s, sp[k, 1] * s), new Vector2(sp[k, 2] * s, sp[k, 2] * s));
                v.sparkles.Add(img.rectTransform);
                v.sparkleG.Add(img);
            }
            v.root.gameObject.SetActive(false);
            return v;
        }

        /// <summary>A star not earned: dim blue, with a floating "z".</summary>
        StarView BuildSleepyStar(RectTransform parent, int i, float s)
        {
            var v = StarRoot(parent, "Sleepy" + i, s, StarSprite(false));

            v.zText = ReskinKit.Title(v.root, "z", Mathf.Max(15f, 0.24f * s), Theme.OnColor, 1.5f, 2f);
            v.z = v.zText.rectTransform;
            v.zBase = new Vector2(0.36f * s, 0.36f * s);
            Ui.PlaceD(v.z, Ui.C, Ui.C, v.zBase, new Vector2(0.4f * s, 0.4f * s));
            v.root.gameObject.SetActive(false);
            return v;
        }

        /// <summary>Star root at the slot (ApplyLayout sets x / y; origin = the star's centre) with the baked body.</summary>
        static StarView StarRoot(RectTransform parent, string name, float s, Sprite body)
        {
            var v = new StarView();
            v.root = Ui.New(parent, name);
            Ui.PlaceD(v.root, Ui.TC, Ui.C, Vector2.zero, new Vector2(s, s));
            var img = Ui.Img(v.root, "Body", body, Color.white);
            img.raycastTarget = false;
            Ui.Fill(img.rectTransform);
            return v;
        }

        // Complete.html's star, in its 24 x 24 viewBox (y down)
        static readonly Vector2[] StarPath =
        {
            new Vector2(12f, 1.8f), new Vector2(15.1f, 8.1f), new Vector2(22f, 9.1f), new Vector2(17f, 14f), new Vector2(18.2f, 20.9f),
            new Vector2(12f, 17.6f), new Vector2(5.8f, 20.9f), new Vector2(7f, 14f), new Vector2(2f, 9.1f), new Vector2(8.9f, 8.1f),
        };

        /// <summary>The design's star: vertical gradient, navy outline (1.6 of 24, round joins) and a white shine stroke.</summary>
        static Sprite StarSprite(bool gold)
        {
            var cached = gold ? starGold : starDim;
            if (cached != null) return cached;
            const int size = 288; // 12 px per viewBox unit
            const float unit = size / 24f, half = 0.8f;
            Color top = gold ? Theme.YellowTop : Theme.StarDimTop, bottom = gold ? Theme.StarBottom : Theme.StarDimBottom;
            Vector2 s0 = new Vector2(8.5f, 9.3f), s1 = new Vector2(10.9f, 8.9f);
            var sp = ReskinKit.Bake(size, size, (px, py) =>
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
                float shine = Mathf.Clamp01((half - Segment(p, s0, s1)) * unit + 0.5f) * (gold ? 0.8f : 0.35f);
                fill = Color.Lerp(fill, Color.white, shine);
                Color c = Color.Lerp(fill, Theme.Navy, Mathf.Clamp01((d + half) * unit + 0.5f));
                c.a = Mathf.Clamp01((half - d) * unit + 0.5f);
                return c;
            });
            if (gold) starGold = sp; else starDim = sp;
            return sp;
        }

        static float Segment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            return Vector2.Distance(p, a + ab * Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude));
        }

        // ------------------------------------------------------------------ layout

        /// <summary>
        /// Lays everything above the ad out. Without an ad: the design, closed up on shorter screens (t is 0). With one:
        /// the smaller layout at compact amount t (0 = ad top 444, 1 = 384).
        /// </summary>
        void ApplyLayout(float t, bool log = true)
        {
            float panelTop, picTop, pic, captionY, pillTop, panelBottom, rowTop, rowScale;
            if (adRoom)
            {
                midY = Mathf.Lerp(48f, 36f, t);
                starScale = Mathf.Lerp(0.62f, 0.48f, t);
                sideY = midY + 30f * starScale;
                bannerCY = Mathf.Lerp(112f, 96f, t);
                bannerRest = 0.85f;
                panelTop = bannerCY + 1f;
                picTop = panelTop + 31f;
                pic = Mathf.Lerp(84f, 50f, t);
                captionY = picTop + pic + 12f;
                pillTop = captionY + 12f;
                panelBottom = pillTop + PillH + 14f; // 10 px inside the border
                rowTop = Mathf.Lerp(NextTop, CNextTop, t);
                rowScale = 66f / RowH;
            }
            else
            {
                float h = screenH > 0f ? screenH / Theme.K : DesignH;
                float k = Mathf.Clamp01((DesignH - h) / (DesignH - ShortH));
                float down = Mathf.Max(0f, h - DesignH) * 0.5f; // taller than the design: centred
                midY = down + Mathf.Lerp(110f, 88f, k);
                starScale = Mathf.Lerp(1f, 0.9f, k);
                sideY = midY + 30f * starScale;
                bannerCY = down + Mathf.Lerp(235f, 190f, k);
                bannerRest = 1f;
                panelTop = bannerCY + 1f;
                picTop = panelTop + Mathf.Lerp(62f, 48f, k);
                pic = Mathf.Lerp(PicD, 170f, k) - Mathf.Clamp(670f - h, 0f, 100f);
                captionY = picTop + pic + Mathf.Lerp(21f, 19f, k);
                pillTop = captionY + Mathf.Lerp(25f, 21f, k);
                panelBottom = pillTop + PillH + Mathf.Lerp(36f, 24f, k);
                rowTop = panelBottom + 26f;
                rowScale = 1f;
            }

            for (int i = 0; i < 3; i++)
            {
                var pos = new Vector2(Theme.D((i - 1) * SideX * starScale), -Theme.D(i == 1 ? midY : sideY));
                happy[i].root.anchoredPosition = pos;
                sleepy[i].root.anchoredPosition = pos;
                sleepy[i].root.localScale = new Vector3(starScale, starScale, 1f);
                starRings[i].rectTransform.anchoredPosition = pos;
            }
            rays.anchoredPosition = new Vector2(0f, -Theme.D(midY + 190f));
            // the timeline places the ribbon; once it has stopped, a layout change has to move it here
            if (settled)
            {
                banner.localScale = Vector3.one * bannerRest;
                banner.anchoredPosition = new Vector2(0f, -Theme.D(bannerCY));
            }

            Ui.PlaceD(panel, Ui.TC, new Vector2(0f, -panelTop), new Vector2(PanelW, panelBottom - panelTop));
            Ui.PlaceD(picture, Ui.TC, new Vector2(0f, -(picTop - panelTop)), new Vector2(PicD, PicD));
            // scaled about its top centre, so the preview scales with its box
            picture.localScale = Vector3.one * (pic / PicD);
            Ui.PlaceD(captionText.rectTransform, Ui.TC, Ui.C, new Vector2(0f, -(captionY - panelTop)), new Vector2(PanelW, 24f));
            Ui.PlaceD(coinCard, Ui.TC, Ui.C, new Vector2(0f, -(pillTop - panelTop + PillH * 0.5f)), new Vector2(PillW, PillH));

            // the row scales as one (Press3D only moves the face inside, so the root's scale is free)
            Row(homeRt, HomeX, rowTop, rowScale);
            Row(nextRt, NextX, rowTop, rowScale);
            if (log)
                Debug.Log("[ArrowPuzzle] PopupWin layout" + (adRoom ? " with MREC, t " + t.ToString("0.##") : "") + ": stars x" +
                          starScale.ToString("0.00") + ", row bottom " + (rowTop + RowH * rowScale + ReskinKit.ButtonBase).ToString("0"));
        }

        /// <summary>One row button, its top at topD, scaled about its top centre.</summary>
        static void Row(RectTransform rt, float xD, float topD, float scale)
        {
            rt.anchoredPosition = new Vector2(Theme.D(xD * scale), -Theme.D(topD));
            rt.localScale = new Vector3(scale, scale, 1f);
        }

        /// <summary>
        /// Where the MREC goes on this phone: its top at MrecFit.WinAdTopD (444), moving up with the button row as the
        /// layout compacts (row 340 -> 280), at the smallest compact amount that keeps the whole frame on screen.
        /// </summary>
        MrecFit.Result PlanMrec()
        {
            return MrecFit.UnderRow(Ads.MrecAvailableDesign, Ads.ScreenWidthDp, MrecFit.WinAdTopD, MrecFit.WinAdTopD - (NextTop - CNextTop));
        }

        static ArrowGraphic Ring(RectTransform parent, Vector2 anchor, Vector2 posD)
        {
            var rt = Ui.New(parent, "Ring");
            Ui.PlaceD(rt, anchor, Ui.C, posD, Vector2.zero);
            var g = rt.gameObject.AddComponent<ArrowGraphic>();
            g.drawHead = false;
            g.raycastTarget = false;
            g.color = Theme.TitleGold;
            rt.gameObject.SetActive(false);
            return g;
        }

        // ------------------------------------------------------------------ flow

        public override void OnShow()
        {
            MusicPlayer.Duck(MusicPlayer.WinDuck);
            Ads.Banner(false, "PopupWin"); // back in OnHide (every route)
            Ui.FitSafeArea(safe);
            Canvas.ForceUpdateCanvases();
            screenH = safe.rect.height;
            // does the MREC get a place this time? (the same checks as MrecSlot.Plan) -> the smaller layout above it
            var adState = Ads.GetMrecState(MrecKind.Win);
            adRoom = adState != MrecState.Off && adState != MrecState.Failed && PlanMrec().Fits;
            settled = false;
            SetPicture();
            ApplyLayout(mrec.Plan());
            earned = Mathf.Clamp(GameApp.I.ResultLives, 1, 3); // the stars ScreenGame.OnWon saved
            AnalyticsService.LevelComplete(GameApp.I.CurrentLevel, Campaign.TypeKey(GameApp.I.CurrentLevel), earned,
                                           GameApp.I.ResultTime, GameApp.I.ResultNewBest);
            SetCoins(GameApp.I.BonusMult); // set by PopupBonusSpin: 0 = No thanks

            for (int i = 0; i < 3; i++)
            {
                popped[i] = landed[i] = false;
                landT[i] = -100f;
                popScale[i] = 0f;
                popEnd[i] = PopT0 + i * PopEvery + PopTime;
                happy[i].root.gameObject.SetActive(false);
                sleepy[i].root.gameObject.SetActive(i >= earned); // earned stars fill left, middle, right
            }

            confettiOn = false;
            skipped = false;
            waitingForAd = false;
            SeedConfetti();
            SeedSounds();

            t0 = Time.unscaledTime;
            Apply(0f);
            ApplyLife(0f);
            if (run != null) GameApp.I.StopCoroutine(run);
            run = GameApp.I.StartCoroutine(Run());
        }

        public override void OnHide()
        {
            MusicPlayer.Duck(1f);
            Sfx.StopCelebration(); // NEXT / Home: after the interstitial, which only pauses the audio
            if (run != null) GameApp.I.StopCoroutine(run);
            run = null;
            content.anchoredPosition = Vector2.zero;
            foreach (var c in confetti) c.gameObject.SetActive(false);
            mrec.End();
            ClearPicture();
            var game = GameApp.I.Get<ScreenGame>();
            if (game != null) game.RestoreBanner("PopupWin");
            else Ads.Banner(true, "PopupWin");
        }

        /// <summary>Closing with back would leave the finished (locked) board, so back goes Home (after the ad, like the button).</summary>
        public override bool OnBack()
        {
            AfterAd(GoHome);
            return true;
        }

        void OnNextTap()
        {
            if (waitingForAd) return;
            AnalyticsService.WinNextTap(GameApp.I.CurrentLevel, false); // no NEXT delay any more
            AfterAd(NextLevel);
        }

        /// <summary>
        /// Interstitial, then the action. The buttons stay locked from the tap until the ad is done. No interstitial
        /// after the very first level a player ever completes, nor once right after the bonus wheel's rewarded ad.
        /// </summary>
        void AfterAd(System.Action action)
        {
            if (waitingForAd) return;
            waitingForAd = true;
            LockButtons();
            mrec.End(); // Next / Home / Back: the MREC goes before the interstitial
            if (GameApp.I.SkipInterstitialOnce)
            {
                GameApp.I.SkipInterstitialOnce = false;
                Debug.Log("[Ads] interstitial skipped: the bonus wheel's rewarded ad was just watched");
                Done(action);
                return;
            }
            if (Save.CompletedLevels() <= 1)
            {
                Debug.Log("[Ads] interstitial skipped: first level ever completed");
                Done(action);
                return;
            }
            Ads.ShowInterstitial(() => Done(action));
        }

        void Done(System.Action action)
        {
            waitingForAd = false;
            if (GameApp.I.IsOpen<PopupWin>()) action(); // gone already (e.g. another screen took over): nothing to do
        }

        void LockButtons()
        {
            buttonsGroup.interactable = buttonsGroup.blocksRaycasts = false;
        }

        static void GoHome()
        {
            GameApp.I.Show("ScreenHome");
        }

        /// <summary>
        /// NEXT (after the interstitial, AfterAd): starts the next global level straight away. Past the release cap:
        /// "More levels coming soon"; if the next level is somehow still locked: Home. A dev jump keeps going.
        /// </summary>
        static void NextLevel()
        {
            int next = GameApp.I.CurrentLevel + 1;
            GameApp.I.Close("PopupWin");
            var game = GameApp.I.Get<ScreenGame>();
            if (Campaign.PastCap(next) && !ScreenGame.DevJump && game != null)
            {
                GameApp.I.Show("ScreenComingSoon");
                return;
            }
            if ((!Save.IsUnlocked(next) && !ScreenGame.DevJump) || game == null)
            {
                GameApp.I.Show("ScreenHome");
                return;
            }
            GameApp.I.CurrentLevel = next;
            game.StartLevel(next); // ScreenGame is already visible, so Show would not reload it
        }

        /// <summary>Jump to the final state: stars in place, no landing rings or confetti, buttons visible.</summary>
        void Skip()
        {
            if (skipped || Time.unscaledTime - t0 >= SkipBefore) return;
            skipped = true;
            for (int i = 0; i < 3; i++)
            {
                popped[i] = landed[i] = true;
                landT[i] = -100f;
                popEnd[i] = ButtonsT1; // the wiggle eases in from now
            }
            confettiOn = false;
            foreach (var c in confetti) c.gameObject.SetActive(false);
            SkipSounds();
            t0 = Time.unscaledTime - ButtonsT1;
            Apply(ButtonsT1);
        }

        IEnumerator Run()
        {
            while (true) // until OnHide: the stars keep their idle life
            {
                float t = Time.unscaledTime - t0;
                if (t <= End) Apply(t);
                else if (!settled) { Apply(End); settled = true; }
                ApplyLife(t);
                ApplyButtons(t);
                yield return null;
            }
        }

        // ------------------------------------------------------------------ the timeline

        void Apply(float t)
        {
            skipCatcher.SetActive(!skipped && t < SkipBefore);

            ApplySweep(t);
            ApplyBanner(t);
            card.anchoredPosition = new Vector2(0f, -BodyOffsetAt(t));
            ApplyStars(t);
            ApplyConfetti(t);
            ApplyCoinCard(t);
            ApplySounds(t);
            if (t >= CardT1) mrec.Begin(); // body in place; once per show (skip jumps past CardT1 too)

            // shakes: banner impact + a tiny one per popped star
            float dx = 0f;
            if (t >= ShakeT0 && t < ShakeT1)
                dx += Mathf.Sin((t - ShakeT0) * ShakeFreq) * ShakeAmp * (1f - (t - ShakeT0) / (ShakeT1 - ShakeT0));
            for (int i = 0; i < 3; i++)
            {
                float s = t - landT[i];
                if (s >= 0f && s < LandShakeTime) dx += Mathf.Sin(s * ShakeFreq) * LandShake * (1f - s / LandShakeTime);
            }
            content.anchoredPosition = new Vector2(Theme.D(dx), 0f);
            ApplyButtons(t);
        }

        // ------------------------------------------------------------------ sound

        void SeedSounds()
        {
            fanfareDone = cheerDone = coinDone = false;
            nextPop = 0;
            for (int i = 0; i < popTimes.Length; i++)
                popTimes[i] = PopsAt[i] + ((float)soundRng.NextDouble() * 2f - 1f) * PopJitter;
        }

        void ApplySounds(float t)
        {
            if (!fanfareDone && t >= FanfareAt) { fanfareDone = true; Sfx.Play(Sfx.Id.Win); }
            if (!cheerDone && t >= CheerAt) { cheerDone = true; Sfx.Play(Sfx.Id.Cheer); }
            while (nextPop < popTimes.Length && t >= popTimes[nextPop])
            {
                // a long frame must not fire the whole volley at once
                if (t - popTimes[nextPop] < SoundLate)
                    Sfx.PlayFirecracker(0.9f + (float)soundRng.NextDouble() * 0.25f, 0.8f + (float)soundRng.NextDouble() * 0.2f);
                nextPop++;
            }
            if (!coinDone && t >= CoinCardT0) { coinDone = true; Sfx.Play(Sfx.Id.Coin); }
        }

        /// <summary>A tap skipped the opening: the fanfare and cheer still play, the pops and coin are dropped.</summary>
        void SkipSounds()
        {
            if (!fanfareDone) { fanfareDone = true; Sfx.Play(Sfx.Id.Win); }
            if (!cheerDone) { cheerDone = true; Sfx.Play(Sfx.Id.Cheer); }
            nextPop = popTimes.Length;
            coinDone = true;
        }

        /// <summary>The buttons fade in with the opening and are tappable once visible, except while the interstitial runs.</summary>
        void ApplyButtons(float t)
        {
            float b = Mathf.Clamp01((t - ButtonsT0) / (ButtonsT1 - ButtonsT0));
            buttonsGroup.alpha = b;
            buttonsGroup.interactable = buttonsGroup.blocksRaycasts = b >= 0.5f && !waitingForAd;
        }

        void ApplySweep(float t)
        {
            float y = -screenH * BannerYFrac;
            for (int g = 0; g <= Ghosts; g++)
            {
                float tg = t - g * GhostLag;
                bool on = tg >= SweepT0 && tg <= SweepT1;
                if (sweep[g].gameObject.activeSelf != on) sweep[g].gameObject.SetActive(on);
                if (!on) continue;
                float tail = Mathf.Lerp(SweepFrom, SweepTo, EaseInOutCubic((tg - SweepT0) / (SweepT1 - SweepT0)));
                pts.Clear();
                pts.Add(new Vector2(Theme.D(tail), y));
                pts.Add(new Vector2(Theme.D(tail + SweepBody), y));
                sweep[g].SetPoints(pts);
            }
        }

        /// <summary>Stamps at the screen centre (big, tilted), then moves up to its place at the top.</summary>
        void ApplyBanner(float t)
        {
            float stamp = Mathf.Clamp01((t - StampT0) / (StampT1 - StampT0));
            float move = EaseInOutCubic(Mathf.Clamp01((t - MoveT0) / (MoveT1 - MoveT0)));

            bannerGroup.alpha = stamp;
            float scale = Mathf.LerpUnclamped(StampScale, 1f, EaseOutBack(stamp, StampBack)) * Mathf.Lerp(BannerBig, bannerRest, move);
            banner.localScale = Vector3.one * scale;
            banner.localEulerAngles = new Vector3(0f, 0f, Mathf.Lerp(BannerTilt, 0f, move));
            banner.anchoredPosition = new Vector2(0f, -Mathf.Lerp(screenH * BannerYFrac, Theme.D(bannerCY), move));

            // gold ring from the banner centre (still at its stamp position)
            DrawRing(bigRing, (t - RingT0) / (RingT1 - RingT0), RingR0, RingR1, RingW0, RingW1);
            bigRing.rectTransform.anchoredPosition = new Vector2(0f, -screenH * BannerYFrac);
        }

        /// <summary>The coin card pops in (fade + a small scale overshoot) while the last stars land.</summary>
        void ApplyCoinCard(float t)
        {
            float k = Mathf.Clamp01((t - CoinCardT0) / (CoinCardT1 - CoinCardT0));
            coinCardGroup.alpha = k;
            coinCard.localScale = Vector3.one * Mathf.LerpUnclamped(0.85f, 1f, EaseOutBack(k, 1.8f));
        }

        /// <summary>How far the body is below its rest place (canvas units): slides up from below the screen.</summary>
        float BodyOffsetAt(float t)
        {
            float k = EaseOutCubic(Mathf.Clamp01((t - CardT0) / (CardT1 - CardT0)));
            return Mathf.Lerp(screenH + Theme.D(20f), 0f, k);
        }

        /// <summary>Earned stars pop in one by one: scale 0 -> 1.28 -> 1 (sound at the start, gold ring + shake at the peak).</summary>
        void ApplyStars(float t)
        {
            for (int i = 0; i < 3; i++)
            {
                if (i >= earned) { DrawRing(starRings[i], -1f, 0f, 0f, 0f, 0f); continue; }
                float s = PopT0 + i * PopEvery;
                float x = skipped ? 1f : (t - s) / PopTime;
                bool on = popped[i] || x >= 0f;
                if (happy[i].root.gameObject.activeSelf != on) happy[i].root.gameObject.SetActive(on);
                if (!on) continue;

                x = Mathf.Clamp01(x);
                popScale[i] = x < PopPeakAt
                    ? PopPeak * EaseOutCubic(x / PopPeakAt)
                    : Mathf.Lerp(PopPeak, 1f, EaseInOutCubic((x - PopPeakAt) / (1f - PopPeakAt)));
                if (!popped[i])
                {
                    popped[i] = true;
                    Sfx.PlayStar(i);
                }
                if (!landed[i] && x >= PopPeakAt)
                {
                    landed[i] = true;
                    landT[i] = s + PopPeakAt * PopTime;
                }
                DrawRing(starRings[i], (t - landT[i]) / StarRingTime, StarRingR0, StarRingR1, StarRingW0, StarRingW1);
            }
        }

        /// <summary>Every frame: the rays turn, popped stars wiggle and twinkle; sleepy stars float their "z".</summary>
        void ApplyLife(float t)
        {
            rays.localEulerAngles = new Vector3(0f, 0f, -RaySpeed * t);
            for (int i = 0; i < 3; i++)
            {
                if (i < earned)
                {
                    var v = happy[i];
                    if (!v.root.gameObject.activeSelf) continue;
                    float w = Mathf.Clamp01((t - popEnd[i]) / WiggleRamp); // 0 while popping
                    float rot = w * WiggleDeg * Mathf.Sin(2.3f * t + i * 1.7f);
                    float sc = starScale * popScale[i] * (1f + w * WiggleScale * Mathf.Sin(3.3f * t + i));
                    v.root.localEulerAngles = new Vector3(0f, 0f, rot);
                    v.root.localScale = new Vector3(sc, sc, 1f);

                    for (int k = 0; k < v.sparkles.Count; k++)
                    {
                        float a = 0.5f + 0.5f * Mathf.Sin(4f * t + k * 2.1f + i * 1.3f);
                        v.sparkles[k].localScale = Vector3.one * (0.35f + 0.65f * a);
                        v.sparkleG[k].color = WithAlpha(Theme.OnColor, a);
                    }
                }
                else
                {
                    var v = sleepy[i];
                    float u = Mathf.Repeat(t + i * 0.8f, ZLoop) / ZLoop;
                    v.z.anchoredPosition = new Vector2(Theme.D(v.zBase.x + 3f * u), Theme.D(v.zBase.y + ZRise * u));
                    v.zText.color = WithAlpha(Theme.OnColor, Mathf.Sin(Mathf.PI * u));
                }
            }
        }

        void SeedConfetti()
        {
            var rng = new System.Random(ConfettiSeed);
            for (int i = 0; i < ConfettiCount; i++)
            {
                float size = 6f + (float)rng.NextDouble() * 8f;
                bool round = i % 2 == 0;
                confetti[i].rectTransform.sizeDelta = new Vector2(Theme.D(size), Theme.D(round ? size : size * 0.6f));
                float ang = Mathf.PI * 0.5f + ((float)rng.NextDouble() * 2f - 1f) * ConfettiSpread; // up +- spread
                float speed = ConfettiSpeed * (0.4f + (float)rng.NextDouble() * 0.7f);
                cVel[i] = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * speed;
                cSpin[i] = ((float)rng.NextDouble() * 2f - 1f) * 540f;
                confetti[i].gameObject.SetActive(false);
            }
        }

        void ApplyConfetti(float t)
        {
            float age = t - ConfettiT0;
            if (skipped || age < 0f) return;
            if (!confettiOn)
            {
                if (age >= ConfettiLife) return;
                confettiOn = true;
                // top of the stars row when they fire
                confettiOrigin = new Vector2(0f, -(BodyOffsetAt(ConfettiT0) + Theme.D(midY - MidD * 0.5f * starScale)));
                foreach (var c in confetti) c.gameObject.SetActive(true);
            }
            if (age >= ConfettiLife)
            {
                foreach (var c in confetti) c.gameObject.SetActive(false);
                confettiOn = false;
                return;
            }

            float alpha = Mathf.Clamp01((ConfettiLife - age) / ConfettiFade);
            for (int i = 0; i < ConfettiCount; i++)
            {
                var v = cVel[i];
                var pos = new Vector2(v.x * age, v.y * age - 0.5f * ConfettiGravity * age * age);
                var c = confetti[i];
                c.rectTransform.anchoredPosition = confettiOrigin + pos * Theme.K;
                c.rectTransform.localEulerAngles = new Vector3(0f, 0f, cSpin[i] * age);
                c.color = WithAlpha(c.color, alpha);
            }
        }

        /// <summary>Closed ArrowGraphic line (exact stroke). x = progress 0..1; hidden outside it.</summary>
        void DrawRing(ArrowGraphic ring, float x, float r0, float r1, float w0, float w1)
        {
            bool on = x >= 0f && x < 1f;
            if (ring.gameObject.activeSelf != on) ring.gameObject.SetActive(on);
            if (!on) return;
            float r = Theme.D(Mathf.Lerp(r0, r1, x));
            pts.Clear();
            const int seg = 64;
            for (int i = 0; i <= seg; i++)
            {
                float a = i / (float)seg * Mathf.PI * 2f;
                pts.Add(new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r);
            }
            ring.thickness = Theme.D(Mathf.Lerp(w0, w1, x));
            ring.color = WithAlpha(Theme.TitleGold, 1f - x);
            ring.SetPoints(pts);
        }

        // ------------------------------------------------------------------ easing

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

        static float EaseInOutCubic(float x)
        {
            x = Mathf.Clamp01(x);
            return x < 0.5f ? 4f * x * x * x : 1f - Mathf.Pow(-2f * x + 2f, 3f) * 0.5f;
        }

        static float EaseOutBack(float x, float c1)
        {
            float c3 = c1 + 1f, a = x - 1f;
            return 1f + c3 * a * a * a + c1 * a * a;
        }
    }
}
