# Chess Stage — Firefox extension

Chess Stage adds the large-screen event layout to supported Chess.com Events
game pages in Firefox. Sign in to Chess.com in Firefox as usual; the extension
does not handle passwords or collect or transmit data. Use the toolbar button
to turn tablet view on or off. Press F11 for Firefox full screen and bookmark
any game or event to return later.

The layout retains the board, opening, three move rows, available move times,
two engine lines, accuracy, and a 16:9 stream. Chess.com controls the actual
data and account features. Use the stream player's own controls for audio;
the desktop application's Windows volume slider is not available in Firefox.
The extension works best with a viewport of at least 1280×700 and is designed
for 1920×1080.

While a player is thinking, a timer next to their clock shows the time spent
on the current move. It follows Chess.com's displayed clock, including pauses.
When the complete move history is available, it estimates the current turn from
the clocks and Chess.com's recorded move times, including negative clock changes
when time is added. This assumes both players started with the same clock. If
the history is incomplete or the clocks appear unequal, the timer falls back to
the time observed since opening the game. Once the move is played, the move
list shows Chess.com's own recorded time when available.

## Build and permanent installation

Run `python firefox/build.py`. The result is
`dist/Chess-Stage-Firefox-1.1.1-unsigned.zip`, with `manifest.json` at the root.
To build the same extension with a different version for Mozilla submission,
run, for example, `python firefox/build.py --version 1.1.2`. Mozilla requires a unique version
number even if a previously uploaded version was deleted.
The project's release provides a signed `.xpi` for permanent installation. For
a new build, submit the unsigned ZIP through the Firefox Add-on Developer Hub
as **self-distributed (unlisted)** and install Mozilla's signed `.xpi`. An
unsigned ZIP loaded through `about:debugging` is temporary and is removed on
restart. Signing requires a Mozilla developer account and is subject to
Mozilla's review.

Source: `firefox/`, `src/tablet.css`, and the shared behavior section of
`src/bootstrap.js`; the build copies readable source without minification.
