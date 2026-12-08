using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace ArrowPuzzle
{
    /// <summary>
    /// Game, reskin "game style" (ReskinDesign/Game.html): Pause, the red LEVEL ribbon, the lives pill, the arrows-cleared
    /// bar, the board on a navy-edged panel, and Restart / Hint / Skip above the banner.
    /// </summary>
    public class ScreenGame : AppScreen
    {
        // all numbers are the design's px on a 390 x 844 screen; "Small" = the value on short screens (ApplyBannerLayout)
        const float DesignH = 844f, CompactRange = 220f;
        const float BarY = 90f, BarYSmall = 84f, BarW = 300f, BarH = 28f, BarFillW = 288f;
        // board panel: 12 from the sides; the board / zoom area is inside its border and ring
        const float PanelSide = 12f, PanelTop = 134f, PanelTopSmall = 122f, PanelR = 30f, AreaInX = 12f, AreaInY = 16f;
        // bottom dock: three round buttons with their labels under them (scaled down on short screens)
        const float DockH = 115f, DockSmallScale = 0.8f, BtnD = 84f, BtnX = 36f, BtnStep = 120f;
        const float DockBottom = 53f, DockBottomSmall = 30f, BannerGap = 8f, PanelGap = 22f; // gap: panel block + badges
        const float CardPad = 4f;

        // wrong-move feedback (approved demo values)
        const float FlashStrength = 1.0f;   // peak alpha of the red screen flash
        const float FlashSeconds = 0.8f;
        const float ShakeAmount = 1.0f;     // 1 = 7 x 3 design px
        const float ShakeSeconds = 0.38f;

        // loss: wait for the wrong-move recoil, board collapse, red tint, then the lose popup (s after collapse start)
        const float RecoilWait = 0.65f;
        const float LoseTintT0 = 0.35f, LoseTintT1 = 0.8f, LoseTintAlpha = 0.18f;
        const float LosePopupAt = 1.35f;

        // solve timer (unscaled s): one frame never adds more than this (a resume from background is not play time)
        const float TimerMaxStep = 0.25f;
        const float TimerCapSeconds = 99f * 60f + 59f; // display cap 99:59

        // "+3 hints" toast (design px / s): just above the bottom buttons
        const float ToastW = 150f, ToastH = 40f, ToastRise = 12f;
        const float ToastIn = 0.2f, ToastHold = 1.2f, ToastOut = 0.3f;

        // Skip button
        const float SkipWaitAlpha = 0.55f, SkipNudge = 2f;
        const int SkipBonus = 2;
        const string SkipToast = "Ad not ready, try again";
        // Skip animation (unscaled s), driven from TimerLoop: pulse, icon nudge, press, first-attention bounce
        const float SkipPulsePeriod = 1.4f, SkipPulseScale = 1.06f;
        const float SkipPressScale = 0.94f, SkipPressTime = 0.08f;
        const float SkipAttentionDelay = 1f, SkipAttentionTime = 0.5f, SkipAttentionScale = 1.18f;

        static readonly Vector3[] corners = new Vector3[4];

        public BoardView Board { get; private set; }

        RectTransform skipRt;
        Image skipEdge;
        VerticalGradient skipFill;
        GameObject skipBadge;
        Text skipLabel, skipBadgeText;
        CanvasGroup skipGroup;
        RectTransform skipIconFill; // the icon inside the button (free to nudge)
        float skipAttentionT0 = -100f, skipPressT0 = -100f;
        bool skipWaiting; // a Skip / +2 skips video is loading or playing: taps are ignored
        int skipRequest;  // bumped per request, so a late result can't act on a newer state

        Text levelText, progressText, hintCount;
        RectTransform progressFill;
        int totalArrows;
        GameMode mode = GameMode.Classic;
        readonly Image[] hearts = new Image[BoardView.MaxLives];
        readonly RectTransform[] heartRts = new RectTransform[BoardView.MaxLives];
        readonly Coroutine[] heartFx = new Coroutine[BoardView.MaxLives];
        Sprite heartFull, heartLost;
        RectTransform backdrop, bar, panel, dock, area, card;
        BoardZoom zoom;
        int level; // global level (LevelPath / Campaign)

        // a level past the prebuilt set that is still being generated: a short loading state, then StartLevel again
        int waitLevel;
        RectTransform loadingRt;
        Text loadingText;

        /// <summary>
        /// Dev "jump to level N" (ScreenShapePreview, editor / development builds): this visit ignores the release cap and
        /// the locks, and NEXT keeps going. Cleared when the game screen hides.
        /// </summary>
        public static bool DevJump;
        float toastY = DockBottom + DockH + 18f;      // follows the dock (ApplyBannerLayout)
        float laidOutH = -1f, laidOutBanner = -1f;
        bool bannerLayoutPending; // the banner height changed while a popup had it hidden (RestoreBanner)

        Image flash;
        Coroutine flashFx, shakeFx, popFx, loseFx, toastFx;
        CanvasGroup toast;
        Text toastText;
        Image loseTint;
        int shownLives = -1, shownRemaining = -1;

        // solve timer: starts on the first tap, freezes when the last arrow is sent off
        float solveTime;
        bool timing, timerStarted;
        Coroutine timerFx;

        protected override void Build()
        {
            BuildBackdrop();
            BannerPlaceholder.Create(Root); // buttons, board and flying arrows draw over it
            BuildHeader();
            BuildProgress();
            BuildPanel();

            // the board and the zoom / pan area: inside the panel
            area = Ui.New(Root, "BoardArea");
            Ui.Fill(area);

            // the card is invisible (the panel behind is the board's surface): it only holds the board for zoom
            var cardImg = Ui.Img(area, "BoardCard", null, Color.clear);
            cardImg.raycastTarget = false;
            card = cardImg.rectTransform;
            Ui.PlaceD(card, Ui.C, Vector2.zero, Vector2.zero);

            // transparent image so touches on the board reach BoardZoom on the area (arrows and dots are not raycast targets)
            var boardImg = Ui.Img(card, "Board", null, Color.clear);
            Board = boardImg.gameObject.AddComponent<BoardView>();
            // own canvas: moving arrows only re-batch the board, and header / chip effects don't re-batch the board
            boardImg.gameObject.AddComponent<Canvas>();
            boardImg.gameObject.AddComponent<GraphicRaycaster>();
            Board.RemainingChanged += OnRemaining;
            Board.LivesChanged += OnLives;
            Board.Bumped += OnBumped;
            Board.Won += OnWon;
            Board.Lost += OnLost;
            Board.Tapped += OnTapped;
            zoom = BoardZoom.Attach(area, card, Board); // owns board input: taps, pinch / pan, reset button

            BuildButtons();
            area.SetAsLastSibling(); // exiting arrows fly over the buttons too (nothing clips the board)
            BuildToast();
            BuildFlash();
            BuildLoading();
            Root.gameObject.AddComponent<HomeTicker>().tick = TickLoading;
            BannerDebug.Create(Root, "ScreenGame"); // only when Ads.ShowBannerDebug
        }

        /// <summary>Cover over the whole screen while a generated level is built (blocks taps, Back still works).</summary>
        void BuildLoading()
        {
            var img = Ui.Img(Root, "Loading", null, new Color(Theme.SkyMid.r, Theme.SkyMid.g, Theme.SkyMid.b, 0.96f));
            loadingRt = img.rectTransform;
            Ui.Fill(loadingRt);
            loadingText = ReskinKit.Title(loadingRt, "", 22f, Theme.OnColor, 2f, 3.5f);
            Ui.PlaceD(loadingText.rectTransform, Ui.C, Vector2.zero, new Vector2(320f, 40f));
            loadingRt.gameObject.SetActive(false);
        }

        void ShowLoading(int g)
        {
            waitLevel = g;
            level = g;
            SetTitle("LEVEL " + g);
            loadingRt.gameObject.SetActive(true);
            loadingRt.SetAsLastSibling();
            TickLoading();
        }

        void HideLoading()
        {
            waitLevel = 0;
            if (loadingRt != null) loadingRt.gameObject.SetActive(false);
        }

        void TickLoading()
        {
            if (waitLevel <= 0) return;
            if (Levels.IsReady(waitLevel))
            {
                int g = waitLevel;
                waitLevel = 0;
                StartLevel(g);
                return;
            }
            int dots = (int)(Time.unscaledTime * 3f) % 4;
            loadingText.text = "Building level " + waitLevel + new string('.', dots);
        }

        /// <summary>Navy pill above the buttons ("+3 hints"), hidden until Toast() runs. Never takes taps.</summary>
        void BuildToast()
        {
            var pill = ReskinKit.Box(Root, "Toast", Theme.Navy, ToastH * 0.5f);
            Ui.PlaceD(pill.rectTransform, Ui.BC, new Vector2(0f, toastY), new Vector2(ToastW, ToastH));
            Ui.Fill(ReskinKit.Outline(pill.transform, Theme.HudEdge, ToastH * 0.5f, 2f).rectTransform);
            toastText = Ui.Label(pill.transform, "", 18f, Theme.OnColor, Weight.Bold);
            Ui.Fill(toastText.rectTransform);
            toast = pill.gameObject.AddComponent<CanvasGroup>();
            toast.blocksRaycasts = false;
            toast.interactable = false;
            pill.gameObject.SetActive(false);
        }

        /// <summary>Fades and rises in, holds, fades out (unscaled time).</summary>
        IEnumerator Toast(string text)
        {
            toastText.text = text;
            toast.gameObject.SetActive(true);
            toast.transform.SetAsLastSibling();
            var trt = (RectTransform)toast.transform;
            trt.sizeDelta = new Vector2(Mathf.Max(Theme.D(ToastW), toastText.preferredWidth + Theme.D(32f)), trt.sizeDelta.y); // fits longer texts
            float total = ToastIn + ToastHold + ToastOut;
            float t = 0f;
            while (t < total)
            {
                t += Time.unscaledDeltaTime;
                float a = t < ToastIn ? EaseOutCubic(t / ToastIn)
                        : t < ToastIn + ToastHold ? 1f
                        : 1f - Mathf.Clamp01((t - ToastIn - ToastHold) / ToastOut);
                toast.alpha = a;
                float rise = EaseOutCubic(Mathf.Clamp01(t / ToastIn));
                trt.anchoredPosition = new Vector2(0f, Theme.D(toastY - ToastRise * (1f - rise)));
                yield return null;
            }
            toast.gameObject.SetActive(false);
            toastFx = null;
        }

        /// <summary>
        /// Full-canvas red overlay (outside the safe area too), above this screen and below the popups.
        /// Lives on the canvas, not under Root, so the screen shake does not move it.
        /// </summary>
        void BuildFlash()
        {
            var canvas = GameApp.I.CanvasRoot;
            flash = Ui.Img(canvas, "HitFlash", MakeFlashSprite(), new Color(1f, 1f, 1f, 0f));
            flash.raycastTarget = false;
            Ui.Fill(flash.rectTransform);
            var popups = canvas.Find("Popups");
            if (popups != null) flash.transform.SetSiblingIndex(popups.GetSiblingIndex());
            flash.gameObject.SetActive(false);

            // flat red tint for the board collapse, same layer as the flash
            loseTint = Ui.Img(canvas, "LoseTint", null, new Color(Theme.Error.r, Theme.Error.g, Theme.Error.b, 0f));
            loseTint.raycastTarget = false;
            Ui.Fill(loseTint.rectTransform);
            if (popups != null) loseTint.transform.SetSiblingIndex(popups.GetSiblingIndex());
            loseTint.gameObject.SetActive(false);
        }

        void OnLost()
        {
            if (loseFx != null) GameApp.I.StopCoroutine(loseFx);
            loseFx = GameApp.I.StartCoroutine(LoseSequence());
        }

        /// <summary>Recoil finishes, the board collapses under a short red tint, then the lose popup opens.</summary>
        IEnumerator LoseSequence()
        {
            float w = 0f;
            while (w < RecoilWait) { w += Time.unscaledDeltaTime; yield return null; }

            Board.PlayCollapse(null);
            loseTint.gameObject.SetActive(true);
            float t = 0f;
            bool opened = false;
            while (!opened || t < LoseTintT1)
            {
                t += Time.unscaledDeltaTime;
                float x = Mathf.Clamp01((t - LoseTintT0) / (LoseTintT1 - LoseTintT0));
                var c = loseTint.color;
                c.a = LoseTintAlpha * Mathf.Sin(x * Mathf.PI);
                loseTint.color = c;
                if (!opened && t >= LosePopupAt)
                {
                    opened = true;
                    GameApp.I.Close("PopupPause"); // opened during the collapse: must not stay behind the popup
                    GameApp.I.Open("PopupLose");
                }
                yield return null;
            }
            loseTint.gameObject.SetActive(false);
            loseFx = null;
        }

        /// <summary>
        /// Radial gradient from the centre (farthest-corner ellipse): clear to 34 %, Error at 0.5 alpha at 74 %,
        /// ErrorDeep at 0.92 at 100 %; plus Error at 0.38 fading to 0 over the top and bottom 24 %, drawn over it.
        /// </summary>
        static Sprite MakeFlashSprite()
        {
            const int w = 128, h = 256;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;
            var px = new Color[w * h];
            Color red = Theme.Error, deep = Theme.ErrorDeep;
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float nx = (x + 0.5f) / w * 2f - 1f, ny = (y + 0.5f) / h * 2f - 1f;
                    float r = Mathf.Sqrt(nx * nx + ny * ny) / Mathf.Sqrt(2f);

                    Color rc = red;
                    float ra = 0f;
                    if (r > 0.74f)
                    {
                        float f = Mathf.Clamp01((r - 0.74f) / 0.26f);
                        rc = Color.Lerp(red, deep, f);
                        ra = Mathf.Lerp(0.5f, 0.92f, f);
                    }
                    else if (r > 0.34f) ra = 0.5f * (r - 0.34f) / 0.40f;

                    float v = (y + 0.5f) / h;
                    float edge = Mathf.Min(v, 1f - v);
                    float va = edge < 0.24f ? 0.38f * (1f - edge / 0.24f) : 0f;

                    // vertical layer over the radial one
                    float a = va + ra * (1f - va);
                    Color c = a > 0f ? (red * va + rc * (ra * (1f - va))) / a : red;
                    c.a = a;
                    px[y * w + x] = c;
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        }

        /// <summary>Sky gradient and the faint arrow pattern, past the screen's edges (FitBackdrop).</summary>
        void BuildBackdrop()
        {
            backdrop = Ui.New(Root, "Backdrop");
            var sky = Ui.Img(backdrop, "Sky", ReskinKit.Sky, Color.white);
            sky.raycastTarget = false;
            Ui.Fill(sky.rectTransform);
            ReskinKit.ArrowPattern(backdrop);
        }

        /// <summary>The backdrop covers the whole canvas (Root is the safe area) plus a margin for the screen shake.</summary>
        void FitBackdrop()
        {
            GameApp.I.CanvasRoot.GetWorldCorners(corners);
            Vector2 bl = Root.InverseTransformPoint(corners[0]);
            Vector2 tr = Root.InverseTransformPoint(corners[2]);
            Vector2 margin = Vector2.one * Theme.D(12f);
            backdrop.anchorMin = backdrop.anchorMax = backdrop.pivot = Vector2.zero;
            backdrop.anchoredPosition = bl - (Vector2)Root.rect.min - margin;
            backdrop.sizeDelta = tr - bl + margin * 2f;
        }

        /// <summary>Places rt like the design's HTML: left / top / width / height from the parent's top-left (centre pivot).</summary>
        static void At(RectTransform rt, float x, float y, float w, float h)
        {
            Ui.PlaceD(rt, Ui.TL, Ui.C, new Vector2(x + w * 0.5f, -(y + h * 0.5f)), new Vector2(w, h));
        }

        /// <summary>Orange Pause left, the red LEVEL ribbon in the middle, the 3 lives in a HUD pill right.</summary>
        void BuildHeader()
        {
            RectTransform content;
            var pause = ReskinKit.Button3D(Root, "Pause", Theme.OrangeTop, Theme.OrangeBottom, Theme.OrangeEdge, 27f, 5f, 16f,
                                           () => GameApp.I.Open("PopupPause"), out content);
            At(pause, 16f, 18f, 54f, 54f);
            ReskinKit.Icon(content, "pause", 28f);

            var ribbon = Ui.New(Root, "Ribbon");
            At(ribbon, 120f, 16f, 150f, 58f);
            Tail(ribbon, -80f, false);
            Tail(ribbon, 80f, true);
            var block = ReskinKit.Box(ribbon, "Block", Theme.Navy, 12f);
            Ui.PlaceD(block.rectTransform, Ui.C, new Vector2(0f, -5f), new Vector2(150f, 58f));
            var face = ReskinKit.Box(ribbon, "Bar", Theme.Navy, 12f);
            Ui.Fill(face.rectTransform);
            ReskinKit.Inset(ReskinKit.Box(face.transform, "Edge", Theme.RedEdge, 9f).rectTransform, 3f, 3f, 3f, 3f);
            var red = ReskinKit.Gradient(ReskinKit.Box(face.transform, "Fill", Color.white, 9f), Theme.RedTop, Theme.RedBottom);
            ReskinKit.Inset(red.rectTransform, 3f, 3f, 3f, 9f);
            levelText = ReskinKit.Title(ribbon, "", 26f, Theme.OnColor, 2.5f, 4f);
            Ui.PlaceD(levelText.rectTransform, Ui.C, new Vector2(0f, 2f), new Vector2(150f, 36f));

            var pill = ReskinKit.Box(Root, "Lives", Theme.HudFill, 22f);
            At(pill.rectTransform, 276f, 22f, 98f, 44f);
            Ui.Fill(ReskinKit.Outline(pill.transform, Theme.HudEdge, 22f, 2f).rectTransform);
            for (int i = 0; i < hearts.Length; i++)
            {
                var h = ReskinKit.Icon(pill.transform, "heart", 25f);
                h.rectTransform.anchoredPosition = new Vector2(Theme.D((i - 1) * 27f), 0f);
                hearts[i] = h;
                heartRts[i] = h.rectTransform;
            }
            heartFull = hearts[0].sprite;
            heartLost = Resources.Load<Sprite>("Icons/Phosphor/ph_heart_lost");
        }

        /// <summary>One notched end of the ribbon, x from the ribbon's centre.</summary>
        static void Tail(RectTransform parent, float x, bool right)
        {
            const int w = 150, h = 156; // 50 x 52 at 3 px per design px
            var sprite = ReskinKit.Bake(w, h, (px, py) =>
            {
                float fromOuter = right ? w - px : px;
                float notch = 0.22f * w * (1f - Mathf.Abs(py - h * 0.5f) / (h * 0.5f));
                bool border = px < 9f || px > w - 9f || py < 9f || py > h - 9f;
                Color c = border ? Theme.Navy : Theme.RedEdge;
                c.a = Mathf.Clamp01(fromOuter - notch + 0.5f);
                return c;
            });
            var img = Ui.Img(parent, "Tail", sprite, Color.white);
            img.raycastTarget = false;
            Ui.PlaceD(img.rectTransform, Ui.C, new Vector2(x, -11f), new Vector2(50f, 52f));
        }

        void SetTitle(string text)
        {
            levelText.text = text;
            float k = Mathf.Min(1f, Theme.D(138f) / Mathf.Max(1f, levelText.preferredWidth));
            levelText.rectTransform.localScale = new Vector3(k, k, 1f);
        }

        /// <summary>"3 / 24 arrows": a green fill over a navy track.</summary>
        void BuildProgress()
        {
            bar = ReskinKit.Box(Root, "Progress", Theme.HudFill, BarH * 0.5f).rectTransform; // see-through track
            Ui.Fill(ReskinKit.Outline(bar, Theme.Navy, BarH * 0.5f, 3f).rectTransform);
            var fill = ReskinKit.Gradient(ReskinKit.Box(bar, "Fill", Color.white, 8f), Theme.GreenTop, Theme.GreenBottom);
            progressFill = fill.rectTransform;
            progressText = ReskinKit.Title(bar, "", 16f, Theme.OnColor, 1.8f, 3.3f);
            Ui.PlaceD(progressText.rectTransform, Ui.C, Vector2.zero, new Vector2(BarW, 22f));
        }

        void SetProgress(int cleared)
        {
            progressText.text = cleared + " / " + totalArrows + " arrows";
            float w = totalArrows > 0 ? BarFillW * cleared / totalArrows : 0f;
            progressFill.gameObject.SetActive(w > 0f);
            Ui.PlaceD(progressFill, Ui.TL, new Vector2(6f, -6f), new Vector2(Mathf.Max(16f, w), 16f));
        }

        /// <summary>
        /// The board's surface: navy border and block, a ring and the fill. Default theme: the design's near-white; the
        /// other themes show their own background there, so their arrow colours keep their contrast.
        /// </summary>
        void BuildPanel()
        {
            panel = Ui.New(Root, "Panel");
            Ui.Fill(panel);
            var t = Theme.Current;
            bool stock = t == null || t.Id == Themes.Default;
            Color top = stock ? Theme.BoardFill : t.BgTop, bottom = stock ? Theme.BoardFill : t.BgBottom;
            Color ring = stock ? Theme.BoardRing : Color.Lerp(t.BgBottom, t.Ink, 0.12f);
            var block = ReskinKit.Box(panel, "Block", Theme.Navy, PanelR);
            ReskinKit.Inset(block.rectTransform, 0f, 8f, 0f, -8f);
            Ui.Fill(ReskinKit.Box(panel, "Border", Theme.Navy, PanelR).rectTransform);
            ReskinKit.Inset(ReskinKit.Box(panel, "Ring", ring, PanelR - 4f).rectTransform, 4f, 4f, 4f, 4f);
            var fill = ReskinKit.Gradient(ReskinKit.Box(panel, "Fill", Color.white, PanelR - 10f), top, bottom);
            ReskinKit.Inset(fill.rectTransform, 10f, 10f, 10f, 10f);
        }

        // ------------------------------------------------------------------ Skip level (rewarded, daily limit)

        /// <summary>
        /// Purple with the skips left in a red badge; orange "+2 skips" (no badge) when none are left. Dimmed while its
        /// video loads / plays. Also on Save.SkipsChanged.
        /// </summary>
        void RefreshSkip()
        {
            if (skipRt == null) return;
            int left = Save.SkipsLeft;
            bool any = left > 0;
            skipFill.top = any ? Theme.PurpleTop : Theme.OrangeTop;
            skipFill.bottom = any ? Theme.PurpleBottom : Theme.OrangeBottom;
            skipFill.GetComponent<Image>().SetVerticesDirty();
            skipEdge.color = any ? Theme.PurpleEdge : Theme.OrangeEdge;
            skipLabel.text = skipWaiting ? "..." : any ? "Skip" : "+" + SkipBonus + " skips";
            skipBadge.SetActive(any && !skipWaiting);
            skipBadgeText.text = left.ToString();
            skipGroup.alpha = skipWaiting ? SkipWaitAlpha : 1f;
        }

        /// <summary>
        /// Skips left: one rewarded ad skips this level (Save.UseSkip + Save.SkipLevel: 1 star only if it had none, the
        /// next level unlocked; no win popup, no bonus spin, no coins, no best time) and the next level starts at once,
        /// with no interstitial (after level 150: Home). None left: one rewarded ad adds SkipBonus skips for today.
        /// Ignored while an arrow is moving, the board is finished / locked, or a video is loading.
        /// </summary>
        void OnSkipTap()
        {
            skipPressT0 = Time.unscaledTime; // press feel on every tap (ApplySkipAnim)
            if (skipWaiting || Board.AnyMoving || Board.Locked) return;
            if (LongSamplesDev.Active > 0) { ShowToast("No skip in samples"); return; } // never touches real progress
            if (Ads.IsRewardedBusy) { ShowToast(SkipToast); return; } // ShowRewarded would ignore it: never wait for it
            int id = ++skipRequest;
            int g = level;
            bool bonus = Save.SkipsLeft <= 0;
            skipWaiting = true;
            RefreshSkip();
            if (bonus) Ads.ShowRewarded(() => OnSkipBonusReward(id), () => OnSkipFailed(id));
            else Ads.ShowRewarded(() => OnSkipReward(id, g), () => OnSkipFailed(id));
        }

        void OnSkipReward(int id, int g)
        {
            if (id != skipRequest) return;
            skipWaiting = false;
            // still this level, on this screen, with nothing finished meanwhile: otherwise nothing is spent
            if (g != level || !Root.gameObject.activeInHierarchy || Board.Locked || Save.SkipsLeft <= 0) { RefreshSkip(); return; }
            Save.UseSkip();   // raises SkipsChanged -> RefreshSkip
            Save.SkipLevel(g);
            int next = g + 1;
            if (Campaign.PastCap(next) && !DevJump)
            {
                GameApp.I.Show("ScreenComingSoon"); // the last level of this release skipped
                return;
            }
            if (!Save.IsUnlocked(next) && !DevJump)
            {
                GameApp.I.Show("ScreenHome");
                return;
            }
            StartLevel(next); // straight to the next level: no popup, no interstitial
        }

        void OnSkipBonusReward(int id)
        {
            if (id != skipRequest) return;
            skipWaiting = false;
            Save.AddSkipBonus(SkipBonus); // raises SkipsChanged -> RefreshSkip
            RefreshSkip();
        }

        /// <summary>Not ready, failed to show or closed early: nothing is spent; the short toast.</summary>
        void OnSkipFailed(int id)
        {
            if (id != skipRequest) return;
            skipWaiting = false;
            RefreshSkip();
            ShowToast(SkipToast);
        }

        /// <summary>
        /// Every frame from TimerLoop (unscaled): the first-attention bounce 1 s after the level starts (1 -> 1.18 -> 1
        /// over 0.5 s), then the soft pulse (1 -> 1.06 -> 1 every 1.4 s, ease in-out) with the play icon nudging 2 px
        /// right and back, and the press dip (0.94 for 0.08 s, then back). All stop (at rest)
        /// while the video loads, an arrow is moving, or the board is finished / locked; the press dip still shows.
        /// </summary>
        void ApplySkipAnim()
        {
            if (skipRt == null || Board == null) return;
            float now = Time.unscaledTime;
            bool stopped = skipWaiting || Board.AnyMoving || Board.Locked;
            float s = 1f, p = 0f;
            if (!stopped)
            {
                float a = (now - skipAttentionT0) / SkipAttentionTime;
                float pulseFrom = skipAttentionT0 + SkipAttentionTime;
                if (a >= 0f && a < 1f) s = 1f + (SkipAttentionScale - 1f) * Mathf.Sin(Mathf.PI * a);
                else if (now >= pulseFrom)
                {
                    float ph = Mathf.Repeat(now - pulseFrom, SkipPulsePeriod) / SkipPulsePeriod;
                    p = 0.5f - 0.5f * Mathf.Cos(2f * Mathf.PI * ph); // 0 -> 1 -> 0, ease in-out
                    s = 1f + (SkipPulseScale - 1f) * p;
                }
            }
            float pr = (now - skipPressT0) / SkipPressTime; // 0..1 down, 1..2 back
            if (pr >= 0f && pr < 2f) s *= Mathf.Lerp(1f, SkipPressScale, pr < 1f ? pr : 2f - pr);
            skipRt.localScale = new Vector3(s, s, 1f);
            if (skipIconFill != null) skipIconFill.anchoredPosition = new Vector2(Theme.D(SkipNudge * p), 0f);
        }

        /// <summary>Back at rest (leaving the screen).</summary>
        void ResetSkipAnim()
        {
            if (skipRt == null) return;
            skipRt.localScale = Vector3.one;
            if (skipIconFill != null) skipIconFill.anchoredPosition = Vector2.zero;
            skipAttentionT0 = skipPressT0 = -100f;
        }

        void ShowToast(string text)
        {
            if (!Root.gameObject.activeInHierarchy) return;
            if (toastFx != null) GameApp.I.StopCoroutine(toastFx);
            toastFx = GameApp.I.StartCoroutine(Toast(text));
        }

        /// <summary>Restart (blue), Hint (yellow) and Skip (purple) in one dock above the banner.</summary>
        void BuildButtons()
        {
            dock = Ui.New(Root, "Dock");
            Ui.PlaceD(dock, Ui.BC, new Vector2(0.5f, 0f), new Vector2(0f, DockBottom), new Vector2(390f, DockH));

            RectTransform content;
            Text label;
            DockButton(0, "Restart", "restart", 36f, Theme.BlueTop, Theme.BlueBottom, Theme.BlueEdge, Restart, out content, out label);

            var hint = DockButton(1, "Hint", "bulb", 40f, Theme.YellowTop, Theme.YellowBottom, Theme.YellowEdge, OnHint, out content, out label);
            Badge(hint, out hintCount);

            skipRt = DockButton(2, "Skip", "skip_white", 38f, Theme.PurpleTop, Theme.PurpleBottom, Theme.PurpleEdge, OnSkipTap, out content, out label);
            skipLabel = label;
            skipIconFill = (RectTransform)content.GetChild(0);
            skipEdge = skipRt.Find("Press/InnerEdge").GetComponent<Image>();
            skipFill = skipRt.Find("Press/Fill").GetComponent<VerticalGradient>();
            skipBadge = Badge(skipRt, out skipBadgeText);
            skipGroup = skipRt.gameObject.AddComponent<CanvasGroup>();
        }

        RectTransform DockButton(int slot, string name, string icon, float iconD, Color top, Color bottom, Color edge,
                                 System.Action onClick, out RectTransform content, out Text label)
        {
            float x = BtnX + slot * BtnStep;
            var b = ReskinKit.Button3D(dock, name, top, bottom, edge, BtnD * 0.5f, 8f, 25f, onClick, out content);
            At(b, x, 0f, BtnD, BtnD);
            ReskinKit.Icon(content, icon, iconD);
            label = ReskinKit.Title(dock, name, 19f, Theme.OnColor, 2f, 3.5f);
            At(label.rectTransform, x - 10f, 94f, BtnD + 20f, 21f);
            return b;
        }

        /// <summary>Red count circle over the top right of a dock button.</summary>
        static GameObject Badge(RectTransform button, out Text count)
        {
            var ring = ReskinKit.Box(button, "Badge", Theme.Navy, 16f);
            At(ring.rectTransform, 60f, -8f, 32f, 32f);
            var red = ReskinKit.Gradient(ReskinKit.Box(ring.transform, "Fill", Color.white, 13f), Theme.RedTop, Theme.RedBottom);
            ReskinKit.Inset(red.rectTransform, 3f, 3f, 3f, 3f);
            count = ReskinKit.Title(ring.transform, "", 17f, Theme.OnColor, 1.6f, 3.1f);
            Ui.Fill(count.rectTransform);
            return ring.gameObject;
        }

        // ------------------------------------------------------------------ banner

        /// <summary>
        /// Lays the screen out for its height and the banner: top bar and panel from the top; the buttons (and their
        /// toast) above the banner; the panel and the board area end above them. Short screens close up the gaps and
        /// shrink the buttons. Returns true when something moved.
        /// </summary>
        bool ApplyBannerLayout()
        {
            FitBackdrop(); // follows the safe area
            float banner = Ads.BannerHeightDesign;
            float h = Root.rect.height / Theme.K;
            if (h <= 0f || (Mathf.Abs(h - laidOutH) < 0.5f && Mathf.Abs(banner - laidOutBanner) < 0.5f))
                return false; // the banner keeps its size across refreshes
            laidOutH = h;
            laidOutBanner = banner;

            float small = Mathf.Clamp01((DesignH - (h - banner)) / CompactRange);
            At(bar, (390f - BarW) * 0.5f, Mathf.Lerp(BarY, BarYSmall, small), BarW, BarH);

            float dockY = banner > 0f ? banner + BannerGap : Mathf.Lerp(DockBottom, DockBottomSmall, small);
            float dockScale = Mathf.Lerp(1f, DockSmallScale, small);
            dock.anchoredPosition = new Vector2(0f, Theme.D(dockY));
            dock.localScale = new Vector3(dockScale, dockScale, 1f);
            toastY = dockY + DockH * dockScale + 18f;

            float top = Mathf.Lerp(PanelTop, PanelTopSmall, small);
            float bottom = dockY + DockH * dockScale + PanelGap;
            ReskinKit.Inset(panel, PanelSide, top, PanelSide, bottom);
            ReskinKit.Inset(area, PanelSide + AreaInX, top + AreaInY, PanelSide + AreaInX, bottom + AreaInY);
            return true;
        }

        /// <summary>
        /// The real banner height arrived during a level: move the buttons and shrink the loaded board to the new
        /// area by scaling it (no reload, so the level keeps its state; taps map through the board's own transform).
        /// </summary>
        void OnBannerHeight()
        {
            if (!Ads.IsBannerWanted)
            {
                // a popup hid the banner (win / lose): nothing moves behind it; applied in RestoreBanner
                bannerLayoutPending = true;
                return;
            }
            bannerLayoutPending = false;
            if (!ApplyBannerLayout() || Board.Size.x <= 0f) return;
            FitBoard();
            if (zoom.Zoom > 1.001f) zoom.ResetZoom(true); // back to 1x = fit, within the new pan limits
        }

        /// <summary>
        /// The win / lose popup closed (any route): the banner comes back, and a banner height that arrived while it
        /// was hidden is applied now. Going Home is fine too: Home wants the banner as well.
        /// </summary>
        public void RestoreBanner(string who)
        {
            Ads.Banner(true, who);
            if (bannerLayoutPending) OnBannerHeight();
        }

        /// <summary>Card = board (scaled down if the area got smaller than the size it was loaded for) + padding.</summary>
        void FitBoard()
        {
            Vector2 free = area.rect.size - Vector2.one * Theme.D(CardPad * 2f);
            Vector2 size = Board.Size;
            float s = Mathf.Min(1f, free.x / Mathf.Max(1f, size.x), free.y / Mathf.Max(1f, size.y));
            Board.transform.localScale = new Vector3(s, s, 1f);
            card.sizeDelta = size * s + Vector2.one * Theme.D(CardPad * 2f);
        }

        // ------------------------------------------------------------------ flow

        public override void OnShow()
        {
            Ads.BannerHeightChanged -= OnBannerHeight; // never twice
            Ads.BannerHeightChanged += OnBannerHeight;
            Save.SkipsChanged -= RefreshSkip;
            Save.SkipsChanged += RefreshSkip; // the lose popup's skips / bonus update this pill too
            StartLevel(GameApp.I.CurrentLevel);
        }

        public override void OnHide()
        {
            LongSamplesDev.Stop(); // the dev sample route ends when the game screen goes away
            DevJump = false;
            HideLoading();
            Ads.BannerHeightChanged -= OnBannerHeight;
            Save.SkipsChanged -= RefreshSkip;
            skipRequest++;       // a video still running can't skip a level on a screen that is gone
            skipWaiting = false;
            ResetSkipAnim();     // TimerLoop (which drives it) stops below
            Ads.Banner(false, "ScreenGame"); // ignored when Home asks for it in the same frame
            StopFx();
            if (timerFx != null) GameApp.I.StopCoroutine(timerFx);
            timerFx = null;
            timing = false;
        }

        public override bool OnBack()
        {
            GameApp.I.Open("PopupPause");
            return true;
        }

        /// <summary>Theme rebuild: the flash and the lose tint live on the canvas, outside Root.</summary>
        public override void Teardown()
        {
            if (flash != null) Object.Destroy(flash.gameObject);
            if (loseTint != null) Object.Destroy(loseTint.gameObject);
        }

        /// <summary>
        /// Loads global level n (also for popups: Next / Retry while this screen is already showing). n is kept within
        /// at least 1; past Campaign.ReleaseLevelCap it shows ScreenComingSoon (not for a dev jump). A generated level that
        /// is not built yet shows the loading cover; TickLoading starts it when it is ready.
        /// </summary>
        public void StartLevel(int n)
        {
            Time.timeScale = 1f; // safety: a level never starts frozen
            int g = Mathf.Max(1, n);
            var type = GameMode.Shapes; // kept for GameApp.CurrentMode / ClearedMode (one level type now)
            LevelData data;
            bool sample = LongSamplesDev.Active > 0;
            // TEMPORARY dev route: the first start plays the picked sample; the same n again = Restart; another n
            // (PopupWin's NEXT) = the next sample; past the last sample the route ends and level n plays (no wrap).
            if (sample && !LongSamplesDev.Pending && n != level && !LongSamplesDev.Next())
            {
                LongSamplesDev.Stop();
                sample = false;
            }
            if (sample)
            {
                // g stays a real level so the popups' level checks keep working
                LongSamplesDev.Started();
                // a real, unlocked level whose next one is unlocked too, so PopupWin's NEXT comes back here
                g = Mathf.Max(1, Save.UnlockedGlobal - 1);
                data = LongSamplesDev.Load();
            }
            else
            {
                if (Campaign.PastCap(g) && !DevJump)
                {
                    HideLoading();
                    GameApp.I.Show("ScreenComingSoon");
                    return;
                }
                data = Levels.TryGet(g);
                if (data == null && !Levels.IsReady(g))
                {
                    ShowLoading(g); // generated in the background; TickLoading comes back here
                    return;
                }
            }
            HideLoading();
            if (data == null)
            {
                Debug.LogError("[ArrowPuzzle] No level " + g + " (" + Campaign.TypeKey(g) + ")");
                return;
            }
            if (!sample)
            {
                // the next two levels start building now (no-op for prebuilt ones), so NEXT rarely waits
                for (int k = 1; k <= 2; k++) if (Campaign.IsPlayable(g + k) || DevJump) Levels.Prefetch(g + k);
            }
            mode = type;
            level = g;
            GameApp.I.CurrentMode = mode;
            GameApp.I.CurrentLevel = level;
            SetTitle(sample ? "SAMPLE " + LongSamplesDev.Active : "LEVEL " + level);
            RefreshHints();

            skipWaiting = false;
            RefreshSkip();
            skipAttentionT0 = Time.unscaledTime + SkipAttentionDelay; // one stronger bounce 1 s into every level
            StopFx();
            ResetTimer();
            SoundFx.ResetCombo();
            MusicPlayer.PlayLevel(level);
            Board.ResetCollapse(); // Load also resets; explicit so Restart / StartLevel never keep a collapsed board
            shownLives = -1;      // the Load below sets hearts and progress without animating
            shownRemaining = -1;
            zoom.ResetZoom(false); // every level start / restart is at 1x

            Ads.Banner(true, "ScreenGame"); // every level start (first, Restart, Next): this screen wants it
            bannerLayoutPending = false;
            ApplyBannerLayout(); // buttons and board area above the banner's current height
            if (!sample) AnalyticsService.LevelStart(level, Campaign.TypeKey(level), LevelPath.Difficulty(level));
            CrashReporter.SetKey("level", level.ToString());
            CrashReporter.SetKey("type", sample ? "sample" : Campaign.TypeKey(level));
            MrecSlot.Preload(MrecKind.Bonus); // the MRECs of the popups that can open from here (no-op when loading /
            MrecSlot.Preload(MrecKind.Lose);  // loaded at the same place); Level complete's loads while the wheel spins

            Canvas.ForceUpdateCanvases(); // make sure the area rect is up to date
            Vector2 free = area.rect.size - Vector2.one * Theme.D(CardPad * 2f);
            Board.transform.localScale = Vector3.one; // a level loads at full size for the current area
            Board.Load(data, new Vector2(Mathf.Max(1f, free.x), Mathf.Max(1f, free.y)));

            // card wraps the board (BoardView centres itself on its parent) with 10 padding
            card.sizeDelta = Board.Size + Vector2.one * Theme.D(CardPad * 2f);
        }

        public void Restart()
        {
            StartLevel(level);
        }

        void OnWon()
        {
            timing = false; // normally already frozen at the last tap
            if (LongSamplesDev.Active > 0)
            {
                // dev samples save nothing (no best time, stars, unlock); the popups still run as usual
                GameApp.I.ResultTime = solveTime;
                GameApp.I.ResultPrevBest = 0f;
                GameApp.I.ResultNewBest = false;
                GameApp.I.ResultLives = Board.Lives;
                GameApp.I.UnlockPending = false;
                GameApp.I.ClearedLevel = level;
                GameApp.I.ClearedStars = Mathf.Clamp(Board.Lives, 1, 3);
                GameApp.I.ClearedMode = mode;
                GameApp.I.ClearedPrevStars = 0;
                GameApp.I.ClearedUnlocked = false;
                GameApp.I.Close("PopupPause");
                GameApp.I.BonusMult = 0;
                GameApp.I.SkipInterstitialOnce = false;
                if (!GameApp.I.Open("PopupBonusSpin")) GameApp.I.Open("PopupWin");
                return;
            }
            float prevBest = Save.GetBestTime(level);
            bool newBest = prevBest <= 0f || solveTime < prevBest;
            if (newBest) Save.SetBestTime(level, solveTime);
            GameApp.I.ResultTime = solveTime;
            GameApp.I.ResultPrevBest = prevBest;
            GameApp.I.ResultNewBest = newBest;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            Debug.Log("[ArrowPuzzle] Solve time: " + FormatTime(solveTime) + " (" + solveTime.ToString("F2") + " s, "
                      + (prevBest > 0f ? "best was " + FormatTime(prevBest) + " (" + prevBest.ToString("F2") + " s)" : "no best yet")
                      + (newBest ? " / new best" : "") + ")");
#endif

            GameApp.I.ResultLives = Board.Lives;
            int stars = Mathf.Clamp(Board.Lives, 1, 3);
            int prevStars = Save.Stars(level);                                          // for the map (read only)
            bool unlocks = level == Save.UnlockedGlobal;                                 // what LevelWon will do
            Save.SetStars(level, stars);
            Save.LevelWon(level);
            // hand-off to the map's unlock animation (played only after PopupWin's NEXT)
            GameApp.I.UnlockPending = true;
            GameApp.I.ClearedLevel = level;
            GameApp.I.ClearedStars = stars;
            GameApp.I.ClearedMode = mode;
            GameApp.I.ClearedPrevStars = prevStars;
            GameApp.I.ClearedUnlocked = unlocks;
            GameApp.I.Close("PopupPause"); // opened during the last arrow's exit: must not stay behind the popup
            // Bonus Spin first (it hands over to Level complete, whose Next / Home show the interstitial)
            GameApp.I.BonusMult = 0;
            GameApp.I.SkipInterstitialOnce = false;
            if (!GameApp.I.Open("PopupBonusSpin")) GameApp.I.Open("PopupWin");
        }

        // ------------------------------------------------------------------ solve timer (unscaled time)

        /// <summary>Restart / StartLevel: back to 0, not running (a revive keeps the timer).</summary>
        void ResetTimer()
        {
            solveTime = 0f;
            timing = false;
            timerStarted = false;
            if (timerFx == null) timerFx = GameApp.I.StartCoroutine(TimerLoop());
        }

        /// <summary>Any arrow tap (wrong moves too). left = arrows not yet removed / leaving after it.</summary>
        void OnTapped(int left)
        {
            if (!timerStarted)
            {
                timerStarted = true;
                timing = true;
            }
            if (left <= 0) timing = false; // the last arrow was tapped: freeze before its exit animation
        }

        /// <summary>Counts only while playing: not paused, no lose popup (ads), not in the lose / collapse sequence.</summary>
        bool TimerRuns()
        {
            return timing
                && Board.Lives > 0
                && loseFx == null
                && !GameApp.I.IsOpen<PopupPause>()
                && !GameApp.I.IsOpen<PopupLose>()
                && !Ads.IsFullScreenAdShowing   // ad time is not play time
                && !Ads.JustReturned;           // nor the frame that carries the time away (background / ad)
        }

        IEnumerator TimerLoop()
        {
            while (true)
            {
                if (TimerRuns()) solveTime = Mathf.Min(solveTime + Mathf.Min(Time.unscaledDeltaTime, TimerMaxStep), TimerCapSeconds);
                ApplySkipAnim(); // the Skip button's look (no timer of its own)
                yield return null;
            }
        }

        /// <summary>mm:ss, seconds rounded down, capped at 99:59.</summary>
        public static string FormatTime(float seconds)
        {
            int s = Mathf.Clamp(Mathf.FloorToInt(seconds), 0, 99 * 60 + 59);
            return (s / 60).ToString("00") + ":" + (s % 60).ToString("00");
        }

        /// <summary>
        /// The only way a hint starts. With hints left: show one and take one, but only if a hint was really shown
        /// (none while one is still playing, none without a free arrow). With none left: offer the video popup.
        /// </summary>
        void OnHint()
        {
            if (Save.Hints <= 0)
            {
                GameApp.I.Open("PopupHints");
                return;
            }
            if (Board.ShowHint())
            {
                Save.Hints = Save.Hints - 1;
                AnalyticsService.HintUsed(level);
            }
            RefreshHints();
        }

        /// <summary>Reward from PopupHints: adds n hints, saves, updates the badge and shows "+n hints". Shows no hint.</summary>
        public void GrantHints(int n)
        {
            Save.Hints = Save.Hints + n;
            RefreshHints();
            if (toastFx != null) GameApp.I.StopCoroutine(toastFx);
            toastFx = GameApp.I.StartCoroutine(Toast("+" + n + " hints"));
        }

        void RefreshHints()
        {
            hintCount.text = Save.Hints.ToString();
        }

        void SetHearts(int lives)
        {
            for (int i = 0; i < hearts.Length; i++)
                if (hearts[i] != null) hearts[i].sprite = i < lives ? heartFull : heartLost;
        }

        // ------------------------------------------------------------------ feedback (unscaled time)

        void OnLives(int lives)
        {
            if (lives == shownLives - 1 && lives >= 0 && lives < hearts.Length)
            {
                if (heartFx[lives] != null) GameApp.I.StopCoroutine(heartFx[lives]);
                heartFx[lives] = GameApp.I.StartCoroutine(HeartBreak(lives));
            }
            else SetHearts(lives);
            shownLives = lives;
        }

        /// <summary>The level loaded (first call, no animation) or an arrow left: progress bar, with a pop of its text.</summary>
        void OnRemaining(int n)
        {
            if (shownRemaining < 0) totalArrows = n;
            bool pop = n < shownRemaining;
            shownRemaining = n;
            SetProgress(totalArrows - n);
            if (!pop) return;
            if (popFx != null) GameApp.I.StopCoroutine(popFx);
            popFx = GameApp.I.StartCoroutine(CountPop());
        }

        void OnBumped()
        {
            if (flashFx != null) GameApp.I.StopCoroutine(flashFx);
            flashFx = GameApp.I.StartCoroutine(Flash());
            if (shakeFx != null) GameApp.I.StopCoroutine(shakeFx);
            shakeFx = GameApp.I.StartCoroutine(Shake());
        }

        /// <summary>Stops every running effect and puts things back at rest.</summary>
        void StopFx()
        {
            var app = GameApp.I;
            if (flashFx != null) app.StopCoroutine(flashFx);
            if (shakeFx != null) app.StopCoroutine(shakeFx);
            if (popFx != null) app.StopCoroutine(popFx);
            if (loseFx != null) app.StopCoroutine(loseFx);
            if (toastFx != null) app.StopCoroutine(toastFx);
            flashFx = shakeFx = popFx = loseFx = toastFx = null;
            if (loseTint != null) loseTint.gameObject.SetActive(false);
            if (toast != null) toast.gameObject.SetActive(false);
            for (int i = 0; i < heartFx.Length; i++)
            {
                if (heartFx[i] != null) app.StopCoroutine(heartFx[i]);
                heartFx[i] = null;
                if (heartRts[i] != null) { heartRts[i].localScale = Vector3.one; heartRts[i].localEulerAngles = Vector3.zero; }
            }
            if (flash != null) flash.gameObject.SetActive(false);
            Root.anchoredPosition = Vector2.zero;
            if (progressText != null) progressText.rectTransform.localScale = Vector3.one;
        }

        /// <summary>Rise to the peak in the first 12 % (ease-out), then fall as (1-x)^2.</summary>
        IEnumerator Flash()
        {
            flash.gameObject.SetActive(true);
            float t = 0f;
            while (t < FlashSeconds)
            {
                t += Time.unscaledDeltaTime;
                float x = Mathf.Clamp01(t / FlashSeconds);
                float env;
                if (x < 0.12f) env = EaseOutCubic(x / 0.12f);
                else { float f = 1f - (x - 0.12f) / 0.88f; env = f * f; }
                flash.color = new Color(1f, 1f, 1f, Mathf.Clamp01(env * FlashStrength));
                yield return null;
            }
            flash.gameObject.SetActive(false);
            flashFx = null;
        }

        IEnumerator Shake()
        {
            float t = 0f;
            while (t < ShakeSeconds)
            {
                t += Time.unscaledDeltaTime;
                float u = Mathf.Clamp01(t / ShakeSeconds);
                float m = (1f - u) * (1f - u) * ShakeAmount;
                Root.anchoredPosition = new Vector2(Mathf.Sin(t * 38f) * m * 7f, Mathf.Cos(t * 31f) * m * 3f) * Theme.K;
                yield return null;
            }
            Root.anchoredPosition = Vector2.zero;
            shakeFx = null;
        }

        /// <summary>Lost heart: 1 -> 1.6 (-10 deg) -> 0.85 (+7 deg) -> 1 over 0.43 s, turns grey 0.13 s in.</summary>
        IEnumerator HeartBreak(int i)
        {
            var hrt = heartRts[i];
            float[] keyT = { 0f, 0.35f, 0.7f, 1f };
            float[] keyS = { 1f, 1.6f, 0.85f, 1f };
            float[] keyR = { 0f, 10f, -7f, 0f }; // Unity z: positive = counter-clockwise (CSS -10deg)
            const float dur = 0.43f;
            float t = 0f;
            bool grey = false;
            while (t < dur)
            {
                t += Time.unscaledDeltaTime;
                if (!grey && t >= 0.13f) { hearts[i].sprite = heartLost; grey = true; }
                float x = Mathf.Clamp01(t / dur);
                int k = 0;
                while (k < keyT.Length - 2 && x > keyT[k + 1]) k++;
                float f = Mathf.SmoothStep(0f, 1f, (x - keyT[k]) / (keyT[k + 1] - keyT[k]));
                hrt.localScale = Vector3.one * Mathf.Lerp(keyS[k], keyS[k + 1], f);
                hrt.localEulerAngles = new Vector3(0f, 0f, Mathf.Lerp(keyR[k], keyR[k + 1], f));
                yield return null;
            }
            hearts[i].sprite = heartLost;
            hrt.localScale = Vector3.one;
            hrt.localEulerAngles = Vector3.zero;
            heartFx[i] = null;
        }

        /// <summary>Arrows-cleared text: scale 1 -> 1.35 -> 1 over 0.26 s.</summary>
        IEnumerator CountPop()
        {
            var crt = progressText.rectTransform;
            const float dur = 0.26f;
            float t = 0f;
            while (t < dur)
            {
                t += Time.unscaledDeltaTime;
                crt.localScale = Vector3.one * (1f + 0.35f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / dur)));
                yield return null;
            }
            crt.localScale = Vector3.one;
            popFx = null;
        }

        static float EaseOutCubic(float x)
        {
            float a = 1f - x;
            return 1f - a * a * a;
        }
    }
}
