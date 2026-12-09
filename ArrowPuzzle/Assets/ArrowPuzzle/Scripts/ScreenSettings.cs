using System;
using UnityEngine;
using UnityEngine.UI;

namespace ArrowPuzzle
{
    /// <summary>
    /// SETTINGS, reskin "game style" (ReskinDesign/Settings.html): a popup-style panel over the dimmed sky with the purple
    /// ribbon and the Close X, the Sound / Music / Vibration switches, SHARE and RATE, MUSIC CREDITS (only when credits
    /// exist), PRIVACY OPTIONS (only where UMP requires it) and the version line. It is a screen (not IsPopup), so it
    /// keeps its banner; the whole block scales down when a short screen needs it.
    /// Close (or the phone's back key) returns to the screen that opened it. Opened from Home only: ScreenGame.OnShow
    /// starts its level again, so a trip here from the game would restart the level.
    /// </summary>
    public class ScreenSettings : AppScreen
    {
        // all numbers are the design's px on a 390 x 844 screen
        const float PanelX = 24f, PanelY = 150f, PanelW = 342f, PanelR = 30f, PanelBlock = 8f;
        const float RibbonTop = 120f, RibbonW = 210f, RibbonY = 149f;
        const float RowX = 46f, RowY = 210f, RowPitch = 80f, RowW = 298f, RowH = 70f, RowR = 22f, RowBorder = 3f;
        const float SwitchW = 86f, SwitchH = 44f, SwitchBorder = 3f, SwitchEdge = 5f, KnobD = 30f;
        const float ShareY = 470f, ShareW = 140f, ShareH = 62f;
        const float ExtraY = 550f, ExtraH = 58f, ExtraPitch = 78f; // the full-width buttons under SHARE / RATE
        const float VersionGap = 28f, VersionH = 17f, PanelPad = 54f; // VersionGap: button bottom -> text; PanelPad: text top -> panel bottom
        const float BannerGap = 8f, BottomPad = 16f, MinTop = 8f;

        static readonly Vector3[] corners = new Vector3[4];

        RectTransform backdrop, card, panel, version, credits, privacy, policy;
        SwitchToggle sound, music, haptics;

        // ------------------------------------------------------------------ build

        protected override void Build()
        {
            backdrop = Ui.New(Root, "Backdrop");
            var sky = Ui.Img(backdrop, "Sky", ReskinKit.Sky, Color.white);
            sky.raycastTarget = false;
            Ui.Fill(sky.rectTransform);
            ReskinKit.ArrowPattern(backdrop);
            var dim = Ui.Img(backdrop, "Dim", null, Theme.WinDim);
            dim.raycastTarget = false;
            Ui.Fill(dim.rectTransform);
            BannerPlaceholder.Create(Root);

            // the popup, laid out in the design's px from its top; Layout() moves and scales it as a whole
            card = Ui.New(Root, "Card");
            Ui.PlaceD(card, Ui.TC, Vector2.zero, new Vector2(390f, 844f));

            panel = Ui.New(card, "Panel");
            ReskinKit.Panel(panel, PanelR);

            var ribbon = ReskinKit.Ribbon(card, RibbonW, Theme.PurpleTop, Theme.PurpleBottom, Theme.PurpleEdge, "SETTINGS", 28f);
            ribbon.anchoredPosition = new Vector2(0f, -Theme.D(RibbonY));

            RectTransform inner;
            var close = ReskinKit.Button3D(card, "Close", Theme.RedTop, Theme.RedBottom, Theme.RedEdge, 24f, 5f, 14f,
                                           GoBack, out inner);
            ReskinKit.At(close, 316f, 134f, 48f, 48f);
            ReskinKit.Icon(inner, "close", 22f);

            sound = SwitchRow(card, RowY + 0f, "speaker", "Sound", () => Save.Sound, v =>
            {
                Save.Sound = v;
                AnalyticsService.SettingsChanged("sound", v ? "on" : "off");
            });
            music = SwitchRow(card, RowY + RowPitch, "music", "Music", () => Save.Music, v =>
            {
                MusicPlayer.SetEnabled(v);
                AnalyticsService.SettingsChanged("music", v ? "on" : "off");
            });
            haptics = SwitchRow(card, RowY + 2f * RowPitch, "vibrate", "Vibration", () => Save.Haptics, v =>
            {
                Save.Haptics = v;
                AnalyticsService.SettingsChanged("vibration", v ? "on" : "off");
            });

            var share = ReskinKit.Button3D(card, "Share", Theme.BlueTop, Theme.BlueBottom, Theme.BlueEdge, 20f, 14f, 19f,
                                           AppLinks.Share, out inner);
            ReskinKit.At(share, RowX, ShareY, ShareW, ShareH);
            ReskinKit.Title(inner, "SHARE", 22f, Theme.OnColor, 2f, 3.5f).rectTransform.sizeDelta = Vector2.zero;

            var rate = ReskinKit.Button3D(card, "Rate", Theme.OrangeTop, Theme.OrangeBottom, Theme.OrangeEdge, 20f, 14f, 19f,
                                          AppLinks.Rate, out inner);
            ReskinKit.At(rate, RowX + RowW - ShareW, ShareY, ShareW, ShareH);
            StarLabel(inner, "RATE");

            if (AppLinks.HasPrivacyPolicy)
            {
                RectTransform pin;
                policy = ReskinKit.Button3D(card, "PrivacyPolicy", Theme.BlueTop, Theme.BlueBottom, Theme.BlueEdge, 20f, 30f, 17f,
                                            AppLinks.OpenPrivacyPolicy, out pin);
                new IconLabel(pin, "shield", 24f, "PRIVACY POLICY", 20f);
            }
            if (PopupMusicCredits.CreditsText.Length > 0)
                credits = Wide("MusicCredits", "MUSIC CREDITS", Theme.BlueTop, Theme.BlueBottom, Theme.BlueEdge,
                               () => GameApp.I.Open("PopupMusicCredits"));
            privacy = Wide("PrivacyOptions", "PRIVACY OPTIONS", Theme.PurpleTop, Theme.PurpleBottom, Theme.PurpleEdge,
                           OnPrivacyOptions);

            var line = Ui.Label(card, "Arrow Escape: Tap Out · Version " + Application.version, 14f, Theme.FootText, Weight.Bold);
            version = line.rectTransform;

            RefreshPrivacyOptions();
            BannerDebug.Create(Root, "ScreenSettings"); // only when Ads.ShowBannerDebug
        }

        public override void OnShow()
        {
            sound.Refresh();
            music.Refresh();
            haptics.Refresh();
            RefreshPrivacyOptions();
            Ads.BannerHeightChanged -= Layout; // never twice
            Ads.BannerHeightChanged += Layout;
            Ads.Banner(true, "ScreenSettings"); // wins over the previous screen's hide in the same frame
            Layout();
        }

        public override void OnHide()
        {
            Ads.BannerHeightChanged -= Layout;
            Ads.Banner(false, "ScreenSettings"); // ignored when the next screen (Home) asks for it in the same frame
        }

        public override bool OnBack()
        {
            GoBack();
            return true;
        }

        /// <summary>To the screen that opened Settings; Home when there is none.</summary>
        static void GoBack()
        {
            string prev = GameApp.I.PreviousScreen;
            if (string.IsNullOrEmpty(prev) || prev == "ScreenSettings" || !GameApp.I.Show(prev)) GameApp.I.Show("ScreenHome");
        }

        // ------------------------------------------------------------------ layout

        /// <summary>
        /// Places the popup between the safe-area top and the banner: at the design's height when there is room, higher
        /// (then smaller) when not. It is measured with PRIVACY OPTIONS shown, so nothing above moves when it appears.
        /// </summary>
        void Layout()
        {
            float h = Root.rect.height / Theme.K;
            if (h <= 0f) return;
            FitBackdrop();
            float banner = Ads.BannerHeightDesign;
            float free = h - (banner > 0f ? banner + BannerGap : BottomPad);
            float tall = PanelBottom(1 + (credits != null ? 1 : 0) + (policy != null ? 1 : 0)) + PanelBlock - RibbonTop;
            float scale = Mathf.Min(1f, (free - MinTop * 2f) / tall);
            float top = Mathf.Clamp((free - tall * scale) * 0.5f, MinTop, RibbonTop);
            card.localScale = new Vector3(scale, scale, 1f);
            card.anchoredPosition = new Vector2(0f, Theme.D(RibbonTop * scale - top));
        }

        static float VersionTop(int wide) { return ExtraY + (wide - 1) * ExtraPitch + ExtraH + VersionGap; }

        static float PanelBottom(int wide) { return VersionTop(wide) + PanelPad; }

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

        // ------------------------------------------------------------------ pieces

        /// <summary>
        /// White row: Phosphor icon, name and the ON / OFF switch, at height y in a 390 wide card. Also used by PopupPause.
        /// </summary>
        internal static SwitchToggle SwitchRow(Transform card, float y, string icon, string text, Func<bool> get, Action<bool> set)
        {
            var row = ReskinKit.Box(card, text + "Row", Theme.PictureEdge, RowR).rectTransform;
            ReskinKit.At(row, RowX, y, RowW, RowH);
            var white = ReskinKit.Box(row, "Fill", Color.white, RowR - RowBorder);
            ReskinKit.Inset(white.rectTransform, RowBorder, RowBorder, RowBorder, RowBorder);

            var image = ReskinKit.Icon(row, icon, 32f);
            ReskinKit.At(image.rectTransform, 17f, 19f, 38f, 38f); // 32 x the PNG's outline room
            var label = Ui.Label(row, text, 22f, Theme.Navy, Weight.Bold, TextAnchor.MiddleLeft);
            ReskinKit.At(label.rectTransform, 67f, 25f, 120f, 26f);

            var hit = ReskinKit.Box(row, "Switch", Theme.Navy, SwitchH * 0.5f);
            hit.raycastTarget = true;
            ReskinKit.At(hit.rectTransform, RowW - RowBorder - 18f - SwitchW, 16f, SwitchW, SwitchH);

            var sw = hit.gameObject.AddComponent<SwitchToggle>();
            sw.get = get;
            sw.on = SwitchSide(hit.rectTransform, true);
            sw.off = SwitchSide(hit.rectTransform, false);

            var btn = hit.gameObject.AddComponent<Button>();
            btn.targetGraphic = hit;
            btn.transition = Selectable.Transition.None;
            hit.gameObject.AddComponent<PressScale>();
            btn.onClick.AddListener(() =>
            {
                Sfx.Play(Sfx.Id.Click);
                set(!get());
                sw.Refresh();
            });
            sw.Refresh();
            return sw;
        }

        /// <summary>One state of a switch inside its navy border: green "ON" with the knob right, red "OFF" with it left.</summary>
        static GameObject SwitchSide(RectTransform track, bool on)
        {
            var side = Ui.New(track, on ? "On" : "Off");
            Ui.Fill(side);
            float r = SwitchH * 0.5f - SwitchBorder;
            var edge = ReskinKit.Box(side, "Edge", on ? Theme.GreenEdge : Theme.RedEdge, r);
            ReskinKit.Inset(edge.rectTransform, SwitchBorder, SwitchBorder, SwitchBorder, SwitchBorder);
            var fill = ReskinKit.Gradient(ReskinKit.Box(side, "Fill", Color.white, r),
                                          on ? Theme.GreenTop : Theme.RedTop, on ? Theme.GreenBottom : Theme.RedBottom);
            ReskinKit.Inset(fill.rectTransform, SwitchBorder, SwitchBorder, SwitchBorder, SwitchBorder + SwitchEdge);

            var text = ReskinKit.Title(side, on ? "ON" : "OFF", 16f, Theme.OnColor, 1.5f, 2f);
            ReskinKit.At(text.rectTransform, on ? 13f : 39f, 12f, on ? 26f : 36f, 19f);

            var knob = ReskinKit.Box(side, "Knob", Theme.Navy, KnobD * 0.5f);
            ReskinKit.At(knob.rectTransform, on ? 51f : 7f, 7f, KnobD, KnobD);
            var face = ReskinKit.Gradient(ReskinKit.Box(knob.rectTransform, "Face", Color.white, KnobD * 0.5f - 2f),
                                          Theme.PanelTop, Theme.KnobBottom);
            ReskinKit.Inset(face.rectTransform, 2f, 2f, 2f, 2f);
            return side.gameObject;
        }

        /// <summary>The design's gold star and an outlined label, centred together.</summary>
        static void StarLabel(RectTransform parent, string text)
        {
            const float star = 24f, gap = 8f;
            var label = ReskinKit.Title(parent, text, 22f, Theme.OnColor, 2f, 3.5f);
            float w = label.preferredWidth / Theme.K;
            float left = -(star + gap + w) * 0.5f;
            var image = Ui.Img(parent, "Star", ReskinKit.Star(Theme.YellowTop, Theme.StarBottom), Color.white);
            image.raycastTarget = false;
            Ui.PlaceD(image.rectTransform, Ui.C, new Vector2(left + star * 0.5f, 0f), new Vector2(star, star));
            Ui.PlaceD(label.rectTransform, Ui.C, new Vector2(left + star + gap + w * 0.5f, 0f), new Vector2(w, 30f));
        }

        /// <summary>A full-width button under SHARE / RATE (placed by RefreshPrivacyOptions).</summary>
        RectTransform Wide(string name, string text, Color top, Color bottom, Color edge, Action onClick)
        {
            RectTransform inner;
            var button = ReskinKit.Button3D(card, name, top, bottom, edge, 20f, 30f, 17f, onClick, out inner);
            ReskinKit.Title(inner, text, 20f, Theme.OnColor, 2f, 3.5f).rectTransform.sizeDelta = Vector2.zero;
            return button;
        }

        // ------------------------------------------------------------------ privacy

        /// <summary>PRIVACY OPTIONS only where UMP requires it; the panel and the version line end under the last button.</summary>
        void RefreshPrivacyOptions()
        {
            bool on = ConsentService.PrivacyOptionsRequired;
            privacy.gameObject.SetActive(on);
            int wide = 0;
            if (policy != null) ReskinKit.At(policy, RowX, ExtraY + wide++ * ExtraPitch, RowW, ExtraH);
            if (credits != null) ReskinKit.At(credits, RowX, ExtraY + wide++ * ExtraPitch, RowW, ExtraH);
            if (on) ReskinKit.At(privacy, RowX, ExtraY + wide++ * ExtraPitch, RowW, ExtraH);
            ReskinKit.At(version, PanelX, VersionTop(wide), PanelW, VersionH);
            ReskinKit.At(panel, PanelX, PanelY, PanelW, PanelBottom(wide) - PanelY);
        }

        /// <summary>UMP's privacy options form; the new choice reaches Analytics and ads through ConsentService.Changed.</summary>
        void OnPrivacyOptions()
        {
            ConsentService.ShowPrivacyOptions(() =>
            {
                if (Root.gameObject.activeInHierarchy) RefreshPrivacyOptions(); // still on Settings
            });
        }
    }

    /// <summary>The ON / OFF switch of a Settings row: shows the side that matches the saved value.</summary>
    public class SwitchToggle : MonoBehaviour
    {
        public Func<bool> get;
        public GameObject on, off;

        public void Refresh()
        {
            bool v = get != null && get();
            on.SetActive(v);
            off.SetActive(!v);
        }
    }
}
