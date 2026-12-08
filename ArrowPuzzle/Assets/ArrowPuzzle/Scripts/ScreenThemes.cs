using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.UI;

namespace ArrowPuzzle
{
    /// <summary>
    /// THEMES, reskin "game style" (ReskinDesign/Themes.html): back, the purple THEMES ribbon, the coin pill, a scrolling
    /// 2-column grid of the six theme cards and the tab bar above the banner. Each card shows the first shape's board drawn in that
    /// theme (gradient background, its Lines, Zones colours, Night glow), the name and one button: IN USE (green, check;
    /// the card is gold) / USE (blue) / price (orange, coin) / FREE (purple, video: one rewarded ad). A theme not owned
    /// also has a lock on its picture. Buying or watching unlocks and applies the theme; applying rebuilds every screen
    /// in the new colours. Open with ScreenThemes.Open(); back returns to the screen that opened it.
    /// </summary>
    public class ScreenThemes : AppScreen
    {
        // all numbers are the design's px on a 390 x 844 screen
        const float CardW = 172f, CardH = 204f, CardR = 22f, Lip = 5f;
        const float PitchX = 182f, PitchY = 214f, GridX = 18f;
        const float ViewTop = 150f, PadTop = 10f, PadBottom = 24f; // first card at y 160; room over the raised tab
        const float PicW = 148f, PicH = 100f, PicTop = 13f, PicR = 16f, PicBorder = 3f;
        // under the picture: the name, then the button; its navy block (ReskinKit.ButtonBase) ends 12 px above the border
        const float NameTop = 118f, NameH = 24f;
        const float BtnW = 136f, BtnH = 36f, BtnTop = 147f, BtnR = 14f;
        const float CoinTextMax = 48f, ToastGap = 4f;
        const int PreviewShape = 0; // the first shape's thumbnail
        static readonly Vector2 PreviewSize = new Vector2(132f, 86f);
        static readonly string[] Order = { "cream", "paper", "ocean", "sunset", "night", "zones" }; // the design's order

        static readonly Vector3[] corners = new Vector3[4];
        static string pendingToast; // shown by the rebuilt screen after a theme switch

        RectTransform backdrop, underTabs, tabs, view, content, coinPill;
        ScrollRect scroll;
        Text coins;
        ScreenKit.Toast toast;
        readonly List<RectTransform> previewHolders = new List<RectTransform>();
        readonly List<GameObject> previews = new List<GameObject>();
        int adRequest;

        public static void Open() { GameApp.I.Show("ScreenThemes"); }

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
            // the cards are placed by hand, so the content's height is too
            Object.DestroyImmediate(content.GetComponent<ContentSizeFitter>());
            for (int i = 0; i < Order.Length; i++) BuildCard(i, Themes.Get(Order[i]));
            int rows = (Order.Length + 1) / 2;
            content.sizeDelta = new Vector2(0f, Theme.D(PadTop + rows * PitchY - (PitchY - CardH) + PadBottom));

            BuildHeader();
            tabs = ReskinKit.TabBar(Root, 2, OnTab);
            toast = new ScreenKit.Toast(Root);
        }

        void BuildHeader()
        {
            RectTransform inner;
            var back = ReskinKit.Button3D(Root, "Back", Theme.OrangeTop, Theme.OrangeBottom, Theme.OrangeEdge, 27f, 5f, 16f,
                                          () => OnBack(), out inner);
            ReskinKit.At(back, 16f, 20f, 54f, 54f);
            ReskinKit.Icon(inner, "caret_left", 28f);

            var ribbon = ReskinKit.Ribbon(Root, 180f, Theme.PurpleTop, Theme.PurpleBottom, Theme.PurpleEdge, "THEMES", 28f);
            ribbon.anchoredPosition = new Vector2(0f, -Theme.D(47f));

            // the coin pill, in one rect so it can shake as a whole
            coinPill = Ui.New(Root, "Coins");
            ReskinKit.At(coinPill, 276f, 101f, 96f, 46f);
            var pill = ReskinKit.Box(coinPill, "Pill", Theme.HudFill, 20f);
            ReskinKit.At(pill.rectTransform, 6f, 3f, 90f, 40f);
            var edge = ReskinKit.Outline(pill.rectTransform, Theme.HudEdge, 20f, 2f);
            Ui.Fill(edge.rectTransform);
            var coin = ReskinKit.Icon(coinPill, "coin", 32f);
            ReskinKit.At(coin.rectTransform, 4f, 4f, 38f, 38f);
            coins = ReskinKit.Title(coinPill, "0", 20f, Theme.OnColor, 2f, 3.5f);
            coins.horizontalOverflow = HorizontalWrapMode.Overflow;
            ReskinKit.At(coins.rectTransform, 36f, 9f, 50f, 28f);
        }

        // ------------------------------------------------------------------ cards

        void BuildCard(int i, ThemeData t)
        {
            bool owned = Save.IsThemeOwned(t.Id);
            bool inUse = Theme.Current != null && Theme.Current.Id == t.Id;

            var slot = Ui.New(content, "Theme_" + t.Id);
            ReskinKit.At(slot, GridX + (i % 2) * PitchX, PadTop + (i / 2) * PitchY, CardW, CardH);

            var sprite = inUse ? ReskinKit.CardFace(CardW, CardH, CardR, Lip, Theme.YellowTop, Theme.YellowBottom)
                               : ReskinKit.CardFace(CardW, CardH, CardR, Lip, Theme.ThemeCard, Theme.ThemeCard);
            var face = Ui.Img(slot, "Card", sprite, Color.white);
            face.raycastTarget = false;
            ReskinKit.At(face.rectTransform, 0f, 0f, CardW, CardH + Lip);

            // picture: the theme's background (gradient sprite, or solid) inside a rounded mask
            var border = ReskinKit.Box(slot, "Picture", Theme.PictureEdge, PicR);
            ReskinKit.At(border.rectTransform, (CardW - PicW) * 0.5f, PicTop, PicW, PicH);
            var frame = ReskinKit.Box(border.rectTransform, "Frame", Color.white, PicR - PicBorder);
            ReskinKit.Inset(frame.rectTransform, PicBorder, PicBorder, PicBorder, PicBorder);
            frame.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            var bgSprite = Theme.BgSprite(t);
            var bg = Ui.Img(frame.rectTransform, "Bg", bgSprite, bgSprite != null ? Color.white : t.BgTop);
            bg.raycastTarget = false;
            Ui.Fill(bg.rectTransform);
            var holder = Ui.New(frame.rectTransform, "Holder");
            Ui.Fill(holder);
            previewHolders.Add(holder);

            if (!owned)
            {
                // on the card, over the picture's corner
                var badge = Ui.Img(slot, "Lock", Theme.CircleHD, Theme.Navy);
                badge.raycastTarget = false;
                ReskinKit.At(badge.rectTransform, CardW - 36f, 5f, 30f, 30f);
                ReskinKit.Icon(badge.rectTransform, "lock", 22f);
            }

            var name = ReskinKit.Title(slot, t.Name, 20f, Theme.OnColor, 2f, 3.5f);
            ReskinKit.At(name.rectTransform, 0f, NameTop, CardW, NameH);

            BuildButton(slot, t, owned, inUse);
        }

        void BuildButton(RectTransform slot, ThemeData t, bool owned, bool inUse)
        {
            string id = t.Id;
            if (inUse)
            {
                RectTransform c;
                var b = Button(slot, Theme.GreenTop, Theme.GreenBottom, Theme.GreenEdge, () => { }, out c);
                new IconLabel(c, "check", 20f, "IN USE", 18f);
                b.GetComponent<Button>().interactable = false;
                b.GetComponent<Press3D>().enabled = false;
            }
            else if (owned)
            {
                RectTransform c;
                Button(slot, Theme.BlueTop, Theme.BlueBottom, Theme.BlueEdge, () => Use(id), out c);
                var label = ReskinKit.Title(c, "USE", 18f, Theme.OnColor, 2f, 3.5f);
                Ui.Fill(label.rectTransform);
            }
            else if (t.UnlockByAd)
            {
                RectTransform c;
                Button(slot, Theme.PurpleTop, Theme.PurpleBottom, Theme.PurpleEdge, () => WatchAd(id), out c);
                new IconLabel(c, "video", 22f, "FREE", 18f);
            }
            else
            {
                RectTransform c;
                Button(slot, Theme.OrangeTop, Theme.OrangeBottom, Theme.OrangeEdge, () => Buy(id), out c);
                new IconLabel(c, "coin", 22f, t.PriceCoins.ToString(), 18f);
            }
        }

        static RectTransform Button(RectTransform slot, Color top, Color bottom, Color edge, System.Action onClick, out RectTransform inner)
        {
            var b = ReskinKit.Button3D(slot, "Button", top, bottom, edge, BtnR, 14f, 11f, onClick, out inner);
            ReskinKit.At(b, (CardW - BtnW) * 0.5f, BtnTop, BtnW, BtnH);
            return b;
        }

        // ------------------------------------------------------------------ actions

        void Use(string id)
        {
            Save.ThemeId = id;
            AnalyticsService.ThemeUse(id);
            Theme.Apply(id); // rebuilds every screen (this one included) in the new colours
        }

        void Buy(string id)
        {
            var t = Themes.Get(id);
            if (!Save.SpendCoins(t.PriceCoins, "theme " + id))
            {
                ScreenKit.Shake(coinPill);
                toast.Show("Not enough coins", ToastY());
                return;
            }
            Save.UnlockTheme(id);
            Sfx.Play(Sfx.Id.Coin);
            AnalyticsService.ThemeUnlock(id, "coins");
            pendingToast = t.Name + " unlocked!";
            Use(id);
        }

        void WatchAd(string id)
        {
            if (Ads.IsRewardedBusy) { toast.Show("Ad not ready, try again", ToastY()); return; }
            int req = ++adRequest;
            Ads.ShowRewarded(() =>
            {
                // the reward is kept even if this screen is gone; it is applied only while the screen is still showing
                Save.UnlockTheme(id);
                AnalyticsService.ThemeUnlock(id, "ad");
                if (req != adRequest || Root == null || !Root.gameObject.activeInHierarchy) return;
                pendingToast = Themes.Get(id).Name + " unlocked!";
                Use(id);
            }, () =>
            {
                if (req == adRequest && Root != null && Root.gameObject.activeInHierarchy) toast.Show("Ad not ready, try again", ToastY());
            });
        }

        static float ToastY() { return Ads.BannerHeightDesign + ReskinKit.TabsH + ToastGap; }

        void OnTab(int tab)
        {
            if (tab == 0) ScreenShapes.Open();
            else GameApp.I.Show("ScreenHome");
        }

        // ------------------------------------------------------------------ show / hide

        public override void OnShow()
        {
            Save.CoinsChanged -= SetCoins;
            Save.CoinsChanged += SetCoins;
            Ads.BannerHeightChanged -= Layout;
            Ads.BannerHeightChanged += Layout;
            Ads.Banner(true, "ScreenThemes");
            SetCoins();
            Layout();

            // previews: drawn once per visit, freed on hide
            var heart = Campaign.Thumb(PreviewShape);
            for (int i = 0; i < previewHolders.Count && i < Order.Length; i++)
                previews.Add(LevelPreview.Create(previewHolders[i], heart, Themes.Get(Order[i]), PreviewSize, false).gameObject);

            if (pendingToast != null)
            {
                toast.Show(pendingToast, ToastY());
                pendingToast = null;
            }
        }

        public override void OnHide()
        {
            Save.CoinsChanged -= SetCoins;
            Ads.BannerHeightChanged -= Layout;
            Ads.Banner(false, "ScreenThemes");
            adRequest++;
            toast.Hide();
            foreach (var p in previews) if (p != null) Object.Destroy(p);
            previews.Clear();
        }

        public override bool OnBack()
        {
            ScreenKit.GoBack("ScreenThemes");
            return true;
        }

        void SetCoins()
        {
            coins.text = Save.Coins.ToString("N0", CultureInfo.InvariantCulture);
            float k = Mathf.Min(1f, Theme.D(CoinTextMax) / Mathf.Max(1f, coins.preferredWidth));
            coins.rectTransform.localScale = new Vector3(k, k, 1f);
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
