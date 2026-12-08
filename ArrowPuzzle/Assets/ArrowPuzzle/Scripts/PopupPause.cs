using UnityEngine;

namespace ArrowPuzzle
{
    /// <summary>
    /// Pause popup ("game style"): RESUME, RESTART, HOME and the Sound / Music switches under the purple PAUSED ribbon.
    /// Freezes the game (timeScale 0) while open.
    /// </summary>
    public class PopupPause : AppScreen
    {
        public override bool IsPopup { get { return true; } }

        // design px in a 390 wide card
        const float CardH = 440f, RowX = 46f, RowW = 298f;
        const float ResumeY = 80f, ResumeH = 78f, PairY = 178f, PairW = 140f, PairH = 62f, SoundY = 266f, MusicY = 346f;

        SwitchToggle sound, music;

        protected override void Build()
        {
            ReskinKit.DimPopup(Root);
            var card = ReskinKit.PopupCard(Root, CardH, 210f, Theme.PurpleTop, Theme.PurpleBottom, Theme.PurpleEdge, "PAUSED", 28f);

            RectTransform inner;
            var resume = ReskinKit.Button3D(card, "Btn_Resume", Theme.GreenTop, Theme.GreenBottom, Theme.GreenEdge, 26f, 26f, 23f,
                                            () => GameApp.I.Close("PopupPause"), out inner);
            ReskinKit.At(resume, RowX, ResumeY, RowW, ResumeH);
            new IconLabel(inner, "play", 30f, "RESUME", 32f);

            var restart = ReskinKit.Button3D(card, "Btn_Restart", Theme.BlueTop, Theme.BlueBottom, Theme.BlueEdge, 20f, 14f, 19f, () =>
            {
                GameApp.I.Close("PopupPause");
                var game = GameApp.I.Get<ScreenGame>();
                if (game != null) game.Restart();
            }, out inner);
            ReskinKit.At(restart, RowX, PairY, PairW, PairH);
            new IconLabel(inner, "restart", 22f, "RESTART", 21f, 6f);

            var home = ReskinKit.Button3D(card, "Btn_Home", Theme.PurpleTop, Theme.PurpleBottom, Theme.PurpleEdge, 20f, 14f, 19f,
                                          () => GameApp.I.Show("ScreenHome"), out inner);
            ReskinKit.At(home, RowX + RowW - PairW, PairY, PairW, PairH);
            new IconLabel(inner, "house", 24f, "HOME", 21f, 6f);

            sound = ScreenSettings.SwitchRow(card, SoundY, "speaker", "Sound", () => Save.Sound, v => Save.Sound = v);
            music = ScreenSettings.SwitchRow(card, MusicY, "music", "Music", () => Save.Music, MusicPlayer.SetEnabled);
        }

        public override void OnShow()
        {
            Time.timeScale = 0f;
            sound.Refresh();
            music.Refresh();
        }

        /// <summary>Every way of closing (Resume, Restart, Home, back button) ends here.</summary>
        public override void OnHide()
        {
            Time.timeScale = 1f;
        }
    }
}
