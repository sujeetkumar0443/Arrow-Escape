using System;
using System.Globalization;
using UnityEngine;
using UnityEngine.UI;

namespace ArrowPuzzle
{
    /// <summary>
    /// Home, reskin "game style" (ReskinDesign/Home.html): skips pill, coin pill with "+", Settings; the level card with
    /// the current level's real board, the red LEVEL ribbon, HARD on every 10th level and two arrows that step through
    /// the unlocked levels; the green PLAY (shine and breathing); the Shapes / Home / Themes tab bar above the banner.
    /// Tapping the card opens Shapes. The skips pill gives +2 skips by rewarded ad when none are left.
    /// Dev route (Editor / Development Build): hold the coin pill 1 s, or tap it 7 times in 3 s.
    /// </summary>
    public class ScreenHome : AppScreen
    {
        // all numbers are the design's px on a 390 x 844 screen
        const float DesignH = 844f;

        // ---- level card: 26 from the left, 338 x 430 at y 128; the picture box inside it
        const float CardX = 26f, CardW = 338f, CardR = 30f, CardTop = 128f, CardTopSmall = 112f, CardMinH = 200f;
        const float PicX = 20f, PicW = 298f, PicR = 22f, PicTop = 58f, PicTopSmall = 46f, PicBottom = 74f, PicBottomSmall = 62f;
        const float CaptionUp = 45f, CaptionUpSmall = 38f; // caption / step button centres above the card's bottom
        const float StepD = 36f, StepSide = PicX;                    // both arrows this far in from the card's edges
        const float StepX = CardW * 0.5f - StepSide - StepD * 0.5f;  // their centres from the card's centre
        const float StepFade = 0.6f, StepIconAlpha = 0.75f;          // disabled: washed towards the panel colour

        // ---- PLAY and the gaps under the card; on short screens they close up (Compact)
        const float PlayX = 45f, PlayW = 300f, PlayH = 92f;
        const float CardToPlay = 26f, CardToPlaySmall = 18f, PlayToTabs = 44f, PlayToTabsSmall = 16f;
        const float CompactRange = 220f; // design px of missing height at which everything is at its small value

        // ---- tab bar: 96 high, the Home tab raised 14 above it
        const float TabsH = 110f, TabRaise = 14f;

        // ---- animations
        const float RingPeriod = 1.4f, RingGrow = 0.4f, RingAlpha = 0.25f;
        const float PopTime = 0.2f, PopScale = 1.12f;

        const int SkipBonus = 2;
        const int HardEvery = 10; // Campaign.D: every 10th level is a boss level
        const float ToastGap = 4f;

        static readonly Vector3[] corners = new Vector3[4];

        RectTransform backdrop, card, picture, ribbon, ring, hardTag, prev, next, playRoot, tabs, underTabs;
        Image ringImg, pictureFill;
        Text coins, skipsValue, levelTitle, caption;
        CanvasGroup prevGroup, nextGroup;
        GameObject preview;
        string previewKey;
        Vector2 previewSize; // design px, set by Layout
        ScreenKit.Toast toast;
        bool skipWaiting;
        int skipRequest;

        int selected = 1, unlocked = 1;
        float popT = -1f;
        float laidOutH = -1f, laidOutUnder = -1f;

        protected override void Build()
        {
            BuildBackdrop();
            underTabs = ReskinKit.Box(Root, "UnderTabs", Theme.TabBottom, 0.5f).rectTransform; // behind the banner
            BannerPlaceholder.Create(Root); // just above the background, under everything else
            BuildTopBar();
            BuildCard();
            BuildPlay();
            BuildTabs();

            toast = new ScreenKit.Toast(Root);
            Root.gameObject.AddComponent<HomeTicker>().tick = Tick;
            BannerDebug.Create(Root, "ScreenHome"); // only when Ads.ShowBannerDebug
            Refresh();
        }

        // ------------------------------------------------------------------ build

        /// <summary>Sky gradient and the faint arrow pattern over the whole canvas.</summary>
        void BuildBackdrop()
        {
            backdrop = Ui.New(Root, "Backdrop");
            var sky = Ui.Img(backdrop, "Sky", ReskinKit.Sky, Color.white);
            sky.raycastTarget = false;
            Ui.Fill(sky.rectTransform);
            ReskinKit.ArrowPattern(backdrop);
        }

        void BuildTopBar()
        {
            // skips left today (tap: OnSkips)
            Text value;
            var skips = HudPill("Skips", 16f, 104f, "skip", 26f, 68f, out value);
            skipsValue = value;
            Tappable(skips, OnSkips);

            var coinPill = HudPill("Coins", 144f, 148f, "coin", 32f, 78f, out value);
            coins = value;
            // TEMPORARY dev routes to the long-arrow samples (LongSamplesDev.OpenList: Editor / Development Build only,
            // logs "blocked" otherwise): hold the coin pill 1 s, or tap it 7 times within 3 s
            coinPill.GetComponent<Image>().raycastTarget = true;
            coinPill.gameObject.AddComponent<LongPressTrigger>().onHold = () => LongSamplesDev.OpenList("coin long press");
            coinPill.gameObject.AddComponent<MultiTapTrigger>().onTaps = () => LongSamplesDev.OpenList("coin taps");

            RectTransform content;
            var plus = ReskinKit.Button3D(Root, "AddCoins", Theme.GreenTop, Theme.GreenBottom, Theme.GreenEdge, 10f, 3f, 10f,
                                          () => toast.Show("Win levels to earn coins", ToastY()), out content);
            // small, with a 3 px block: it ends 3 px inside the pill, top and bottom
            At(plus, 262f, 25f, 30f, 31f);
            ReskinKit.Inset((RectTransform)plus.Find("Block"), 0f, 3f, 0f, -3f);
            ReskinKit.Icon(content, "plus", 16f);

            var settings = ReskinKit.Button3D(Root, "Settings", Theme.BlueTop, Theme.BlueBottom, Theme.BlueEdge, 27f, 5f, 16f,
                                              () => GameApp.I.Show("ScreenSettings"), out content);
            At(settings, 318f, 16f, 54f, 54f);
            ReskinKit.Icon(content, "gear", 28f);
        }

        /// <summary>HUD pill (navy see-through, white edge) with its icon over the left end and a number.</summary>
        RectTransform HudPill(string name, float x, float pillW, string icon, float iconD, float numberX, out Text number)
        {
            var hit = Ui.Img(Root, name, null, Color.clear);
            hit.raycastTarget = false;
            var rt = hit.rectTransform;
            At(rt, x, 19f, pillW + 6f, 46f);

            var fill = ReskinKit.Box(rt, "Pill", Theme.HudFill, 20f);
            Ui.PlaceD(fill.rectTransform, Ui.TL, new Vector2(6f, -3f), new Vector2(pillW, 40f));
            var edge = ReskinKit.Outline(fill.rectTransform, Theme.HudEdge, 20f, 2f);
            Ui.Fill(edge.rectTransform);

            var ic = ReskinKit.Icon(rt, icon, iconD);
            ic.rectTransform.anchoredPosition = new Vector2(Theme.D(23f - (pillW + 6f) * 0.5f), 0f);

            number = ReskinKit.Title(rt, "0", 20f, Theme.OnColor, 2f, 3.5f);
            Ui.PlaceD(number.rectTransform, Ui.TL, Ui.C, new Vector2(numberX, -22f), new Vector2(70f, 26f));
            return rt;
        }

        /// <summary>The level card: picture box, caption, step arrows (all inside), ribbon and HARD tag (on top).</summary>
        void BuildCard()
        {
            card = Ui.New(Root, "Card");
            var border = ReskinKit.Panel(card, CardR);
            Tappable(border, ScreenShapes.Open, false); // tapping the card opens the Shapes gallery

            var pic = ReskinKit.Box(card, "Picture", Theme.PictureEdge, PicR);
            picture = pic.rectTransform;
            pictureFill = ReskinKit.Box(picture, "Fill", Theme.PanelTop, PicR - 3f);
            ReskinKit.Inset(pictureFill.rectTransform, 3f, 3f, 3f, 3f);

            caption = Ui.Label(card, "", 18f, Theme.BodyText, Weight.Bold);

            prev = StepButton("Prev", "caret_left", -1, out prevGroup);
            next = StepButton("Next", "caret_right", 1, out nextGroup);

            // ribbon: pulse ring behind, two notched tails, the red bar, the level number
            ribbon = Ui.New(Root, "Ribbon");
            ringImg = ReskinKit.Box(ribbon, "Ring", Theme.OnColor, 12f);
            ring = ringImg.rectTransform;
            Ui.PlaceD(ring, Ui.C, new Vector2(0f, 0f), new Vector2(200f, 58f));
            Tail(ribbon, -105f, false);
            Tail(ribbon, 105f, true);
            var block = ReskinKit.Box(ribbon, "Block", Theme.Navy, 12f);
            Ui.PlaceD(block.rectTransform, Ui.C, new Vector2(0f, -5f), new Vector2(200f, 58f));
            var bar = ReskinKit.Box(ribbon, "Bar", Theme.Navy, 12f);
            Ui.PlaceD(bar.rectTransform, Ui.C, Vector2.zero, new Vector2(200f, 58f));
            var low = ReskinKit.Box(bar.rectTransform, "Edge", Theme.RedEdge, 9f);
            ReskinKit.Inset(low.rectTransform, 3f, 3f, 3f, 3f);
            var red = ReskinKit.Gradient(ReskinKit.Box(bar.rectTransform, "Fill", Color.white, 9f), Theme.RedTop, Theme.RedBottom);
            ReskinKit.Inset(red.rectTransform, 3f, 3f, 3f, 9f);
            levelTitle = ReskinKit.Title(ribbon, "LEVEL 1", 30f, Theme.OnColor, 2.5f, 4f);
            Ui.PlaceD(levelTitle.rectTransform, Ui.C, new Vector2(0f, 1.5f), new Vector2(190f, 40f));

            var tag = ReskinKit.Box(Root, "Hard", Theme.Navy, 15f);
            hardTag = tag.rectTransform;
            var tagFill = ReskinKit.Gradient(ReskinKit.Box(hardTag, "Fill", Color.white, 12f), Theme.RedTop, Theme.RedBottom);
            ReskinKit.Inset(tagFill.rectTransform, 3f, 3f, 3f, 3f);
            var hard = ReskinKit.Title(hardTag, "HARD", 16f, Theme.OnColor, 1.8f, 3.3f);
            Ui.Fill(hard.rectTransform);
        }

        /// <summary>One notched end of the ribbon, centred x from the ribbon's centre, 14 lower than the bar's top.</summary>
        static void Tail(RectTransform parent, float x, bool right)
        {
            const int w = 150, h = 156; // 50 x 52 at 3 px per design px
            var sprite = ReskinKit.Bake(w, h, (px, py) =>
            {
                float fromOuter = right ? w - px : px;
                float notch = 0.22f * w * (1f - Mathf.Abs(py - h * 0.5f) / (h * 0.5f)); // depth of the V at this height
                float a = Mathf.Clamp01(fromOuter - notch + 0.5f);
                bool border = px < 9f || px > w - 9f || py < 9f || py > h - 9f;
                Color c = border ? Theme.Navy : Theme.RedEdge;
                c.a = a;
                return c;
            });
            var img = Ui.Img(parent, "Tail", sprite, Color.white);
            img.raycastTarget = false;
            Ui.PlaceD(img.rectTransform, Ui.C, new Vector2(x, -11f), new Vector2(50f, 52f));
        }

        RectTransform StepButton(string name, string icon, int dir, out CanvasGroup group)
        {
            RectTransform content;
            var rt = ReskinKit.Button3D(card, name, Theme.BlueTop, Theme.BlueBottom, Theme.BlueEdge, StepD * 0.5f, 4f, 10f,
                                        () => Step(dir), out content);
            rt.Find("SoftShadow").gameObject.SetActive(false); // too heavy on the white card
            ReskinKit.Icon(content, icon, 20f);
            group = rt.gameObject.AddComponent<CanvasGroup>();
            return rt;
        }

        void BuildPlay()
        {
            // playRoot (placed by Layout) > 3D button (press squash; AddShine: sweep and breathing)
            playRoot = Ui.New(Root, "Play");
            RectTransform content;
            var button = ReskinKit.Button3D(playRoot, "Button", Theme.GreenTop, Theme.GreenBottom, Theme.GreenEdge, 30f, 30f, 28f,
                                            Play, out content);
            Ui.Fill(button);
            ReskinKit.AddShine(button, 0.8f, true);
            var icon = ReskinKit.Icon(content, "play", 30f);
            icon.rectTransform.anchoredPosition = new Vector2(Theme.D(-50f), 0f);
            var label = ReskinKit.Title(content, "PLAY", 44f, Theme.OnColor, 2f, 3.5f);
            Ui.PlaceD(label.rectTransform, Ui.C, new Vector2(24f, 0f), new Vector2(160f, 60f));
        }

        /// <summary>Shapes / Home / Themes; Home is the selected tab (raised, gold).</summary>
        void BuildTabs()
        {
            tabs = Ui.New(Root, "Tabs");

            var bar = ReskinKit.Box(tabs, "Bar", Theme.Navy, 0.5f);
            bar.raycastTarget = true;
            At(bar.rectTransform, 0f, TabRaise, 390f, TabsH - TabRaise);
            var blue = ReskinKit.Gradient(ReskinKit.Box(bar.rectTransform, "Fill", Color.white, 0.5f), Theme.TabTop, Theme.TabBottom);
            ReskinKit.Inset(blue.rectTransform, 0f, 4f, 0f, 0f);
            var light = ReskinKit.Box(bar.rectTransform, "Light", new Color(1f, 1f, 1f, 0.25f), 0.5f);
            At(light.rectTransform, 0f, 4f, 390f, 3f);

            var on = ReskinKit.TopBox(tabs, "Selected", Theme.Navy, 22f);
            At(on.rectTransform, 138f, 0f, 114f, 104f);
            var gold = ReskinKit.Gradient(ReskinKit.TopBox(on.rectTransform, "Fill", Color.white, 19f), Theme.TabOnTop, Theme.TabOnBottom);
            ReskinKit.Inset(gold.rectTransform, 3f, 3f, 3f, 3f);
            var shine = ReskinKit.TopBox(on.rectTransform, "Shine", new Color(1f, 1f, 1f, 0.5f), 19f);
            ReskinKit.Inset(shine.rectTransform, 3f, 3f, 3f, 3f);
            var body = ReskinKit.Gradient(ReskinKit.TopBox(on.rectTransform, "Body", Color.white, 19f), Theme.TabOnTop, Theme.TabOnBottom);
            ReskinKit.Inset(body.rectTransform, 3f, 7f, 3f, 3f);

            Tab("Shapes", 0f, "heart", 28f, 52f, 80.8f, 16f, ScreenShapes.Open);
            Tab("Home", 130f, "house", 42f, 34f, 74.5f, 19f, null);
            Tab("Themes", 260f, "palette", 31f, 52f, 80.8f, 16f, ScreenThemes.Open);
        }

        void Tab(string label, float x, string icon, float iconD, float iconY, float labelY, float font, Action onClick)
        {
            var hit = Ui.Img(tabs, "Tab_" + label, null, Color.clear);
            var rt = hit.rectTransform;
            At(rt, x, 0f, 130f, TabsH);
            var ic = ReskinKit.Icon(rt, icon, iconD);
            ic.rectTransform.anchoredPosition = new Vector2(0f, Theme.D(TabsH * 0.5f - iconY));
            var t = ReskinKit.Title(rt, label, font, Theme.OnColor, 2f, 3.5f);
            Ui.PlaceD(t.rectTransform, Ui.TC, Ui.C, new Vector2(0f, -labelY), new Vector2(130f, 26f));
            Tappable(hit, onClick);
        }

        static void Tappable(RectTransform rt, Action onClick) { Tappable(rt.GetComponent<Image>(), onClick); }

        static void Tappable(Image img, Action onClick, bool squash = true)
        {
            img.raycastTarget = true;
            var btn = img.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.transition = Selectable.Transition.None;
            if (squash) img.gameObject.AddComponent<PressScale>();
            btn.onClick.AddListener(() =>
            {
                Sfx.Play(Sfx.Id.Click);
                if (onClick != null) onClick();
            });
        }

        /// <summary>Places rt like the design's HTML: left / top / width / height from the parent's top-left (centre pivot).</summary>
        static void At(RectTransform rt, float x, float y, float w, float h)
        {
            Ui.PlaceD(rt, Ui.TL, Ui.C, new Vector2(x + w * 0.5f, -(y + h * 0.5f)), new Vector2(w, h));
        }

        // ------------------------------------------------------------------ show / refresh

        public override void OnShow()
        {
            laidOutH = -1f;
            Ads.BannerHeightChanged -= OnBannerHeight; // never twice
            Ads.BannerHeightChanged += OnBannerHeight;
            Ads.Banner(true, "ScreenHome"); // popups on top keep it; only leaving Home hides it
            Save.CoinsChanged -= SetCoins;
            Save.CoinsChanged += SetCoins;
            Save.SkipsChanged -= SetSkips;
            Save.SkipsChanged += SetSkips;
            MusicPlayer.PlayHome();
            previewKey = null; // the hero preview is drawn again (theme / progress may have changed elsewhere)
            Refresh();
            Layout();
            // past the prebuilt set: the level PLAY starts (and the one after) begin building now
            if (Campaign.IsPlayable(Save.UnlockedGlobal)) Levels.Prefetch(Save.UnlockedGlobal);
            if (Campaign.IsPlayable(Save.UnlockedGlobal + 1)) Levels.Prefetch(Save.UnlockedGlobal + 1);
            Debug.Log("[Coins] Home shows " + coins.text + " (saved " + Save.Coins + ")");
        }

        public override void OnHide()
        {
            Ads.BannerHeightChanged -= OnBannerHeight;
            Save.CoinsChanged -= SetCoins;
            Save.SkipsChanged -= SetSkips;
            Ads.Banner(false, "ScreenHome"); // ignored when the next screen (game) asks for it in the same frame
            skipRequest++;
            skipWaiting = false;
            toast.Hide();
            popT = -1f;
            ribbon.localScale = Vector3.one;
            if (preview != null) Destroy(preview); // frees the preview meshes
            preview = null;
            previewKey = null;
        }

        static void Destroy(GameObject go) { UnityEngine.Object.Destroy(go); }

        /// <summary>Coins, skips and the card back on the highest unlocked level.</summary>
        void Refresh()
        {
            // highest level the arrows offer: the unlocked one, kept within this release (ReleaseLevelCap)
            unlocked = Campaign.ReleaseLevelCap > 0 ? Mathf.Min(Save.UnlockedGlobal, Campaign.ReleaseLevelCap) : Save.UnlockedGlobal;
            popT = -1f;
            ribbon.localScale = Vector3.one;
            SetSelected(Save.UnlockedGlobal);
            SetCoins();
            SetSkips();
        }

        void SetCoins()
        {
            coins.text = Save.Coins.ToString("N0", CultureInfo.InvariantCulture);
            Fit(coins, 64f); // very large totals shrink instead of running under the "+"
        }

        static void Fit(Text t, float maxD)
        {
            float k = Mathf.Min(1f, Theme.D(maxD) / Mathf.Max(1f, t.preferredWidth));
            t.rectTransform.localScale = new Vector3(k, k, 1f);
        }

        /// <summary>Skips pill: skips left today; "..." while its video runs.</summary>
        void SetSkips()
        {
            skipsValue.text = skipWaiting ? "..." : Save.SkipsLeft.ToString();
        }

        /// <summary>
        /// Skips pill: with no skips left, one rewarded ad adds SkipBonus skips for today (as the game's Skip pill);
        /// with skips left, a short note (they are used from a level).
        /// </summary>
        void OnSkips()
        {
            if (skipWaiting) return;
            if (Save.SkipsLeft > 0)
            {
                toast.Show(Save.SkipsLeft + " skips left today. Use them in a level.", ToastY());
                return;
            }
            if (Ads.IsRewardedBusy) { toast.Show("Ad not ready, try again", ToastY()); return; }
            int id = ++skipRequest;
            skipWaiting = true;
            SetSkips();
            Ads.ShowRewarded(() =>
            {
                if (id != skipRequest) return;
                skipWaiting = false;
                Save.AddSkipBonus(SkipBonus); // raises SkipsChanged -> SetSkips
                SetSkips();
                toast.Show("+" + SkipBonus + " skips", ToastY());
            }, () =>
            {
                if (id != skipRequest) return;
                skipWaiting = false;
                SetSkips();
                toast.Show("Ad not ready, try again", ToastY());
            });
        }

        /// <summary>Just above the tab bar.</summary>
        float ToastY() { return Under() + TabsH + ToastGap; }

        /// <summary>Height kept free under the tab bar: the banner.</summary>
        static float Under() { return Ads.BannerHeightDesign; }

        /// <summary>Kept within the unlocked levels; updates the ribbon, HARD, the arrows and the picture.</summary>
        void SetSelected(int level)
        {
            selected = Mathf.Clamp(level, 1, unlocked);
            levelTitle.text = "LEVEL " + selected;
            Fit(levelTitle, 184f);
            hardTag.gameObject.SetActive(selected % HardEvery == 0);

            SetStep(prev, prevGroup, selected > 1);
            SetStep(next, nextGroup, selected < unlocked);

            caption.text = Campaign.TypeTitle(selected); // the arrow count follows with the picture
            if (previewSize.x > 0f) DrawPreview(previewSize);
        }

        /// <summary>
        /// A step arrow on or off. Off is the same button with every layer washed out and still opaque (a see-through
        /// group would show the navy base through the face).
        /// </summary>
        static void SetStep(RectTransform button, CanvasGroup g, bool on)
        {
            g.interactable = g.blocksRaycasts = on;
            Color navy = Wash(Theme.Navy, on);
            button.Find("Block").GetComponent<Image>().color = navy;
            button.Find("Press/Face").GetComponent<Image>().color = navy;
            button.Find("Press/InnerEdge").GetComponent<Image>().color = Wash(Theme.BlueEdge, on);
            var fill = button.Find("Press/Fill").GetComponent<VerticalGradient>();
            fill.top = Wash(Theme.BlueTop, on);
            fill.bottom = Wash(Theme.BlueBottom, on);
            fill.GetComponent<Image>().SetVerticesDirty();
            button.Find("Press/Content").GetChild(0).GetComponent<Image>().color = new Color(1f, 1f, 1f, on ? 1f : StepIconAlpha);
        }

        static Color Wash(Color c, bool on) { return on ? c : Color.Lerp(c, Theme.PanelBottom, StepFade); }

        void Step(int dir)
        {
            int level = Mathf.Clamp(selected + dir, 1, unlocked);
            if (level != selected) Pick(level);
        }

        void Pick(int level)
        {
            SetSelected(level);
            popT = 0f;
        }

        void Play()
        {
            // every level of this release done and the last one picked: "More levels coming soon" (it offers a replay)
            if (Campaign.PastCap(Save.UnlockedGlobal) && selected == unlocked)
            {
                GameApp.I.Show("ScreenComingSoon");
                return;
            }
            GameApp.I.CurrentLevel = selected;
            GameApp.I.Show("ScreenGame");
        }

        // ------------------------------------------------------------------ layout

        /// <summary>
        /// Top bar from the top; tab bar and PLAY from the bottom, above the banner; the card takes the height between
        /// (430 on the design's 390 x 844; on shorter screens the gaps close up first). Re-run when the height or the
        /// banner changes.
        /// </summary>
        void Layout()
        {
            float h = Root.rect.height / Theme.K;
            float under = Under();
            FitBackdrop(); // follows the safe area
            if (h <= 0f || (Mathf.Abs(h - laidOutH) < 0.5f && Mathf.Abs(under - laidOutUnder) < 0.5f && previewKey != null)) return;
            laidOutH = h;
            laidOutUnder = under;

            float small = Mathf.Clamp01((DesignH - (h - under)) / CompactRange);
            float cardTop = Mathf.Lerp(CardTop, CardTopSmall, small);
            float tabsTop = h - under - TabsH;
            float playTop = tabsTop - Mathf.Lerp(PlayToTabs, PlayToTabsSmall, small) - PlayH - ReskinKit.ButtonBase;
            float cardH = Mathf.Max(CardMinH, playTop - Mathf.Lerp(CardToPlay, CardToPlaySmall, small) - 8f - cardTop);

            At(tabs, 0f, tabsTop, 390f, TabsH);
            // under the tab bar, down past the safe area to the screen's edge
            At(underTabs, 0f, h - under, 390f, under + 200f);

            At(playRoot, PlayX, playTop, PlayW, PlayH);

            At(card, CardX, cardTop, CardW, cardH);
            At(ribbon, 95f, cardTop - 26f, 200f, 58f);
            At(hardTag, 286f, cardTop + 12f, 70f, 30f);
            hardTag.localEulerAngles = new Vector3(0f, 0f, -8f);

            float picTop = Mathf.Lerp(PicTop, PicTopSmall, small);
            float picH = Mathf.Min(PicW, cardH - picTop - Mathf.Lerp(PicBottom, PicBottomSmall, small));
            At(picture, PicX, picTop, PicW, picH);

            float lineY = cardH - Mathf.Lerp(CaptionUp, CaptionUpSmall, small);
            At(caption.rectTransform, CardW * 0.5f - 95f, lineY - 13f, 190f, 26f);
            At(prev, CardW * 0.5f - StepX - StepD * 0.5f, lineY - StepD * 0.5f, StepD, StepD);
            At(next, CardW * 0.5f + StepX - StepD * 0.5f, lineY - StepD * 0.5f, StepD, StepD);

            previewSize = new Vector2(PicW - 16f, picH - 16f);
            DrawPreview(previewSize);
        }

        /// <summary>
        /// The current level's real board (the level PLAY starts) in the current theme's arrow colours, as large as fits;
        /// redrawn only on a change. The default theme uses the reskin's colours.
        /// </summary>
        void DrawPreview(Vector2 sizeD)
        {
            int level = selected;
            var theme = Theme.Current ?? Themes.Get(Themes.Default);
            string key = level + "|" + theme.Id + "|" + Mathf.RoundToInt(sizeD.x) + "x" + Mathf.RoundToInt(sizeD.y);
            if (key == previewKey && preview != null) return;
            if (preview != null) Destroy(preview);
            preview = null;
            var data = HeroLevel(level);
            if (data == null)
            {
                previewKey = null; // a generated level still building: the layout check tries again next frame
                return;
            }
            // the picture only: no board tiles behind the arrows
            var look = new ThemeData
            {
                Id = theme.Id, Card = theme.Card, Ink = theme.Ink, Tile = Color.clear,
                Lines = theme.Id == Themes.Default ? Theme.GameArrows : theme.Lines, LineMode = theme.LineMode, Glow = theme.Glow,
            };
            pictureFill.color = theme.Card; // dark themes keep their light arrows readable
            preview = LevelPreview.Create(picture, data, look, sizeD, false).gameObject;
            caption.text = Campaign.TypeTitle(level) + " \u00B7 " + data.pieces.Count + " arrows";
            previewKey = key;
        }

        // the last parsed hero level (Levels.TryGet: null while a generated level is still building)
        static int heroLevel;
        static LevelData heroData;

        static LevelData HeroLevel(int level)
        {
            if (heroData == null || heroLevel != level)
            {
                heroData = Levels.TryGet(level);
                heroLevel = level;
            }
            return heroData;
        }

        /// <summary>The backdrop covers the whole canvas (Root is the safe area), like the splash's background.</summary>
        void FitBackdrop()
        {
            var canvas = GameApp.I.CanvasRoot;
            canvas.GetWorldCorners(corners);
            Vector2 bl = Root.InverseTransformPoint(corners[0]);
            Vector2 tr = Root.InverseTransformPoint(corners[2]);
            Vector2 min = Root.rect.min;
            backdrop.anchorMin = backdrop.anchorMax = backdrop.pivot = Vector2.zero;
            backdrop.anchoredPosition = bl - min;
            backdrop.sizeDelta = tr - bl;
        }

        void OnBannerHeight()
        {
            laidOutH = -1f;
            Layout();
        }

        // ------------------------------------------------------------------ per frame

        /// <summary>From HomeTicker.Update: layout check, the pulsing ring and the pick pop.</summary>
        void Tick()
        {
            Layout();
            float t = Time.unscaledTime, dt = Time.unscaledDeltaTime;

            float k = Mathf.Repeat(t, RingPeriod) / RingPeriod;
            float grow = RingGrow * EaseOutCubic(k);
            ring.localScale = new Vector3(1f + grow * 0.3f, 1f + grow, 1f);
            var c = Theme.OnColor;
            c.a = RingAlpha * (1f - k);
            ringImg.color = c;

            if (popT >= 0f)
            {
                popT += dt;
                float p = Mathf.Clamp01(popT / PopTime);
                float s = 1f + (PopScale - 1f) * Mathf.Sin(Mathf.PI * p); // 1 -> 1.12 -> 1
                ribbon.localScale = new Vector3(s, s, 1f);
                if (p >= 1f) popT = -1f;
            }
        }

        static float EaseOutCubic(float x)
        {
            float a = 1f - x;
            return 1f - a * a * a;
        }
    }

    /// <summary>Per-frame tick for ScreenHome (lives on the screen's Root, so it only runs while Home is shown).</summary>
    public class HomeTicker : MonoBehaviour
    {
        public Action tick;

        void Update() { if (tick != null) tick(); }
    }
}
