using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace ArrowPuzzle
{
    /// <summary>
    /// Splash (ReskinDesign/Splash.html): sky gradient with a faint arrow pattern, turning sun rays, the sun made of
    /// arrows (SplashSun), the name popping in (ARROW / ESCAPE / TAP OUT) and a green loading bar that fills while the
    /// app boots. The splash ends when the intro has played once AND boot is done (consent settled, Firebase ready or
    /// failed) AND the launch app open ad wait is over; then it fades out over the theme background and Home opens.
    /// The design is 390 x 844: centred, and scaled down on shorter screens. All timing is unscaled, t = seconds since
    /// OnShow.
    /// </summary>
    public class ScreenSplash : AppScreen
    {
        const float IntroEnd = 2.5f;          // the intro has played once
        const float MinHold = 0.5f;           // end state on screen at least this long before the fade
        const float FadeTime = 0.4f;          // total about 3.4 s when boot is quick
        const float AdWait = 4f;              // max hold after the intro for the app open ad (and for boot)
        const float BarIn0 = 0.2f, BarIn1 = 0.6f;
        const float RaySpeed = 6f;            // degrees per second
        const float PopTime = 0.5f;

        const float DesignW = 390f, DesignH = 844f;
        // loading bar: 280 x 34 with a 3 px border, the fill 4 px inside it
        const float BarWD = 280f, BarHD = 34f, BarBorderD = 3f, BarPadD = 4f, FillHD = 20f;
        const float FillMaxD = BarWD - 2f * (BarBorderD + BarPadD);

        static bool appOpenTried;             // at most one app open ad from the splash per launch
        static Sprite trackSprite, fillSprite;

        public override bool UseSafeArea { get { return false; } }

        class Pop
        {
            public Text text;
            public float start;
        }

        readonly Pop[] logo = new Pop[3];
        CanvasGroup screen, barGroup;
        RectTransform stage, rays, barFill;
        SplashSun sun;
        float barShown;
        Coroutine anim;

        protected override void Build()
        {
            screen = Root.gameObject.AddComponent<CanvasGroup>();
            screen.blocksRaycasts = false;

            var bg = Ui.Img(Root, "Sky", ReskinKit.Sky, Color.white);
            bg.raycastTarget = false;
            Ui.Fill(bg.rectTransform);
            ReskinKit.ArrowPattern(Root);

            stage = Ui.New(Root, "Stage");
            Ui.PlaceD(stage, Ui.C, Vector2.zero, new Vector2(DesignW, DesignH));

            var burst = Ui.Img(stage, "Rays", ReskinKit.Rays, Color.white);
            burst.raycastTarget = false;
            rays = burst.rectTransform;
            Ui.PlaceD(rays, Ui.TL, Ui.C, new Vector2(195f, -330f), new Vector2(800f, 800f));

            var picture = Ui.New(stage, "Sun");
            Ui.PlaceD(picture, Ui.TL, new Vector2(55f, -150f), new Vector2(SplashSun.WidthD, SplashSun.HeightD));
            picture.gameObject.AddComponent<CanvasGroup>().alpha = 0.95f;
            sun = SplashSun.Build(picture);

            // the app name; each line sits where its CSS line box (1.1 x size) does
            logo[0] = Line("ARROW", 86f, Theme.OnColor, 470f, 5f, 6.5f, 0.3f);
            logo[1] = Line("ESCAPE", 70f, Theme.TitleGold, 560f, 5f, 6.5f, 0.5f);
            logo[2] = Line("TAP OUT", 38f, Theme.OnColor, 644f, 3.5f, 5f, 0.75f);

            BuildLoading(stage);
        }

        Pop Line(string text, float sizeD, Color color, float topD, float outlineD, float dropD, float start)
        {
            var t = ReskinKit.Title(stage, text, sizeD, color, outlineD, dropD);
            float h = sizeD * 1.1f;
            Ui.PlaceD(t.rectTransform, Ui.TL, Ui.C, new Vector2(DesignW * 0.5f, -(topD + h * 0.5f)), new Vector2(DesignW, h));
            return new Pop { text = t, start = start };
        }

        void BuildLoading(RectTransform parent)
        {
            var holder = Ui.New(parent, "Loading");
            Ui.Fill(holder);
            barGroup = holder.gameObject.AddComponent<CanvasGroup>();

            var track = Ui.Img(holder, "BarTrack", TrackSprite, Color.white);
            track.raycastTarget = false;
            Ui.PlaceD(track.rectTransform, Ui.TL, new Vector2(55f, -724f), new Vector2(BarWD, BarHD));

            var fill = Ui.Img(track.transform, "BarFill", FillSprite, Color.white);
            fill.raycastTarget = false;
            fill.pixelsPerUnitMultiplier = 3f / Theme.K; // the sprite has 3 px per design px
            barFill = fill.rectTransform;
            Ui.PlaceD(barFill, Ui.TL, new Vector2(BarBorderD + BarPadD, -(BarBorderD + BarPadD)), new Vector2(0f, FillHD));

            var label = ReskinKit.Title(holder, "Loading...", 20f, Theme.OnColor, 2f, 3.5f);
            Ui.PlaceD(label.rectTransform, Ui.TL, new Vector2(0f, -770f), new Vector2(DesignW, 22f));
        }

        /// <summary>Distance from p to the edge of a rounded rect of size w x h and corner radius r (negative inside).</summary>
        static float RoundRect(float x, float y, float w, float h, float r)
        {
            float qx = Mathf.Abs(x - w * 0.5f) - (w * 0.5f - r), qy = Mathf.Abs(y - h * 0.5f) - (h * 0.5f - r);
            float ox = Mathf.Max(qx, 0f), oy = Mathf.Max(qy, 0f);
            return Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(qx, qy), 0f) - r;
        }

        static Sprite TrackSprite
        {
            get
            {
                if (trackSprite == null)
                    trackSprite = ReskinKit.Bake((int)BarWD * 3, (int)BarHD * 3, (px, py) =>
                    {
                        float d = RoundRect(px / 3f, py / 3f, BarWD, BarHD, BarHD * 0.5f);
                        var c = Color.Lerp(Theme.Navy, Theme.BarTrack, Mathf.Clamp01(0.5f - (d + BarBorderD) * 3f));
                        c.a *= Mathf.Clamp01(0.5f - d * 3f);
                        return c;
                    });
                return trackSprite;
            }
        }

        /// <summary>20 px high green capsule, darker along the bottom 4 px; 9-sliced so it can be any width.</summary>
        static Sprite FillSprite
        {
            get
            {
                if (fillSprite == null)
                    fillSprite = ReskinKit.Bake(60, 60, (px, py) =>
                    {
                        float x = px / 3f, y = py / 3f;
                        var c = Color.Lerp(Theme.GreenTop, Theme.GreenBottom, y / FillHD);
                        float edge = RoundRect(x, y + 4f, FillHD, FillHD, FillHD * 0.5f);
                        c = Color.Lerp(c, Theme.GreenEdge, Mathf.Clamp01(edge * 3f + 0.5f));
                        c.a = Mathf.Clamp01(0.5f - RoundRect(x, y, FillHD, FillHD, FillHD * 0.5f) * 3f);
                        return c;
                    }, new Vector4(29f, 0f, 29f, 0f));
                return fillSprite;
            }
        }

        /// <summary>Pose of the background and the name at t seconds.</summary>
        void Animate(float t, float dt)
        {
            float h = Root.rect.height;
            stage.localScale = Vector3.one * (h > 0f ? Mathf.Min(1f, h / Theme.D(DesignH)) : 1f);
            rays.localEulerAngles = new Vector3(0f, 0f, -RaySpeed * t);
            sun.Apply(t, dt);

            // each line pops: 0.3 -> 1.15 -> 1
            foreach (var p in logo)
            {
                float k = Mathf.Clamp01((t - p.start) / PopTime);
                p.text.enabled = k > 0f;
                float scale = k < 0.6f ? Mathf.Lerp(0.3f, 1.15f, 1f - (1f - k / 0.6f) * (1f - k / 0.6f))
                                       : Mathf.Lerp(1.15f, 1f, Mathf.SmoothStep(0f, 1f, (k - 0.6f) / 0.4f));
                p.text.rectTransform.localScale = Vector3.one * scale;
                var c = p.text.color;
                c.a = Mathf.Clamp01(k / 0.2f);
                p.text.color = c;
            }
        }

        // ------------------------------------------------------------------ timeline

        public override void OnShow()
        {
            screen.alpha = 1f;
            barGroup.alpha = 0f;
            SetBar(0f);
            sun.Reset();
            Animate(0f, 0f);
            Ads.SetSplashOnScreen(true);

            if (!appOpenTried)
            {
                Ads.Init();
                Ads.LoadAppOpen();
            }

            if (anim != null) GameApp.I.StopCoroutine(anim);
            anim = GameApp.I.StartCoroutine(Run());
        }

        public override void OnHide()
        {
            Ads.SetSplashOnScreen(false);
            if (anim != null) GameApp.I.StopCoroutine(anim);
            anim = null;
        }

        static bool FirebaseSettled { get { return FirebaseBoot.Ready || FirebaseBoot.Failed; } }

        static bool BootDone { get { return FirebaseSettled && AppStartup.ConsentSettled; } }

        IEnumerator Run()
        {
            float t = 0f, hold = 0f;
            bool slide = false, click = false, adDone = appOpenTried, capLogged = false;
            while (true)
            {
                float dt = Time.unscaledDeltaTime;
                t += dt;

                if (!slide && t >= SplashSun.EscapeFrom) { slide = true; Sfx.Play(Sfx.Id.Slide); }
                if (!click && t >= logo[2].start) { click = true; Sfx.Play(Sfx.Id.Click); }

                Animate(t, dt);
                barGroup.alpha = Mathf.Clamp01((t - BarIn0) / (BarIn1 - BarIn0));

                bool introDone = t >= IntroEnd;
                if (introDone) hold += dt;

                // app open hand-off (once per launch), held on the full splash after the intro: wait up to AdWait for
                // the load, then show the ad and go Home when it closes; without an ad just carry on
                if (introDone && !adDone)
                {
                    appOpenTried = true;
                    bool waiting = !Ads.IsAppOpenReady && Ads.IsAppOpenLoading && !AppStartup.AdsBlocked && hold < AdWait;
                    if (!waiting)
                    {
                        adDone = true;
                        if (Ads.IsAppOpenReady)
                        {
                            Ads.Log("app open at launch: loaded, showing (held the splash " + hold.ToString("0.00") + " s)");
                            SetBar(1f);
                            anim = null;
                            Ads.ShowAppOpen(() => GameApp.I.Show("ScreenHome"));
                            yield break;
                        }
                        // a load that finishes later is kept and only used under the return rules (Ads.ReturnSkipReason)
                        Ads.Log("app open skipped at launch: " + (
                            AppStartup.AdsBlocked ? "consent does not allow ad requests" :
                            Ads.IsAppOpenLoading ? "not loaded within " + AdWait + " s (still loading, kept for a later return)" :
                            Ads.AppOpenLastError != null ? "load failed (" + Ads.AppOpenLastError + ")" :
                            "no ad loaded"));
                    }
                }

                // boot never holds the splash longer than the ad wait (consent / Firebase keep going in the background)
                bool boot = BootDone;
                if (!boot && hold >= AdWait)
                {
                    boot = true;
                    if (!capLogged)
                    {
                        capLogged = true;
                        Debug.Log("[Splash] boot not finished after " + AdWait + " s hold (consent settled: " + AppStartup.ConsentSettled +
                                  ", Firebase settled: " + FirebaseSettled + "), going Home");
                    }
                }

                UpdateBar(t, dt, adDone, boot);
                if (introDone && adDone && boot && hold >= MinHold && barShown >= 0.999f) break;
                yield return null;
            }

            // fade the whole splash out over the theme background, which Home uses too
            for (float f = 0f; f < FadeTime; )
            {
                f += Time.unscaledDeltaTime;
                screen.alpha = 1f - Mathf.SmoothStep(0f, 1f, f / FadeTime);
                Animate(t += Time.unscaledDeltaTime, Time.unscaledDeltaTime);
                yield return null;
            }
            anim = null;
            GameApp.I.Show("ScreenHome");
        }

        /// <summary>
        /// The bar follows the intro clock (70 %) and the boot steps (Firebase, consent, app open wait; 25 %), stays
        /// below 95 % until everything is done, then fills.
        /// </summary>
        void UpdateBar(float t, float dt, bool adDone, bool boot)
        {
            float target;
            if (adDone && boot && t >= IntroEnd) target = 1f;
            else
            {
                int steps = (FirebaseSettled ? 1 : 0) + (AppStartup.ConsentSettled ? 1 : 0) + (adDone ? 1 : 0);
                target = Mathf.Min(0.95f, 0.7f * Mathf.Clamp01(t / IntroEnd) + 0.25f * steps / 3f);
            }
            barShown = Mathf.MoveTowards(barShown, Mathf.Max(barShown, target), dt * 1.6f);
            SetBar(barShown);
        }

        void SetBar(float p)
        {
            barShown = p;
            barFill.sizeDelta = new Vector2(p <= 0.001f ? 0f : Theme.D(Mathf.Max(FillHD, FillMaxD * p)), Theme.D(FillHD));
            barFill.gameObject.SetActive(p > 0.001f);
        }
    }
}
