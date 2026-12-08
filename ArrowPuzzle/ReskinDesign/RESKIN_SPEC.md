# Arrow Puzzle reskin: "Game style" (approved 2026-12-08)

The approved screens are the HTML files in this folder (390 x 844 design px, the same design px the game already uses).
Open a file and read its inline styles for exact positions, sizes and colours. Every element is `position: absolute`
with left/top/width/height in design px from the top-left of the screen.

## Fonts
- Titles, ribbons, button labels, numbers: **Lilita One** (Resources/Fonts/LilitaOne-Regular.ttf, OFL). White text with a
  2-3 px navy outline (#1A2766) and a navy drop shadow 3-4 px down.
- Small body text: Fredoka Bold (already in the project), colour #4A5A9A or navy.

## Colours
- Navy outline / dark edge everywhere: #1A2766
- Background: vertical gradient #5CCBFF (top) -> #3F8CF6 (55%) -> #5A5BE8 (bottom), with a faint white arrow pattern
  (12% white, arrows rotated -25 deg, 70 px tile).
- 3D buttons (top gradient, bottom gradient, inner bottom edge):
  - green  #9BEF55 -> #3DBA2B, edge #2A8F1E  (Play, Next, +1 life, Claim/Spin, ON switch, "+" coins)
  - orange #FFD35A -> #FF961E, edge #D26A00  (Pause, Back, Restart, Rate, prices)
  - blue   #78CFFF -> #2F84F0, edge #1D5CC0  (Settings, Home, Share, Use)
  - purple #CF97FF -> #8E4BF0, edge #6430B8  (Skip, Privacy, Watch-ad unlock)
  - red    #FF8E82 -> #F0404D, edge #B22232  (Close X, badges, OFF switch, HARD tag)
  - yellow #FFF07A -> #FFC21A, edge #D28F00  (Hint)
- Every 3D button: 3 px navy border, radius ~36% of height (round buttons = fully round), a navy block 6 px below it
  (the "3D" bottom), a darker inner bottom edge 7 px, and a white 40% shine bar across the top 30% (inset 10% each side).
  Pressed state: move the face down 4 px and shrink the navy bottom to 2 px.
- Panels / popups: white -> #E3EEFF gradient, 4 px navy border, radius 30, navy block 8 px below.
- Inner picture boxes: white, 3 px #C9D8F5 border, radius 22-24.
- HUD pills: navy 55% (rgba 16,30,100,.55), 2 px white 55% border, radius 20, icon overlapping the left end.
- Ribbon titles: 58 px tall 3D bar (red / blue / purple) with two darker notched tails behind each end.
- Dim behind popups: rgba(8,16,60,.62). Win / bonus: gold light rays (rotating slowly) behind the content.
- Arrow colours on the board (default theme): #FF3D68 #2F7FF0 #19A866 #FF8A10 #8E4BF0 #1A2766; board panel #F7FAFF with
  4 px navy border, inner 6 px #DDE8FF ring; empty-cell dots #CBD7F2.
- Coin: gold #FFC21A circle, navy outline, lighter inner ring. Stars: #FFF07A -> #FFB300, navy outline.

## Screens (file -> game screen)
- Splash.html -> ScreenSplash        - Home.html -> ScreenHome          - Game.html -> ScreenGame
- Complete.html -> PopupWin          - Failed.html -> PopupLose         - Bonus.html -> PopupBonusSpin
- Shapes.html -> ScreenShapes        - Themes.html -> ScreenThemes      - Settings.html -> ScreenSettings (as a popup)
- Bottom tab bar (Shapes / Home / Themes) on Home, Shapes and Themes; the selected tab is raised and gold.

## Rules
- Game logic, saves, levels, ads, consent and analytics do not change. Only the look and the layout.
- Ads are not drawn in the designs. Keep every existing ad call. Banner: keep space for it under the tab bar / under the
  game buttons (move those up by the banner height, as today). MREC on Complete / Failed / Bonus: place it below the
  buttons, as today; if it does not fit, the buttons move up (never cover the ad).
