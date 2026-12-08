using UnityEngine;
using UnityEngine.UI;

namespace ArrowPuzzle
{
    /// <summary>
    /// End of this release (Campaign.ReleaseLevelCap), "game style": over the dimmed sky a panel under the blue
    /// MORE LEVELS ribbon with three stars, "COMING SOON", the stars collected, green REPLAY LEVEL N (the last level)
    /// and blue HOME. Shown by NEXT / Skip past the cap and by Home's PLAY once every level is done. Raising the cap
    /// needs no change here.
    /// </summary>
    public class ScreenComingSoon : AppScreen
    {
        // design px in a 390 wide card
        const float CardH = 494f, StarsY = 112f, TitleY = 150f, BodyY = 204f, CountY = 260f;
        const float ReplayY = 308f, ReplayH = 74f, HomeY = 404f, HomeH = 62f;

        static readonly Vector3[] corners = new Vector3[4];

        RectTransform backdrop;
        Text body, stars;
        IconLabel replayLabel;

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

            var card = ReskinKit.PopupCard(Root, CardH, 230f, Theme.BlueTop, Theme.BlueBottom, Theme.BlueEdge, "MORE LEVELS", 28f);

            for (int i = -1; i <= 1; i++)
            {
                float d = i == 0 ? 66f : 48f;
                var star = Ui.Img(card, "Star", ReskinKit.Star(Theme.YellowTop, Theme.StarBottom), Color.white);
                star.raycastTarget = false;
                ReskinKit.At(star.rectTransform, 195f + i * 62f - d * 0.5f, StarsY - d * 0.5f + Mathf.Abs(i) * 8f, d, d);
                star.rectTransform.localEulerAngles = new Vector3(0f, 0f, -i * 12f);
            }

            var title = ReskinKit.Title(card, "COMING SOON", 34f, Theme.TitleGold, 2.5f, 4f);
            ReskinKit.At(title.rectTransform, 40f, TitleY, 310f, 44f);

            body = Ui.Label(card, "", 17f, Theme.BodyText, Weight.Bold);
            ReskinKit.At(body.rectTransform, 40f, BodyY, 310f, 48f);

            stars = Ui.Label(card, "", 20f, Theme.Navy, Weight.Bold);
            ReskinKit.At(stars.rectTransform, 40f, CountY, 310f, 28f);

            RectTransform inner;
            var replay = ReskinKit.Button3D(card, "Btn_Replay", Theme.GreenTop, Theme.GreenBottom, Theme.GreenEdge, 26f, 26f, 22f,
                                            Replay, out inner);
            ReskinKit.At(replay, 46f, ReplayY, 298f, ReplayH);
            replayLabel = new IconLabel(inner, "restart", 28f, "REPLAY LEVEL " + LastLevel, 25f);

            var home = ReskinKit.Button3D(card, "Btn_Home", Theme.BlueTop, Theme.BlueBottom, Theme.BlueEdge, 20f, 24f, 19f,
                                          () => GameApp.I.Show("ScreenHome"), out inner);
            ReskinKit.At(home, 95f, HomeY, 200f, HomeH);
            new IconLabel(inner, "house", 26f, "HOME", 24f);
        }

        int LastLevel { get { return Mathf.Max(1, Campaign.ReleaseLevelCap); } }

        public override void OnShow()
        {
            FitBackdrop();
            body.text = "You finished all " + LastLevel + " levels!\nNew shapes are on the way.";
            stars.text = Save.TotalStars() + " stars collected";
            replayLabel.Set("REPLAY LEVEL " + LastLevel);
        }

        /// <summary>The backdrop covers the whole canvas (Root is the safe area), as on Settings.</summary>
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

        void Replay()
        {
            GameApp.I.CurrentLevel = LastLevel;
            GameApp.I.Show("ScreenGame");
        }

        public override bool OnBack()
        {
            GameApp.I.Show("ScreenHome");
            return true;
        }
    }
}
