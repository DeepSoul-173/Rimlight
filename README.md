# Rimlight for Windows

Rimlight adds a soft, click-through glow along your screen edges. It can follow system audio and pick colors from the current player's artwork. This is an independent implementation released under the [MIT License](LICENSE).

**[Download the Windows x64 ZIP](https://github.com/DeepSoul-173/Rimlight/releases/latest)** · [License](LICENSE)

[![Try the interactive Rimlight demo. Switch scenes, change colors and adjust the glow.](docs/preview.png)](https://deepsoul-173.github.io/Rimlight/)

**[Try Rimlight in your browser](https://deepsoul-173.github.io/Rimlight/)** · No installation required. Play the sample track, select **Cover** and click the artwork to enter **Constellation**, or try your own GIF or video. Sound starts muted. The demo draws the glow inside the browser. Select **Screen sync → Choose tab or window** in a supported desktop browser to share a YouTube tab or another video window with the preview. The browser will ask for a source each time. **Auto detect** finds the moving picture inside the shared tab or window. Use **Crop video** for manual framing. **Stop capture** releases the stream. The demo requests video only. Files and frames stay on your device.

## Updating from a previous version

Right-click the existing tray icon and choose **Quit** before opening the new executable. The X hides the panel and keeps that copy running. Your existing lighting preferences carry over.

## Quick start

1. On 64-bit Windows 10 (1809 or newer) or Windows 11 with .NET Framework 4.8, open **bin\Rimlight.exe**. If you have the ZIP, extract it first. Keep the DLLs in the same folder as the executable. Auto video uses the free [Microsoft Edge WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/).
2. Choose **Test glow** for a silent six-second preview. Turn edge lighting on first. The test temporarily overrides the playback condition. It respects brightness and edge choices.
3. Play audio on the default Windows output and choose **Music sync**. Choose **Drift** for continuous movement or **Static** for steady light.
4. Open **Lyrics & video**. Leave it visible and play a song. The panel automatically follows track changes. The two auto switches are independent.
5. Select **Customize** or the gear icon. Open **Guide** for help inside the app.
6. Press **F11** or select **Full screen**. The player also opens after three minutes without input during playback. The **Full screen on idle** menu changes the delay or turns it off.
7. Close the panel to leave the light running. Click the tray icon or reopen the executable to bring it back. Right-click the tray icon and choose **Quit** to stop it.

## Screen sync

Choose **Screen sync** on the Windows app's main panel, then choose a **Capture source**. The monitor menu at the bottom still controls where the light appears.

**For automatic YouTube or VLC lighting**, choose **Screen sync → Auto detect** once, then play the video. You can also right-click the tray icon and choose **Auto detect YouTube / VLC**. The Windows app remembers this choice across restarts.

![Screen sync capture source controls on Windows](docs/capture.png)

| Source | How to use it |
| --- | --- |
| **Auto detect** | Look for a YouTube player in a visible browser window or an open VLC window. Follow the main moving picture as it changes size or position. The glow goes dark after about five seconds without enough motion. |
| **Video crop** | For YouTube, streaming sites, VLC or any windowed player, drag around the video itself. Exclude the title bar, controls and recommendations. Rimlight tracks that fraction of the window as it moves or resizes. |
| **Window** | Click a visible player window to follow its whole picture, including any menus or borders. Overlapping apps are excluded. |
| **Area** | Drag a fixed rectangle on the desktop. Whatever is visible there drives the glow, including overlapping apps. The panel hides after selection. Reopen it from the tray. |
| **Display** | Follow the full picture on each selected monitor. Useful for full-screen video. |

Auto detect checks window titles and process names locally. It favors a foreground player or a window matching the current media title. The video must be in the active browser tab. Switching to a tab without a YouTube video title stops capture of that window. If several players are running, bring the one you want to the front. A capture outline may appear while Rimlight looks for motion. Turn off edge lighting or choose another mode to stop automatic detection.

The detector uses motion across a small grid of pixels. It can miss quiet scenes, very small videos or unusual browser titles. Scrolling, animated sidebars and other moving content can interfere. Choose **Video crop** for a precise manual override.

Press **Esc** to cancel picking. Auto detect, Window and Video crop use [Windows Graphics Capture](https://learn.microsoft.com/en-us/windows/win32/api/windows.graphics.capture.interop/nf-windows-graphics-capture-interop-igraphicscaptureiteminterop-createforwindow) on Windows 10 version 1903 or later. A browser window follows its active tab. Use a separate browser window to keep the same video in view. With a manual crop, reselect the picture after a layout change.

Minimizing the window pauses its lighting. Restoring resumes the same source. Manual selections require a new pick after the window closes or Rimlight restarts. Auto detect resumes looking for playback on its own. It does not silently switch to full-display capture. Automatic idle music view is suspended during window, video crop and area sync. Protected video may be blank.

**Tuning the light** Each of the four sides has 16 zones. A bright orange left edge and blue right edge create separate pools of light. Brightness, spread, rim width, softness and **Customize → Motion → Screen response** tune the effect. Other modes return to the selected color palette.

Open **Effects → Use screen sync**. **Sample reach** measures how far inward Rimlight looks on each side of the sampled picture (8–48%, default 35%). Increase reach to see past black bars. Each zone weighs bright, saturated pixels, groups similar hues and keeps a share of the local average. **Color boost** increases the influence of the leading hue and amplifies color. **Auto intensity** lowers opacity in dim regions. **Auto depth** expands the light around highlights and contracts it around shadows. Set either Auto slider to zero to keep that property fixed. Use **Brightness** and **Spread** on Home for the overall level.

## Running light

Press **F11**, then **R** to cycle through **Rim**, **Ribbon**, **Both** and **Off**. The Run button in the full-screen controls does the same. Rim sends a bright head and fading trail around the selected edges. Ribbon sweeps a curved line across the picture behind the lyrics. Both is the default. **E** switches all lighting off or on. Run Off keeps the ordinary edge glow.

The player draws the light across scenes, even without artwork, playback metadata or a video capture. **Only light up during playback** still applies. Motion follows the Windows animation setting. Music changes the speed and intensity. Screen sync continues to drive the underlying desktop glow independently. For an always-moving desktop border outside the player, enable **Customize → Effects → Continuous desktop sweep**. The [browser demo](https://deepsoul-173.github.io/Rimlight/) has the path controls under **Effects**.

**Beat running light** sends a highlight around the perimeter. It responds to sudden rises in the playback mix, so percussion, speech or other loud sounds may trigger it. Adjust travel speed, trail width and highlight strength under **Effects**. Reverse direction or change beat sensitivity under **Motion**. Try **Test glow** with running light enabled to preview the effect without playing audio.

This is an on-screen effect. No HDMI box, bridge or physical lights are needed. Rimlight analyzes a 128 × 80 color grid from the selected source in memory. It never writes screen samples to disk or sends them online. Screen sync stays active over ordinary full-screen video. Exclusive display modes and protected content can block capture or overlays.

## Full-screen player

![Windows Night layout with example track, timed lyrics and animated lines](docs/night.png)

- **Night** centers a clock and two lyric cards. Switch **Layout** to see album art and lyrics side by side.
- Move the pointer to show controls. **E** switches edge lighting independently of the music visuals. **Space** plays or pauses. **Esc** or **F11** closes the player.
- Choose **Aurora** for animated ribbons, **Pulse** for audio-reactive bars, **Dark** for a black background or **GIF / video** for a local loop. Videos are muted. Use an animated GIF or a Windows-supported MP4, M4V or WMV file. H.264 MP4 is recommended. The selected file path is saved locally.
- Press **V** or choose **Auto video** to look up a song-specific YouTube video beside the lyrics. Keep **Auto video** enabled in Lyrics & video. The video starts muted while your song plays and responds to pause, resume and large seeks. Intros, ads and different edits can affect alignment. Select another scene to close the embedded player. The selected scene also applies when the idle timer opens the player.
- Cycle **Word sync**, **Line sync** and **Clock**. Supported Lyricsfile word timestamps drive real word highlights. Without them, estimated highlights divide each timed line by word length and display *Estimated words*. Use line sync for exact line timing. Untimed lyrics scroll manually.
- The idle timer uses a playing Windows media session. It skips other full-screen windows on the target monitor. In all-displays mode, the player uses the primary screen. This view is part of the unlocked desktop. Windows lock, screen-off and sleep policies still apply.

## Compact player and adaptive artwork

Press **F11**, then **P** for the compact player. Click the cover to open Constellation. The background comes into focus as the words light up. Click the small cover at the bottom right to return. **Cover** or **A** also expands the image behind the regular player. In Constellation, **A** switches between artwork and the original dark sky.

![Compact player with sample artwork and playback controls](docs/compact.png)

Under **Customize → Effects**, scroll to **Constellation**. Adjust **Cover brightness** and **Smoke** independently. Set smoke to zero to release its drawing surface. The running light follows the cover palette when the artwork backdrop is visible.

**Upscale small covers** uses local bicubic interpolation on the full-screen backdrop. The app preserves source detail up to 2,048 pixels on the long side. Smaller images can grow up to 4×, capped at the display width and 2,048 pixels (1,152 on battery or in saver mode). It runs once when preparing each image and cancels stale work when a track changes. Enlarging an image smooths edges but cannot restore missing detail. Set **Lyric blur** to zero for a sharp image behind Constellation. Compact keeps its intentionally soft backdrop and sharp center cover.

Rimlight uses the current player's image first. **Find missing covers online** is off by default. Turn it on for automatic matching when artwork is missing or the player supplied a wide thumbnail. In Cover or artwork-backed Constellation, including idle playback, the app sends the song title and artist to Wikidata and may try [MusicBrainz](https://musicbrainz.org/doc/MusicBrainz_API/Search). The [Cover Art Archive](https://musicbrainz.org/doc/Cover_Art_Archive/API) and Internet Archive serve the front cover by release group ID. Rimlight requests the 1,200-pixel version first and falls back to the 500-pixel version. Matching depends on available metadata. The original image or a gradient stays visible if a lookup fails. These images stay in memory and belong to their respective rights holders.

## Constellation

Press **C** in full screen or select **Constellation**. The current lyric word becomes a star and a trail connects the preceding words. In **Effects**, choose Gold, Spectrum, Album or your current Palette. Adjust the trail from one to seven words, star glow and color speed. **Shift with music and words** follows playback time, word position and audio peaks. Turn it off for fixed colors. Without a cover backdrop, the edges follow the stars unless Screen sync is active. **E** still switches lighting independently. Press **C** again to restore the previous player. The clock and track title remain visible when no timed lyrics are available.

![Constellation layout with synthetic sample lyrics](docs/cover-stars.png)

## Battery and memory

Smoke uses a reusable 384 × 216 surface and stops animating during pause. When unplugged, Rimlight lowers animation and capture rates. To use this profile while plugged in, turn on **Customize → Motion → Always use battery saver**. Screen sync slows down for unchanged pictures. Turning off edge lighting releases the drawing buffers. Audio analysis stops when idle modes do not need it. Locking or turning off the display suspends rendering. The compact panel uses software rendering and the full-screen player allows GPU acceleration. High-resolution video and animated images can use more resources.

## Customize

![Rimlight six-color controls](docs/panel.png) ![Effects settings](docs/effects.png)

Turn on **Six-color lighting** and edit any of the six chips in **Effects**. This changes the panel preview, Music sync, Drift, Static, Aurora and Pulse. The same six colors are available to Constellation under Spectrum. Choosing a two-color preset or single color switches the main lighting back.

| Location | Controls |
| --- | --- |
| Home | Master switch, test pulse, playback controls when available, motion mode, palette, brightness, halo spread, display and lyrics |
| Customize → Edges | Enable any combination of top, right, bottom and left. Set rim width, spread, softness and brightness. Hide during full-screen activity or light up only during playback. |
| Customize → Colors | Album art, Nebula, Lagoon, Sunset, Orchid, Citrus and Custom. Use color pickers or enter two hex values and choose Apply. Swap, use a single color, rotate the gradient or repeat it up to five times around the screen. |
| Customize → Motion | Set speed, direction, beat sensitivity, pulse depth and smoothing. Set speed to zero to pulse without movement. |
| Customize → Effects | Screen sampling and boost, adaptive intensity and depth, beat trail, six editable colors, Constellation themes and local GIF/video tint. Scroll to see all controls. |
| Customize → Guide | Read the feature guide. Reset defaults restores lighting, display and timing preferences. The online switches keep their current values. |
| Display menu | Choose the primary display, a specific monitor or all displays. A missing monitor falls back to primary. Widths scale with display DPI. |
| Lyrics & video | Follow synced lines, open a video, or load a local UTF-8 .lrc file with timestamps such as `[00:12.50]First line`. A positive offset displays lyrics earlier. Seek ±15 seconds when supported. |

Edits to Album art go into Custom so future tracks can keep supplying their own colors. Other presets can be edited and restored individually. Without artwork, Album art uses cyan and pink. In Music sync, brightness sets the starting level for the pulse response. Set pulse depth to zero for steady brightness.

## Automatic lyrics and video

**Auto lyrics** searches [LRCLIB](https://lrclib.net/docs) by title and artist. The [server source](https://github.com/tranxuanthang/lrclib) uses the MIT license. Anonymous requests are free and rate limited. No key is needed. The app compares artist, title and available duration locally. It favors timestamped versions, follows the Windows playback timeline and highlights the current line. Pausing, resuming or seeking updates the highlight as soon as the media player reports its new timeline. Untimed lyrics and tracks without usable playback timing are shown as scrollable text. **Open LRC** replaces the automatic result for this track. **Retry** refreshes enabled lookups.

**Auto video** searches [Wikidata](https://www.wikidata.org/wiki/Property:P6718) by song and performer, including artist aliases. It looks for explicitly linked music videos with YouTube IDs. Community data cannot guarantee official uploader status, availability in your region or coverage for every song. **Watch video** opens the matched video in your default browser from the beginning. **Search YouTube** is a manual fallback when a direct match is missing or unavailable. When using the external browser, pause your song first to avoid overlapping audio. The separate full-screen **Auto video** scene uses the [YouTube embedded player](https://developers.google.com/youtube/iframe_api_reference). When the music video is unavailable or embedding is blocked, use the browser button. Automatic selection never substitutes unrelated videos or local GIFs. Rimlight does not save video files.

## Privacy and compatibility

Auto lyrics and Auto video default to on. Online cover matching is a separate opt-in under Effects. Lookups run when **Lyrics & video** is visible. The full-screen player, including automatic idle playback, also requests lyrics unless the clock style, compact player or offline mode is active. The current Windows media session can include browser videos. LRCLIB and Wikidata receive the title and artist for enabled lookups. Each service also sees normal network information such as the client IP address. Disable all three switches for local use. Current matches are cached in memory. Opening a video or search connects your browser to YouTube. Choosing the full-screen Auto video scene also enables video lookup in full screen, including on idle. A match loads YouTube in a WebView2 profile under `%LOCALAPPDATA%\Rimlight\Video`. This external service can store browser data there. See [YouTube Terms](https://www.youtube.com/t/terms) and [Google Privacy Policy](https://policies.google.com/privacy). Switch scenes to end embedded playback. No personal contact is included in requests. The app identifies itself using this GitHub project URL. If you publish a fork, update the User-Agent in Online.cs with your project homepage or contact per [LRCLIB's client requirements](https://lrclib.net/docs).

Rimlight requires no account, payment or microphone. It does not record audio files. It analyzes the Windows default playback mix in memory, including browser sounds, notifications and games. Settings are stored in `%LOCALAPPDATA%\Rimlight\settings.json`. No startup task is installed. To remove the app, quit it and delete its files. You can also remove the settings folder to erase preferences.

Track details, cover art, skip, pause, seek and lyric timing depend on what each player publishes through Windows media controls. Players that omit the song title or artist may require a local lyric file. Protected audio may not be accessible to loopback capture. Exclusive full-screen apps may cover the glow. If the light is missing, check the selected display, brightness, playback-only mode and full-screen option.

## Build and check

Quit any running copy in the same folder first. From a normal 64-bit Windows command prompt in the project folder, run these commands.

```bat
build.cmd
check.cmd
```

The build uses Windows' .NET Framework C# compiler, WPF, Windows Forms, Windows metadata and the included icon. The included webview.ps1 downloads a SHA-256 pinned Microsoft.Web.WebView2 package from NuGet on first build. The ZIP includes its x64 loader, managed bindings, license and notices. Rimlight source is MIT licensed. WebView2 and YouTube have separate terms. No paid developer tools or API keys are required. The optional icon generator is in `assets/make-icon.ps1`. The portable executable is unsigned.

The check command briefly displays synthetic test windows to verify crop isolation, resizing, minimizing and restoring. It creates panel screenshots and a log under `test-output`. It tests synthetic tone response, lyric parsing, palette extraction, settings behavior, motion modes and all 15 edge combinations. It also opens the default audio output and Windows media session API. Run it in a regular desktop session. Exit code 2 indicates that a Windows integration was unavailable. The checks do not issue playback commands or send current track data. For an additional video test, run `bin\Rimlight.exe --check --test-video "path-to-local.mp4"` from a writable folder with a short clip under three seconds. It must finish two silent loops within nine seconds. To test the live services separately, run `bin\Rimlight.exe --check-online` from the project folder. This requests a fixed public sample song, checks a cover match, timed lines and the expected music video ID and writes check.log in the current folder. Add `--check-embed` to initialize the muted embedded player without autoplay and verify its disposal.

## Source map

- **App.cs** coordinates the panel, tray, timing, screen selection and playback.
- **RunningLight.cs** draws the full-screen perimeter and ribbon. **CoverScale.cs** handles background artwork upscaling.
- **Customize.cs**, **Panel.xaml** and **Artwork.cs** implement the interface and procedural artwork.
- **Glow.cs** draws layered Windows strips with premultiplied transparency.
- **Audio.cs** reads WASAPI loopback and estimates bass and transient levels.
- **Media.cs** reads the current Windows media session and extracts cover colors.
- **Online.cs** implements rate-limited service calls and track matching.
- **Player.cs** coordinates automatic requests, lyric highlighting and video links.
- **Settings.cs** handles preferences and local lyric timestamps.
- **Stage.cs**, **Stage.xaml** and **Visuals.cs** handle the idle timer, layouts and backgrounds.
- **VideoFinder.cs** identifies candidate players and **VideoRegion.cs** estimates the active video rectangle from successive frames.
- **CaptureSource.cs**, **Sources.cs** and **WindowFrames.cs** select the desktop area or window and scale each captured video crop for analysis.
- **ScreenColors.cs**, **Words.cs** and **Power.cs** handle screen sampling, word timing and display power events.
- **Clip.cs** and **Embed.html** host the optional YouTube player. **Effects.cs** handles multicolor interpolation and the beat runner.
- **Checks.cs** runs the checks and renders sample screens.
