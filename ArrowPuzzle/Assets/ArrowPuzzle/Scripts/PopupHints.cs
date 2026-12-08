using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace ArrowPuzzle
{
    /// <summary>
    /// Out of hints ("game style": bulb, message, orange watch-ad button, round red Close under the orange ribbon):
    /// watch a rewarded video for +3 hints, or close. Opened by ScreenGame's hint button when hints
    /// are 0, and by the Home hints pill (pill or +) at any count (ribbon "GET HINTS" while hints are left). The reward adds
    /// the hints (in the game: badge + toast) and closes; it never shows a hint by itself. A failed or
    /// skipped video keeps the popup open with a short message. Rises in like the other popups. Unscaled time.
    /// </summary>
    public class PopupHints : AppScreen
    {
        public override bool IsPopup { get { return true; } }

        const int Reward = 3;
        const string WaitText = "LOADING...";
        static readonly string WatchText = "WATCH VIDEO +" + Reward;

        // rise animation (s since OnShow / design px)
        const float RiseFrom = 90f, CardTime = 0.5f;
        const float ButtonsT0 = 0.3f, ButtonsTime = 0.3f;
        const float WaitAlpha = 0.55f;   // Watch button while the video loads / plays

        // design px in a 390 wide card
        const float CardH = 382f, BulbY = 118f, DiscD = 100f, BulbD = 60f, MsgY = 176f, MsgH = 56f;
        const float WatchY = 250f, WatchH = 78f, StatusY = 342f, StatusH = 22f;

        RectTransform card;
        CanvasGroup cardGroup, watchGroup, closeGroup;
        Button watch;
        Text status, title;
        IconLabel watchLabel;
        Coroutine run;
        bool waiting;
        int request; // bumped on every show / request, so a late ad result can't touch a newer state

        protected override void Build()
        {
            ReskinKit.DimPopup(Root);
            card = ReskinKit.PopupCard(Root, CardH, 220f, Theme.OrangeTop, Theme.OrangeBottom, Theme.OrangeEdge, "OUT OF HINTS", 26f);
            cardGroup = card.gameObject.AddComponent<CanvasGroup>();
            title = card.Find("Ribbon").GetComponentInChildren<Text>(); // "GET HINTS" with hints left (OnShow)

            // the bulb on a yellow disc, as on the game's Hint button
            var disc = ReskinKit.Box(card, "Disc", Theme.Navy, DiscD * 0.5f).rectTransform;
            ReskinKit.At(disc, 195f - DiscD * 0.5f, BulbY - DiscD * 0.5f, DiscD, DiscD);
            var yellow = ReskinKit.Gradient(ReskinKit.Box(disc, "Fill", Color.white, DiscD * 0.5f - 3f),
                                            Theme.YellowTop, Theme.YellowBottom);
            ReskinKit.Inset(yellow.rectTransform, 3f, 3f, 3f, 3f);
            ReskinKit.Icon(disc, "bulb", BulbD);

            var msg = Ui.Label(card, "Watch a short video to get " + Reward + " more hints.", 18f, Theme.BodyText, Weight.Bold);
            msg.horizontalOverflow = HorizontalWrapMode.Wrap;
            ReskinKit.At(msg.rectTransform, 60f, MsgY, 270f, MsgH);

            RectTransform inner;
            var watchRt = ReskinKit.Button3D(card, "Btn_Watch", Theme.OrangeTop, Theme.OrangeBottom, Theme.OrangeEdge, 26f, 26f, 23f,
                                             WatchVideo, out inner);
            ReskinKit.At(watchRt, 50f, WatchY, 290f, WatchH);
            watchLabel = new IconLabel(inner, "video", 30f, WatchText, 25f);
            watch = watchRt.GetComponent<Button>();
            watchGroup = watchRt.gameObject.AddComponent<CanvasGroup>();

            // "Video not ready" message, only after a failed / skipped video (its room is always there)
            status = Ui.Label(card, "Video not ready, try again in a moment", 14f, Theme.RedEdge, Weight.Bold);
            ReskinKit.At(status.rectTransform, 40f, StatusY, 310f, StatusH);
            status.gameObject.SetActive(false);

            var close = ReskinKit.Button3D(card, "Btn_Close", Theme.RedTop, Theme.RedBottom, Theme.RedEdge, 24f, 5f, 14f,
                                           () => GameApp.I.Close("PopupHints"), out inner);
            ReskinKit.At(close, 316f, 14f, 48f, 48f);
            ReskinKit.Icon(inner, "close", 22f);
            closeGroup = close.gameObject.AddComponent<CanvasGroup>();
        }

        public override void OnShow()
        {
            request++;
            // the game opens this only at 0 hints ("OUT OF HINTS"); Home's hints pill opens it at any count
            title.text = Save.Hints > 0 ? "GET HINTS" : "OUT OF HINTS";
            SetWaiting(false);
            status.gameObject.SetActive(false);
            Apply(0f);
            if (run != null) GameApp.I.StopCoroutine(run);
            run = GameApp.I.StartCoroutine(Run());
        }

        public override void OnHide()
        {
            request++; // a video still loading may reward later (GrantHints), but no longer touches this popup
            if (run != null) GameApp.I.StopCoroutine(run);
            run = null;
            waiting = false;
            Apply(CardTime + ButtonsT0 + ButtonsTime); // leave it at rest
        }

        IEnumerator Run()
        {
            float t = 0f;
            float end = CardTime + ButtonsT0 + ButtonsTime;
            while (t < end)
            {
                t += Time.unscaledDeltaTime;
                Apply(t);
                yield return null;
            }
            Apply(end);
            run = null;
        }

        void Apply(float t)
        {
            float k = EaseOutCubic(Mathf.Clamp01(t / CardTime));
            card.anchoredPosition = new Vector2(0f, -Theme.D(RiseFrom) * (1f - k));
            cardGroup.alpha = k;

            float b = Mathf.Clamp01((t - ButtonsT0) / ButtonsTime);
            bool ready = b >= 1f; // only tappable once visible
            watchGroup.alpha = b * (waiting ? WaitAlpha : 1f);
            watchGroup.blocksRaycasts = ready && !waiting;
            closeGroup.alpha = b;
            closeGroup.blocksRaycasts = ready;
        }

        void SetWaiting(bool on)
        {
            waiting = on;
            watch.interactable = !on;
            watchGroup.blocksRaycasts = !on && run == null;
            watchGroup.alpha = on ? WaitAlpha : 1f;
            watchLabel.Set(on ? WaitText : WatchText);
        }

        void WatchVideo()
        {
            if (waiting) return; // already loading / playing
            if (Ads.IsRewardedBusy)
            {
                // ShowRewarded would ignore this call and neither callback would run: never start waiting for it
                status.gameObject.SetActive(true);
                return;
            }
            int id = ++request;
            status.gameObject.SetActive(false);
            SetWaiting(true);
            Ads.ShowRewarded(() => OnRewarded(id), () => OnFailed(id));
        }

        /// <summary>Completed video: always pays out, closes the popup if it is still this request's.</summary>
        void OnRewarded(int id)
        {
            var game = GameApp.I.Get<ScreenGame>();
            if (game != null && game.Root.gameObject.activeInHierarchy) game.GrantHints(Reward); // badge + "+3 hints" toast
            else Save.Hints = Save.Hints + Reward; // opened from Home: its pill follows Save.HintsChanged
            if (id == request && GameApp.I.IsOpen<PopupHints>()) GameApp.I.Close("PopupHints");
        }

        void OnFailed(int id)
        {
            if (id != request) return;
            SetWaiting(false);
            status.gameObject.SetActive(true);
        }

        static float EaseOutCubic(float x)
        {
            float a = 1f - x;
            return 1f - a * a * a;
        }
    }
}
