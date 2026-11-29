# Chess Stage

An independent large-screen display for Chess.com Events, available as a Windows
app and a Firefox extension. It keeps the live game, clocks, move list, analysis
and move classifications supplied by Chess.com and makes the board easier to read
at a distance. Chess Stage is not affiliated with Chess.com.

## Downloads

Download the latest Windows ZIP or the signed Firefox XPI from [GitHub Releases](../../releases/latest).
The Windows ZIP contains the executable and the WebView2 files it needs. For
Firefox, open **Add-ons and themes**, select the gear icon, choose **Install
Add-on From File**, and select the signed XPI. The extension uses your normal
Firefox Chess.com session; bookmark an event or game for quick access.

The Firefox toolbar button turns tablet view on or off. Press **F11** for full
screen. The desktop app's Windows audio slider is not available in the browser;
use the broadcast player's own volume controls instead. The extension requires
Firefox 140 or newer.

Both versions show a running move timer beside the active player's clock. The
timer is light for White and dark for Black. When the complete move history is
available, Chess Stage estimates the time already spent on the current move;
this assumes that both players started with the same clock. If history is
missing or the clocks appear unequal, the timer may count only from when the
game was opened. Finished moves show Chess.com's recorded times when available.

## Windows app

1. Extract the Windows ZIP and open `Chess Stage.exe` inside the extracted
   folder. Keep the DLL files beside the executable. Windows needs the Microsoft
   Edge WebView2 Runtime. If building from source, find it in `dist/Chess Stage`.
2. Choose **SIGN IN** and sign in directly on Chess.com. This app has its own
   browser profile, separate from Firefox or other browsers. You may be asked to
   sign in again even if you are already signed in elsewhere.
3. Choose **EVENTS**, select an event and open one of its games. You can also
   paste any HTTPS Chess.com link into the address field and choose **GO**.
4. **TABLET: ON** enlarges a supported Events game page. The game panel shows
   up to two engine lines, the accuracy scores, evaluation graph, opening name,
   and a scrollable move history with each player's move time when available.
   Three move rows fit at once, and the list follows the selected position.
   A dash means Chess.com has not supplied a move time. If a live update omits
   a time, Chess Stage retries the board refresh when you are at the live move;
   it will not move you out of an earlier position you are reviewing.
   Turn tablet mode off to restore the Game, Event, Social, Moves, Analysis and
   Explore tabs.
5. Choose **FULL SCREEN** or press **F11**. Use the on-screen **EXIT FULL
   SCREEN** button, or press **Esc** or **F11**, to return to the toolbar.

The tablet view keeps the broadcast area at 16:9. When a broadcast is visible,
move the pointer over the video to reveal the
speaker button and volume slider. This adjusts audio for the Chess Stage
window without changing the Windows system volume. The player itself may also
have a separate mute control. The selected Chess Stage volume is remembered.

If fewer than two engine lines appear, open the cog beside the engine name,
choose **Analysis**, and set **Engine Lines** to at least **2**. The engine must
be enabled, and the lines and accuracy scores depend on Chess.com's analysis
being available for that game. Reload the game if a changed setting does not
take effect immediately.

The app remembers the monitor where it was closed and opens there next time. If
that monitor is disconnected, it opens on the primary monitor instead.
An optional command-line switch such as `--monitor=3` opens the app on the
corresponding Windows display for that launch; `--fullscreen` starts full screen.

Chess.com controls whether an event, game, live clock, engine evaluation,
classification or account feature is available. Signing in does not unlock
features outside your Chess.com account's entitlement. Tablet formatting is
designed for Chess.com **Events game pages**; other Chess.com tournament pages
can be opened normally but do not have a custom layout. The tablet layout works
best when maximized at 1920×1080 and falls back to the standard page in small
windows. Chess.com can change its
page structure and require a layout update. Social sign-in providers may impose
restrictions on embedded browsers; direct Chess.com sign-in is the first option
to try if a provider refuses to open.

The application does not collect your password or use an undocumented Chess.com
API. You enter credentials directly on the real website. Session cookies and web settings are
stored in `%LOCALAPPDATA%\ChessStage\BrowserProfile`, managed by WebView2. The
last monitor and volume are stored separately in `%LOCALAPPDATA%\ChessStage\window.json`.

## Build from source

Extract the official Microsoft.Web.WebView2 1.0.4370.26 NuGet package into
`vendor/webview2`, then run `powershell -ExecutionPolicy Bypass -File build.ps1`.
The build uses the .NET Framework compiler and outputs to `dist/Chess Stage`.
To build beside an already running copy, pass `-OutputDirectory 'dist/Chess Stage Updated'`.

To build the Firefox extension's unsigned source package, run
`python firefox/build.py`. Mozilla must sign it before permanent installation;
the release XPI is already signed. See [the Firefox notes](firefox/README.md).
