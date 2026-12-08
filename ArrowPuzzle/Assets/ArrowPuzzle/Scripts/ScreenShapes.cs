using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.UI;

namespace ArrowPuzzle
{
    /// <summary>
    /// SHAPES gallery, reskin "game style" (ReskinDesign/Shapes.html): back, the purple SHAPES ribbon, "N of 100 freed",
    /// the coin pill, a scrolling 2-column grid of all 100 base shapes in level order and the tab bar above the banner.
    /// Cards: done / reached (white, stars of its first level) / current (the first shape not done: gold, PLAY) / locked
    /// (see-through navy, dimmed grey arrows under a round lock badge, "Locked" pill). The 100 slots are empty until they scroll near the view; a card is then
    /// built once per visit, and all are freed on hide. Tap: unlocked = play its first level (Campaign.FirstLevel, a
    /// replay once done); locked = toast. Open with ScreenShapes.Open(); back returns to the screen that opened it.
    /// </summary>
    public class ScreenShapes : AppScreen
    {
        // all numbers are the design's px on a 390 x 844 screen
        const int Columns = 2;
        const float CardW = 170f, CardH = 236f, CardR = 24f, Lip = 5f;
        const float PitchX = 184f, PitchY = 250f, GridX = 18f;
        const float ViewTop = 150f, PadTop = 6f, PadBottom = 24f; // first card at y 156; room over the raised tab
        const float PicW = 144f, PicH = 138f, PicTop = 14f;
        // under the picture: the name, then stars / PLAY / Locked; both end well above the card's bottom edge
        const float NameTop = 158f, NameH = 26f, RowTop = 188f, RowH = 32f, PillW = 104f, StarD = 30f, StarPitch = 33f;
        const float BadgeD = 62f, LockedThumbAlpha = 0.6f;
        const float CoinTextMax = 48f, NameMax = CardW - 22f, ToastGap = 4f;

        static readonly Vector3[] corners = new Vector3[4];

        class Card
        {
            public RectTransform slot;
            public bool built;
        }

        RectTransform backdrop, underTabs, tabs, view, content;
        ScrollRect scroll;
        Text coins, freed;
        ScreenKit.Toast toast;
        readonly List<Card> cards = new List<Card>();
        int current = -1; // the first shape whose first level is not completed

        public static void Open() { GameApp.I.Show("ScreenShapes"); }

        // ------------------------------------------------------------------ build

        protected override void Build()
        {
            backdrop = Ui.New(Root, "Backdrop");
            var sky = Ui.Img(backdrop, "Sky", ReskinKit.Sky, Color.white);
            sky.raycastTarget = false;
            Ui.Fill(sky.rectTransform);
            ReskinKit.ArrowPattern(backdrop);

            underTabs = ReskinKit.Box(Root, "UnderTabs", Theme.TabBottom, 0.5f).rectTransform; // behind the banner
            BannerPlaceholder.Create(Root);

            scroll = ScreenKit.Scroll(Root, out view, out content);
            // the slots are placed here (BuildSlots), so the content's height is set by hand
            Object.DestroyImmediate(content.GetComponent<ContentSizeFitter>());
            scroll.onValueChanged.AddListener(_ => EnsureCards());

            BuildHeader();
            tabs = ReskinKit.TabBar(Root, 0, OnTab);
            toast = new ScreenKit.Toast(Root);
        }

        void BuildHeader()
        {
            RectTransform inner;
            var back = ReskinKit.Button3D(Root, "Back", Theme.OrangeTop, Theme.OrangeBottom, Theme.OrangeEdge, 27f, 5f, 16f,
                                          () => OnBack(), out inner);
            ReskinKit.At(back, 16f, 20f, 54f, 54f);
            ReskinKit.Icon(inner, "caret_left", 28f);

            var ribbon = ReskinKit.Ribbon(Root, 180f, Theme.PurpleTop, Theme.PurpleBottom, Theme.PurpleEdge, "SHAPES", 28f);
            ribbon.anchoredPosition = new Vector2(0f, -Theme.D(47f));

            freed = ReskinKit.Title(Root, "", 20f, Theme.OnColor, 2f, 3.5f);
            freed.alignment = TextAnchor.MiddleLeft;
            ReskinKit.At(freed.rectTransform, 22f, 110f, 240f, 28f);

            var pill = ReskinKit.Box(Root, "Coins", Theme.HudFill, 20f);
            ReskinKit.At(pill.rectTransform, 282f, 104f, 90f, 40f);
            var edge = ReskinKit.Outline(pill.rectTransform, Theme.HudEdge, 20f, 2f);
            Ui.Fill(edge.rectTransform);
            var coin = ReskinKit.Icon(Root, "coin", 32f);
            ReskinKit.At(coin.rectTransform, 280f, 105f, 38f, 38f);
            coins = ReskinKit.Title(Root, "0", 20f, Theme.OnColor, 2f, 3.5f);
            coins.horizontalOverflow = HorizontalWrapMode.Overflow;
            ReskinKit.At(coins.rectTransform, 312f, 110f, 50f, 28f);
        }

        // ------------------------------------------------------------------ cards

        /// <summary>Empty slots on every show, so progress and locks are always current.</summary>
        void BuildSlots()
        {
            ClearCards();
            current = -1;
            int done = 0;
            for (int i = 0; i < Campaign.ShapeCount; i++)
            {
                if (Campaign.ShapeDone(i)) done++;
                else if (current < 0) current = i;
                var slot = Ui.New(content, "Shape_" + Campaign.Shapes[i]);
                ReskinKit.At(slot, GridX + (i % Columns) * PitchX, PadTop + (i / Columns) * PitchY, CardW, CardH);
                cards.Add(new Card { slot = slot });
            }
            int rows = (Campaign.ShapeCount + Columns - 1) / Columns;
            content.sizeDelta = new Vector2(0f, Theme.D(PadTop + rows * PitchY - (PitchY - CardH) + PadBottom));
            freed.text = done + " of " + Campaign.ShapeCount + " freed";
        }

        void ClearCards()
        {
            foreach (var c in cards)
                if (c.slot != null)
                {
                    c.slot.gameObject.SetActive(false);
                    Object.Destroy(c.slot.gameObject); // frees the thumbnail meshes
                }
            cards.Clear();
        }

        /// <summary>Builds the cards in the view and one row either side; each one once per visit.</summary>
        void EnsureCards()
        {
            if (cards.Count == 0) return;
            float top = content.anchoredPosition.y / Theme.K - PadTop;
            float height = scroll.viewport.rect.height / Theme.K;
            int first = Mathf.Max(0, Mathf.FloorToInt(top / PitchY) - 1) * Columns;
            int end = Mathf.Min(cards.Count, (Mathf.CeilToInt((top + height) / PitchY) + 1) * Columns);
            for (int i = first; i < end; i++)
                if (!cards[i].built) BuildCard(i);
        }

        void BuildCard(int i)
        {
            cards[i].built = true;
            var theme = Theme.Current ?? Themes.Get(Themes.Default);
            bool locked = !Campaign.IsShapeUnlocked(i);
            bool isCurrent = !locked && i == current;

            Sprite sprite = locked ? Face(Theme.LockedCard, Theme.LockedCard)
                          : isCurrent ? Face(Theme.YellowTop, Theme.YellowBottom)
                          : Face(theme.Card, theme.Card); // dark themes keep their light arrows readable
            var face = Ui.Img(cards[i].slot, "Card", sprite, Color.white);
            var rt = face.rectTransform;
            ReskinKit.At(rt, 0f, 0f, CardW, CardH + Lip);
            int shape = i;
            ScreenKit.Tap(face, () => OnTap(shape));

            if (isCurrent && theme.Dark)
            {
                var box = ReskinKit.Box(rt, "Picture", theme.Card, 18f);
                ReskinKit.At(box.rectTransform, 8f, 9f, CardW - 16f, PicH + 10f);
            }

            var holder = Ui.New(rt, "Thumb");
            ReskinKit.At(holder, (CardW - PicW) * 0.5f, PicTop, PicW, PicH);
            // the arrows only (no board tiles); locked = one grey
            var look = new ThemeData
            {
                Id = theme.Id, Card = theme.Card, Ink = theme.Ink, Tile = Color.clear,
                Lines = locked ? new[] { Theme.LockedArrow } : theme.Id == Themes.Default ? Theme.GameArrows : theme.Lines,
                LineMode = locked ? LineMode.Random : theme.LineMode, Glow = !locked && theme.Glow,
            };
            LevelPreview.Create(holder, Campaign.Thumb(i), look, new Vector2(PicW, PicH), false);
            if (locked) holder.gameObject.AddComponent<CanvasGroup>().alpha = LockedThumbAlpha;

            var name = ReskinKit.Title(rt, Campaign.FirstLevel(i) + " · " + Campaign.Title(Campaign.Shapes[i]),
                                       20f, Theme.OnColor, 1.8f, 3.3f);
            name.horizontalOverflow = HorizontalWrapMode.Overflow;
            ReskinKit.At(name.rectTransform, 0f, NameTop, CardW, NameH);
            Fit(name, NameMax);

            if (locked)
            {
                var badge = Ui.Img(rt, "LockBadge", LockBadge, Color.white);
                badge.raycastTarget = false;
                ReskinKit.At(badge.rectTransform, (CardW - BadgeD) * 0.5f, PicTop + (PicH - BadgeD) * 0.5f, BadgeD, BadgeD);
                Pill(rt, "Locked", Theme.PillFill, Theme.PillFill, Theme.LockedText, 17f);
            }
            else if (isCurrent)
            {
                Pill(rt, "PLAY", Theme.GreenTop, Theme.GreenBottom, Theme.OnColor, 19f);
            }
            else
            {
                // the best result on its first level (none yet: reached by a skip)
                int stars = Save.Stars(Campaign.FirstLevel(i));
                for (int s = 0; s < 3; s++)
                {
                    var sp = s < stars ? ReskinKit.Star(Theme.YellowTop, Theme.StarBottom)
                                       : ReskinKit.Star(Theme.CardStarDimTop, Theme.CardStarDimBottom);
                    var star = Ui.Img(rt, "Star", sp, Color.white);
                    star.raycastTarget = false;
                    ReskinKit.At(star.rectTransform, CardW * 0.5f + (s - 1) * StarPitch - StarD * 0.5f,
                                 RowTop + (RowH - StarD) * 0.5f, StarD, StarD);
                }
            }
        }

        /// <summary>The card's bottom pill (PLAY / Locked): navy rim, a fill and the label.</summary>
        static void Pill(RectTransform card, string text, Color top, Color bottom, Color textColor, float fontD)
        {
            var rim = ReskinKit.Box(card, text, Theme.Navy, RowH * 0.5f);
            ReskinKit.At(rim.rectTransform, (CardW - PillW) * 0.5f, RowTop, PillW, RowH);
            var fill = ReskinKit.Gradient(ReskinKit.Box(rim.rectTransform, "Fill", Color.white, RowH * 0.5f - 3f), top, bottom);
            ReskinKit.Inset(fill.rectTransform, 3f, 3f, 3f, 3f);
            var label = ReskinKit.Title(rim.rectTransform, text, fontD, textColor, 2f, 3f);
            Ui.Fill(label.rectTransform);
        }

        static Sprite lockBadge;

        /// <summary>
        /// A navy circle with a pale ring and Phosphor's "lock" fill (MIT, its 256 box): gold body, white shackle.
        /// </summary>
        static Sprite LockBadge
        {
            get
            {
                if (lockBadge != null) return lockBadge;
                const int size = 192;
                const float unit = 0.56f * size / 192f;          // sprite px per icon unit: the lock is 56 % of the badge
                const float half = size * 0.5f;
                return lockBadge = ReskinKit.Bake(size, size, (px, py) =>
                {
                    float r = Mathf.Sqrt((px - half) * (px - half) + (py - half) * (py - half));
                    Color c = Theme.Navy;
                    float ring = Mathf.Clamp01(r - (half - 11f) + 0.5f) * Mathf.Clamp01(half - 5f - r + 0.5f);
                    c = Color.Lerp(c, Theme.LockedText, ring);

                    // icon coordinates, y down; the lock spans y 8..224, so its middle is 116
                    float x = (px - half) / unit + 128f, y = (py - half) / unit + 116f;
                    float shackle = y < 56f ? Mathf.Abs(Mathf.Sqrt((x - 128f) * (x - 128f) + (y - 56f) * (y - 56f)) - 40f) - 8f
                                            : Mathf.Max(Mathf.Abs(Mathf.Abs(x - 128f) - 40f) - 8f, y - 88f);
                    c = Color.Lerp(c, Theme.OnColor, Mathf.Clamp01(0.5f - shackle * unit));
                    float qx = Mathf.Max(Mathf.Abs(x - 128f) - 80f, 0f), qy = Mathf.Max(Mathf.Abs(y - 152f) - 56f, 0f);
                    float body = Mathf.Sqrt(qx * qx + qy * qy) - 16f;
                    Color gold = Color.Lerp(Theme.YellowTop, Theme.StarBottom, Mathf.InverseLerp(80f, 224f, y));
                    c = Color.Lerp(c, gold, Mathf.Clamp01(0.5f - body * unit));
                    float hole = Mathf.Sqrt((x - 128f) * (x - 128f) + (y - 152f) * (y - 152f)) - 14f;
                    c = Color.Lerp(c, Theme.Navy, Mathf.Clamp01(0.5f - hole * unit));

                    c.a = Mathf.Clamp01(half - r);
                    return c;
                });
            }
        }

        static Sprite Face(Color top, Color bottom) { return ReskinKit.CardFace(CardW, CardH, CardR, Lip, top, bottom); }

        static void Fit(Text t, float maxD)
        {
            float k = Mathf.Min(1f, Theme.D(maxD) / Mathf.Max(1f, t.preferredWidth));
            t.rectTransform.localScale = new Vector3(k, k, 1f);
        }

        // ------------------------------------------------------------------ tap

        void OnTap(int shape)
        {
            if (!Campaign.IsShapeUnlocked(shape))
            {
                toast.Show("Reach level " + Campaign.FirstLevel(shape) + " to unlock",
                           Ads.BannerHeightDesign + ReskinKit.TabsH + ToastGap);
                return;
            }
            GameApp.I.CurrentLevel = Campaign.FirstLevel(shape); // its round-0 level (a replay once it is done)
            GameApp.I.Show("ScreenGame");
        }

        void OnTab(int tab)
        {
            if (tab == 1) GameApp.I.Show("ScreenHome");
            else ScreenThemes.Open();
        }

        // ------------------------------------------------------------------ show / hide

        public override void OnShow()
        {
            Save.CoinsChanged -= SetCoins;
            Save.CoinsChanged += SetCoins;
            Ads.BannerHeightChanged -= Layout;
            Ads.BannerHeightChanged += Layout;
            Ads.Banner(true, "ScreenShapes");
            SetCoins();
            BuildSlots();
            Layout();
        }

        public override void OnHide()
        {
            Save.CoinsChanged -= SetCoins;
            Ads.BannerHeightChanged -= Layout;
            Ads.Banner(false, "ScreenShapes");
            toast.Hide();
            ClearCards();
        }

        public override bool OnBack()
        {
            // Themes is a neighbour tab, not a parent: its back returns here, so going back to it would loop
            if (GameApp.I.PreviousScreen == "ScreenThemes") GameApp.I.Show("ScreenHome");
            else ScreenKit.GoBack("ScreenShapes");
            return true;
        }

        void SetCoins()
        {
            coins.text = Save.Coins.ToString("N0", CultureInfo.InvariantCulture);
            Fit(coins, CoinTextMax);
        }

        /// <summary>The tab bar above the banner, the grid between the header and the bar; scrolled to the top.</summary>
        void Layout()
        {
            float under = Ads.BannerHeightDesign;
            FitBackdrop();
            Ui.PlaceD(tabs, Ui.BC, new Vector2(0.5f, 0f), new Vector2(0f, under), new Vector2(390f, ReskinKit.TabsH));
            // under the tab bar, down past the safe area to the screen's edge
            Ui.PlaceD(underTabs, Ui.BC, new Vector2(0.5f, 1f), new Vector2(0f, under), new Vector2(390f, under + 200f));
            view.offsetMin = new Vector2(0f, Theme.D(under + ReskinKit.TabBarH));
            view.offsetMax = new Vector2(0f, -Theme.D(ViewTop));
            scroll.StopMovement();
            content.anchoredPosition = Vector2.zero;
            EnsureCards();
        }

        /// <summary>The backdrop covers the whole canvas (Root is the safe area), as on Home.</summary>
        void FitBackdrop()
        {
            GameApp.I.CanvasRoot.GetWorldCorners(corners);
            Vector2 bl = Root.InverseTransformPoint(corners[0]);
            Vector2 tr = Root.InverseTransformPoint(corners[2]);
            Vector2 min = Root.rect.min;
            backdrop.anchorMin = backdrop.anchorMax = backdrop.pivot = Vector2.zero;
            backdrop.anchoredPosition = bl - min;
            backdrop.sizeDelta = tr - bl;
        }
    }
}
