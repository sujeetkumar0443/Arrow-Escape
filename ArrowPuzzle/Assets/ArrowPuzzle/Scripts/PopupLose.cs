using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace ArrowPuzzle
{
    /// <summary>
    /// Full-screen level failed ("game style", ReskinDesign/Failed.html: sky, arrow pattern and dim; a white panel under
    /// the blue OUT OF LIVES ribbon with the broken heart and "Get one more life and keep going!"; round red Close
    /// (= Home); green "+1 LIFE" revive (rewarded, once per loss); purple SKIP LEVEL (rewarded) with the skips left in a
    /// badge, or yellow "+2 SKIPS" with an AD badge at 0; orange RESTART under the panel; and the 300x250 MREC
    /// (MrecSlot, MrecKind.Lose) - when it has a place, everything above it is laid out smaller. No interstitials on
    /// this screen. A failed or unavailable video shows a short toast that covers nothing tappable. Rises in (content,
    /// then message, then buttons); the revive button pulses once visible; a tear slides off the heart. Unscaled time.
    /// </summary>
    public class PopupLose : AppScreen
    {
        public override bool IsPopup { get { return true; } }

        // rise animation (s since OnShow / design px)
        const float RiseFrom = 90f, CardTime = 0.6f;
        const float MsgT0 = 0.75f, MsgTime = 0.3f;
        const float ButtonsT0 = 0.85f, ButtonsTime = 0.4f;
        const float PulseAmp = 0.03f, PulseSpeed = 5f;
        const float WaitAlpha = 0.55f; // a reward button while its video loads / plays
        const string WatchText = "+1 LIFE", WaitText = "LOADING...";
        const string SkipText = "SKIP LEVEL", BonusText = "+2 SKIPS", ToastText = "Ad not ready, try again";
        const int SkipBonus = 2;

        // sizes (design px), as designed; ApplyLayout scales them down above an ad
        const float BarW = 250f, RibbonFont = 28f, PanelW = 342f, HeartD = 134f;
        const float MsgW = 320f, MsgH = 30f, MsgFont = 18f;
        const float ReviveW = 290f, ReviveH = 78f, SkipW = 290f, SkipH = 66f, RestartW = 200f, RestartH = 60f;
        const float CloseD = 48f, CloseX = 145f, BadgeD = 30f;
        const float ToastW = 326f, ToastH = 40f, ToastIn = 0.15f, ToastHold = 1.4f, ToastOut = 0.3f;
        const float TearLoop = 2.2f, TearSlide = 16f, TearX = -34f, TearY = -8f;

        // vertical layout, design px from the safe-area top (ApplyLayout). No ad: Failed.html on 844, moved up on
        // shorter screens. With the MREC (top 412, or 362 compact): everything ends above its frame.
        const float DesignH = 844f, DesignBottom = 770f; // RESTART's block + some air
        const float RowTop = 336f, CRowTop = 286f;       // how far the ad moves with the layout (MrecFit mirrors it)

        static readonly Color TearColor = Theme.Hex("#7CC4F2");

        enum Pending { None, Revive, Skip, Bonus }

        RectTransform safe, card, ribbon, panel, heartRt, tear, msgRt, closeRt, reviveBox, reviveRt, skipRt, restartRt, toast;
        Image tearImg;
        CanvasGroup cardGroup, msgGroup, toastGroup;
        CanvasGroup reviveGroup, skipGroup, rowGroup;
        Coroutine run;
        IconLabel reviveLabel, skipLabel;
        Image skipEdge;
        VerticalGradient skipFill;
        Text skipBadgeText;
        bool used;                // this loss was already revived
        Pending pending;          // a video request is running (all reward buttons wait)
        int request;              // bumped on every show / request, so a late ad result can't touch a newer state
        float showT0, toastT0 = -100f;
        bool adRoom;              // the MREC has a place on this show
        float screenH;            // safe-area height, canvas units
        MrecSlot mrec;            // 300x250 MREC (or its shimmer) under the buttons, once the content has risen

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

            card = Ui.New(safe, "Body");
            Ui.Fill(card);
            cardGroup = card.gameObject.AddComponent<CanvasGroup>();

            // 1. panel, ribbon over its top edge
            panel = Ui.New(card, "Panel");
            ReskinKit.Panel(panel, 30f);
            ribbon = ReskinKit.Ribbon(card, BarW, Theme.BlueTop, Theme.BlueBottom, Theme.BlueEdge, "OUT OF LIVES", RibbonFont);

            // 2. broken heart with its sliding tear
            heartRt = Ui.New(card, "Heart");
            Ui.PlaceD(heartRt, Ui.TC, Ui.C, Vector2.zero, new Vector2(HeartD, HeartD));
            ReskinKit.Icon(heartRt, "heart_break", HeartD);
            tearImg = Ui.Img(heartRt, "Tear", WinArt.Tear, TearColor);
            tearImg.raycastTarget = false;
            tear = tearImg.rectTransform;
            Ui.PlaceD(tear, Ui.C, Ui.C, new Vector2(TearX, TearY), new Vector2(11f, 15f));

            // 3. message
            var msg = Ui.Label(card, "Get one more life and keep going!", MsgFont, Theme.BodyText, Weight.Bold);
            msgRt = msg.rectTransform;
            Ui.PlaceD(msgRt, Ui.TC, Ui.C, Vector2.zero, new Vector2(MsgW, MsgH));
            msgGroup = msg.gameObject.AddComponent<CanvasGroup>();

            // 4. revive (pulses inside its box; the button in it is scaled by the layout)
            reviveBox = Ui.New(card, "ReviveBox");
            Ui.PlaceD(reviveBox, Ui.TC, Ui.C, Vector2.zero, new Vector2(ReviveW, ReviveH));
            RectTransform inside;
            reviveRt = ReskinKit.Button3D(reviveBox, "Btn_Revive", Theme.GreenTop, Theme.GreenBottom, Theme.GreenEdge, 26f,
                                          26f, 23f, WatchAd, out inside);
            Ui.PlaceD(reviveRt, Ui.C, Vector2.zero, new Vector2(ReviveW, ReviveH));
            reviveLabel = new IconLabel(inside, "video", 30f, WatchText, 32f);
            ReskinKit.AddShine(reviveRt, ButtonsT0 + ButtonsTime); // first sweep once visible
            reviveGroup = reviveBox.gameObject.AddComponent<CanvasGroup>();

            // 5. Skip
            BuildSkip(card);

            // 6. Restart under the panel and the Close (Home) button on its corner
            var rowBox = Ui.New(card, "Row");
            Ui.Fill(rowBox);
            rowGroup = rowBox.gameObject.AddComponent<CanvasGroup>();
            restartRt = ReskinKit.Button3D(rowBox, "Btn_Restart", Theme.OrangeTop, Theme.OrangeBottom, Theme.OrangeEdge, 22f,
                                           17f, 18f, () =>
            {
                GameApp.I.Close("PopupLose");
                var game = GameApp.I.Get<ScreenGame>();
                if (game != null) game.Restart();
            }, out inside);
            Ui.PlaceD(restartRt, Ui.TC, Ui.C, Vector2.zero, new Vector2(RestartW, RestartH));
            new IconLabel(inside, "restart", 24f, "RESTART", 24f);
            closeRt = ReskinKit.Button3D(rowBox, "Btn_Home", Theme.RedTop, Theme.RedBottom, Theme.RedEdge, CloseD * 0.5f,
                                         2f, 14f, () => GameApp.I.Show("ScreenHome"), out inside);
            Ui.PlaceD(closeRt, Ui.TC, Ui.C, Vector2.zero, new Vector2(CloseD, CloseD));
            ReskinKit.Icon(inside, "close", 24f);

            // MREC frame under the buttons, in the safe rect (not the body: the ad is a native view and never rises);
            // placed per show (OnShow), shown once the body has risen
            mrec = MrecSlot.Create(safe, MrecKind.Lose, "PopupLose", PlanMrec, t => ApplyLayout(t, false));

            BuildToast();
        }

        // ------------------------------------------------------------------ build parts

        /// <summary>
        /// Skip: one 3D button restyled per state (RefreshSkip). Skips left: purple, red badge with the number. None
        /// left: yellow "+2 SKIPS" with an AD badge.
        /// </summary>
        void BuildSkip(RectTransform parent)
        {
            RectTransform inside;
            skipRt = ReskinKit.Button3D(parent, "Btn_Skip", Theme.PurpleTop, Theme.PurpleBottom, Theme.PurpleEdge, 22f,
                                        26f, 20f, OnSkipTap, out inside);
            Ui.PlaceD(skipRt, Ui.TC, Ui.C, Vector2.zero, new Vector2(SkipW, SkipH));
            skipEdge = skipRt.Find("Press/InnerEdge").GetComponent<Image>();
            skipFill = skipRt.Find("Press/Fill").GetComponent<VerticalGradient>();
            skipLabel = new IconLabel(inside, "skip_white", 26f, SkipText, 26f);

            var badge = ReskinKit.Box(inside, "Badge", Theme.Navy, BadgeD * 0.5f);
            Ui.PlaceD(badge.rectTransform, Ui.C, Vector2.zero, new Vector2(BadgeD, BadgeD));
            var red = ReskinKit.Box(badge.rectTransform, "Fill", Theme.GameArrows[0], BadgeD * 0.5f - 2f);
            ReskinKit.Inset(red.rectTransform, 2f, 2f, 2f, 2f);
            skipBadgeText = ReskinKit.Title(badge.rectTransform, "", 16f, Theme.OnColor, 1.5f, 2f);
            Ui.Fill(skipBadgeText.rectTransform);
            skipLabel.SetTail(badge.rectTransform, BadgeD);

            ReskinKit.AddShine(skipRt, ButtonsT0 + ButtonsTime + 1.3f); // out of step with the revive's sweep
            skipGroup = skipRt.gameObject.AddComponent<CanvasGroup>();
        }

        /// <summary>Navy pill over the message line (covers nothing tappable), fades in, holds, fades out.</summary>
        void BuildToast()
        {
            var pill = ReskinKit.Box(card, "Toast", Theme.Navy, ToastH * 0.5f);
            toast = pill.rectTransform;
            Ui.PlaceD(toast, Ui.TC, Ui.C, Vector2.zero, new Vector2(ToastW, ToastH));
            Ui.Fill(Ui.Label(toast, ToastText, 16f, Theme.OnColor, Weight.Bold).rectTransform);
            toastGroup = pill.gameObject.AddComponent<CanvasGroup>();
            toastGroup.blocksRaycasts = false;
            toastGroup.alpha = 0f;
        }

        // ------------------------------------------------------------------ show / hide / layout

        public override void OnShow()
        {
            MusicPlayer.Duck(MusicPlayer.LoseDuck);
            Sfx.Play(Sfx.Id.Lose);
            Ads.Banner(false, "PopupLose"); // back in OnHide (every route)
            Ui.FitSafeArea(safe);
            Canvas.ForceUpdateCanvases();
            screenH = safe.rect.height;
            // does the MREC get a place this time? (the same checks as MrecSlot.Plan) -> the smaller layout above it
            var adState = Ads.GetMrecState(MrecKind.Lose);
            adRoom = adState != MrecState.Off && adState != MrecState.Failed && PlanMrec().Fits;
            ApplyLayout(mrec.Plan());
            request++;
            used = false; // a new loss: the ad may revive once
            pending = Pending.None;
            var lost = GameApp.I.Get<ScreenGame>();
            AnalyticsService.LevelFail(GameApp.I.CurrentLevel, Campaign.TypeKey(GameApp.I.CurrentLevel),
                                       lost != null && lost.Board != null ? lost.Board.Remaining : -1);
            AnalyticsService.ReviveAdOffered(GameApp.I.CurrentLevel); // the Watch ad button is on this screen
            Save.SkipsChanged -= RefreshSkip; // never twice
            Save.SkipsChanged += RefreshSkip;
            RefreshSkip();
            RefreshLabels();
            toastT0 = -100f;
            showT0 = Time.unscaledTime;
            Apply(0f);
            if (run != null) GameApp.I.StopCoroutine(run);
            run = GameApp.I.StartCoroutine(Run());
        }

        public override void OnHide()
        {
            MusicPlayer.Duck(1f);
            mrec.End(); // Restart / Close / Back / revive / skip all close the screen here
            Save.SkipsChanged -= RefreshSkip;
            request++;
            pending = Pending.None;
            if (run != null) GameApp.I.StopCoroutine(run);
            run = null;
            Apply(CardTime + ButtonsT0 + ButtonsTime); // leave it at rest
            reviveBox.localScale = Vector3.one;
            toastGroup.alpha = 0f;
            var game = GameApp.I.Get<ScreenGame>();
            if (game != null) game.RestoreBanner("PopupLose");
            else Ads.Banner(true, "PopupLose");
        }

        /// <summary>
        /// Without an ad: the design, moved up on shorter screens (t is 0). With one: the smaller layout at compact
        /// amount t (0 = ad top 412, 1 = 362).
        /// </summary>
        void ApplyLayout(float t, bool log = true)
        {
            float ribbonY, ribbonS, panelTop, panelBottom, heartY, heartS, msgY, reviveTop, reviveS, skipTop, skipS,
                  restartTop, restartS, closeY;
            if (adRoom)
            {
                ribbonY = Mathf.Lerp(36f, 30f, t);
                ribbonS = Mathf.Lerp(0.85f, 0.75f, t);
                heartY = Mathf.Lerp(106f, 88f, t);
                heartS = Mathf.Lerp(0.6f, 0.45f, t);
                msgY = Mathf.Lerp(164f, 131f, t);
                reviveTop = Mathf.Lerp(184f, 146f, t);
                reviveS = Mathf.Lerp(0.8f, 0.7f, t);
                skipTop = Mathf.Lerp(258f, 210f, t);
                skipS = Mathf.Lerp(0.76f, 0.67f, t);
                panelTop = ribbonY + 1f;
                panelBottom = Mathf.Lerp(327f, 273f, t); // 10 px inside the border under SKIP
                restartTop = Mathf.Lerp(339f, 285f, t);
                restartS = Mathf.Lerp(0.77f, 0.73f, t);
                closeY = ribbonY + 9f;
            }
            else
            {
                float h = screenH > 0f ? screenH / Theme.K : DesignH;
                // centred on taller screens; on shorter ones up far enough that RESTART stays on screen
                float d = Mathf.Min((h - DesignH) * 0.5f, h - DesignBottom);
                ribbonY = 199f + d;
                panelTop = 200f + d;
                panelBottom = 650f + d;
                heartY = 323f + d;
                msgY = 430f + d;
                reviveTop = 466f + d;
                skipTop = 560f + d;
                restartTop = 690f + d;
                closeY = 208f + d;
                ribbonS = heartS = reviveS = skipS = restartS = 1f;
            }

            Place(ribbon, 0f, ribbonY, ribbonS);
            Ui.PlaceD(panel, Ui.TC, new Vector2(0f, -panelTop), new Vector2(PanelW, panelBottom - panelTop));
            Place(heartRt, 0f, heartY, heartS);
            Place(msgRt, 0f, msgY, 1f);
            Place(toast, 0f, msgY, 1f);
            Place(reviveBox, 0f, reviveTop + ReviveH * reviveS * 0.5f, 1f); // the box pulses; its button is scaled
            reviveRt.localScale = new Vector3(reviveS, reviveS, 1f);
            Place(skipRt, 0f, skipTop + SkipH * skipS * 0.5f, skipS);
            Place(restartRt, 0f, restartTop + RestartH * restartS * 0.5f, restartS);
            Place(closeRt, CloseX, closeY, ribbonS);
            if (log)
                Debug.Log("[ArrowPuzzle] PopupLose layout" + (adRoom ? " with MREC, t " + t.ToString("0.##") : "") + ": bottom " +
                          (restartTop + RestartH * restartS + ReskinKit.ButtonBase).ToString("0"));
        }

        /// <summary>Centre at (xD, yD) from the safe-area top centre, scaled.</summary>
        static void Place(RectTransform rt, float xD, float yD, float scale)
        {
            rt.anchoredPosition = new Vector2(Theme.D(xD), -Theme.D(yD));
            rt.localScale = new Vector3(scale, scale, 1f);
        }

        /// <summary>
        /// Where the MREC goes on this phone: its top at MrecFit.LoseAdTopD (412), moving up with the button row as the
        /// layout compacts (by 50), at the smallest compact amount that keeps the whole frame on screen.
        /// </summary>
        MrecFit.Result PlanMrec()
        {
            return MrecFit.UnderRow(Ads.MrecAvailableDesign, Ads.ScreenWidthDp, MrecFit.LoseAdTopD, MrecFit.LoseAdTopD - (RowTop - CRowTop));
        }

        /// <summary>Closing with back would leave the board without lives, so back goes Home.</summary>
        public override bool OnBack()
        {
            if (pending != Pending.None) return true; // the video request decides first
            GameApp.I.Show("ScreenHome");
            return true;
        }

        // ------------------------------------------------------------------ per frame

        IEnumerator Run()
        {
            while (true) // keeps pulsing while the screen is open
            {
                Apply(Time.unscaledTime - showT0);
                yield return null;
            }
        }

        void Apply(float t)
        {
            float k = EaseOutCubic(Mathf.Clamp01(t / CardTime));
            card.anchoredPosition = new Vector2(0f, -Theme.D(RiseFrom) * (1f - k));
            cardGroup.alpha = k;
            if (t >= CardTime) mrec.Begin(); // risen into place; once per show

            msgGroup.alpha = Mathf.Clamp01((t - MsgT0) / MsgTime);

            float b = Mathf.Clamp01((t - ButtonsT0) / ButtonsTime);
            bool ready = b >= 1f && pending == Pending.None; // only tappable once visible, locked while a video runs
            SetGroup(reviveGroup, b * (pending == Pending.Revive ? WaitAlpha : 1f), ready && !used);
            SetGroup(skipGroup, b * (pending == Pending.Skip || pending == Pending.Bonus ? WaitAlpha : 1f), ready);
            SetGroup(rowGroup, b, ready);

            float visibleFor = t - (ButtonsT0 + ButtonsTime);
            float pulse = visibleFor > 0f && !used ? 1f + PulseAmp * Mathf.Sin(visibleFor * PulseSpeed) : 1f;
            reviveBox.localScale = new Vector3(pulse, pulse, 1f);

            // the tear slides down a little and fades, over and over
            float u = Mathf.Repeat(t, TearLoop) / TearLoop;
            tear.anchoredPosition = new Vector2(Theme.D(TearX), Theme.D(TearY - TearSlide * u));
            tearImg.color = WithAlpha(TearColor, Mathf.Sin(Mathf.PI * u));

            // toast: in, hold, out
            float a = Time.unscaledTime - toastT0;
            toastGroup.alpha = a < 0f ? 0f : a < ToastIn ? a / ToastIn : a < ToastIn + ToastHold ? 1f
                             : Mathf.Clamp01(1f - (a - ToastIn - ToastHold) / ToastOut);
        }

        static void SetGroup(CanvasGroup g, float alpha, bool on)
        {
            g.alpha = alpha;
            g.interactable = g.blocksRaycasts = on;
        }

        void ShowToast()
        {
            toastT0 = Time.unscaledTime;
        }

        // ------------------------------------------------------------------ Skip states

        /// <summary>Restyles Skip for SkipsLeft (purple with the number / yellow with AD). Also on Save.SkipsChanged.</summary>
        void RefreshSkip()
        {
            int left = Save.SkipsLeft;
            bool any = left > 0;
            skipFill.top = any ? Theme.PurpleTop : Theme.YellowTop;
            skipFill.bottom = any ? Theme.PurpleBottom : Theme.YellowBottom;
            skipFill.GetComponent<Image>().SetVerticesDirty();
            skipEdge.color = any ? Theme.PurpleEdge : Theme.YellowEdge;
            skipBadgeText.text = any ? left.ToString() : "AD";
            RefreshLabels();
        }

        void RefreshLabels()
        {
            reviveLabel.Set(pending == Pending.Revive ? WaitText : WatchText);
            skipLabel.Set(pending == Pending.Skip || pending == Pending.Bonus ? WaitText : Save.SkipsLeft > 0 ? SkipText : BonusText);
        }

        void SetPending(Pending p)
        {
            pending = p;
            RefreshLabels();
        }

        // ------------------------------------------------------------------ rewarded: revive

        void WatchAd()
        {
            if (pending != Pending.None || used) return;
            if (Ads.IsRewardedBusy) { ShowToast(); return; } // ShowRewarded would ignore the call: never wait for it
            int id = ++request;
            SetPending(Pending.Revive);
            Ads.ShowRewarded(() => OnRevive(id), () => OnFailed(id));
        }

        /// <summary>Reward earned: revive this loss once (the same +1 life as before) and close.</summary>
        void OnRevive(int id)
        {
            if (id != request || used || !GameApp.I.IsOpen<PopupLose>()) return;
            used = true;
            AnalyticsService.ReviveAdDone(GameApp.I.CurrentLevel);
            SetPending(Pending.None);
            GameApp.I.Close("PopupLose");
            var game = GameApp.I.Get<ScreenGame>();
            if (game != null) game.Board.ReviveLife(); // ReviveLife resets the collapse and scales the arrows in
        }

        // ------------------------------------------------------------------ rewarded: skip / bonus skips

        /// <summary>Skips left: a rewarded ad skips the level. None left: a rewarded ad adds SkipBonus skips for today.</summary>
        void OnSkipTap()
        {
            if (pending != Pending.None) return;
            if (Ads.IsRewardedBusy) { ShowToast(); return; }
            int id = ++request;
            if (Save.SkipsLeft > 0)
            {
                SetPending(Pending.Skip);
                Ads.ShowRewarded(() => OnSkipReward(id), () => OnFailed(id));
            }
            else
            {
                SetPending(Pending.Bonus);
                Ads.ShowRewarded(() => OnBonusReward(id), () => OnFailed(id));
            }
        }

        /// <summary>
        /// Ad completed: one skip is used, the level counts as passed (Save.SkipLevel: 1 star only if it had none, next
        /// level unlocked; no coins, no best time, no win popup) and the next level starts right away, no interstitial.
        /// </summary>
        void OnSkipReward(int id)
        {
            if (id != request || !GameApp.I.IsOpen<PopupLose>()) return; // left already: nothing is spent
            if (LongSamplesDev.Active > 0)
            {
                // dev sample: no skip is spent and no real level is passed; just replay the sample
                SetPending(Pending.None);
                GameApp.I.Close("PopupLose");
                var g0 = GameApp.I.Get<ScreenGame>();
                if (g0 != null) g0.Restart();
                return;
            }
            int g = GameApp.I.CurrentLevel;
            if (Save.SkipsLeft <= 0) { SetPending(Pending.None); RefreshSkip(); return; }
            Save.UseSkip();
            Save.SkipLevel(g);
            pending = Pending.None;
            GameApp.I.Close("PopupLose");
            int next = g + 1;
            var game = GameApp.I.Get<ScreenGame>();
            if (Campaign.PastCap(next) && !ScreenGame.DevJump && game != null)
            {
                GameApp.I.Show("ScreenComingSoon"); // the last level of this release skipped
                return;
            }
            if ((!Save.IsUnlocked(next) && !ScreenGame.DevJump) || game == null)
            {
                GameApp.I.Show("ScreenHome"); // locked (or no game screen): Home
                return;
            }
            GameApp.I.CurrentLevel = next;
            game.StartLevel(next); // ScreenGame is already visible, so Show would not reload it
        }

        /// <summary>Ad completed with no skips left: +2 skips for today; the button follows (SkipsChanged).</summary>
        void OnBonusReward(int id)
        {
            if (id != request || !GameApp.I.IsOpen<PopupLose>()) return;
            SetPending(Pending.None);
            Save.AddSkipBonus(SkipBonus); // raises SkipsChanged -> RefreshSkip
        }

        /// <summary>Not ready, failed to show or closed early: nothing is given or spent; a short toast; the screen stays.</summary>
        void OnFailed(int id)
        {
            if (id != request) return;
            SetPending(Pending.None);
            ShowToast();
        }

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
    }
}
