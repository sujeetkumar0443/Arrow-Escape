using UnityEngine;
using UnityEngine.UI;

namespace ArrowPuzzle
{
    /// <summary>
    /// Scrolling text from Resources/Music/credits.txt in a white box under the blue ribbon ("game style"), with OK to
    /// close. Settings hides its row when there is no text.
    /// </summary>
    public class PopupMusicCredits : AppScreen
    {
        public override bool IsPopup { get { return true; } }

        // design px in a 390 wide card
        const float CardH = 566f, BoxX = 46f, BoxY = 78f, BoxW = 298f, BoxH = 372f, BoxR = 22f, BoxBorder = 3f, TextPad = 14f;
        const float OkY = 470f, OkW = 200f, OkH = 68f;
        const int MaxChars = 15000; // one uGUI Text can't draw much more

        static string text;

        RectTransform content;
        Text body;
        ScrollRect scroll;

        /// <summary>The credits text, empty when the file is missing or blank. Read once.</summary>
        public static string CreditsText
        {
            get
            {
                if (text != null) return text;
                var asset = Resources.Load<TextAsset>("Music/credits");
                text = asset != null ? asset.text.Trim() : "";
                if (asset != null) Resources.UnloadAsset(asset);
                if (text.Length > MaxChars) text = text.Substring(0, MaxChars);
                return text;
            }
        }

        protected override void Build()
        {
            ReskinKit.DimPopup(Root);
            var card = ReskinKit.PopupCard(Root, CardH, 250f, Theme.BlueTop, Theme.BlueBottom, Theme.BlueEdge, "MUSIC CREDITS", 26f);

            var box = ReskinKit.Box(card, "Box", Theme.PictureEdge, BoxR).rectTransform;
            ReskinKit.At(box, BoxX, BoxY, BoxW, BoxH);
            var white = ReskinKit.Box(box, "Fill", Color.white, BoxR - BoxBorder);
            ReskinKit.Inset(white.rectTransform, BoxBorder, BoxBorder, BoxBorder, BoxBorder);

            var view = Ui.Img(box, "View", null, Color.clear); // catches drags
            var viewRt = view.rectTransform;
            ReskinKit.Inset(viewRt, TextPad, TextPad, TextPad, TextPad);
            scroll = view.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;

            var viewport = Ui.New(viewRt, "Viewport");
            Ui.Fill(viewport);
            viewport.gameObject.AddComponent<RectMask2D>();
            scroll.viewport = viewport;

            body = Ui.Label(viewport, "", 16f, Theme.BodyText, Weight.Bold, TextAnchor.UpperLeft);
            body.horizontalOverflow = HorizontalWrapMode.Wrap;
            content = body.rectTransform;
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.sizeDelta = Vector2.zero;
            body.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.content = content;

            RectTransform inner;
            var ok = ReskinKit.Button3D(card, "Btn_Ok", Theme.GreenTop, Theme.GreenBottom, Theme.GreenEdge, 24f, 24f, 20f,
                                        () => GameApp.I.Close("PopupMusicCredits"), out inner);
            ReskinKit.At(ok, (390f - OkW) * 0.5f, OkY, OkW, OkH);
            ReskinKit.Title(inner, "OK", 30f, Theme.OnColor, 2f, 3.5f).rectTransform.sizeDelta = Vector2.zero;
        }

        public override void OnShow()
        {
            body.text = CreditsText;
            scroll.StopMovement();
            content.anchoredPosition = Vector2.zero;
        }
    }
}
