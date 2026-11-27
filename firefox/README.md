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

## Build and permanent installation

Run `python firefox/build.py`. The result is
`dist/Chess Stage Firefox - unsigned.zip`, with `manifest.json` at the root.
The project's release provides a signed `.xpi` for permanent installation. For
a new build, submit the unsigned ZIP through the Firefox Add-on Developer Hub
as **self-distributed (unlisted)** and install Mozilla's signed `.xpi`. An
unsigned ZIP loaded through `about:debugging` is temporary and is removed on
restart. Signing requires a Mozilla developer account and is subject to
Mozilla's review.

Source: `firefox/`, `src/tablet.css`, and the shared behavior section of
`src/bootstrap.js`; the build copies readable source without minification.
