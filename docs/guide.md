# AfterGlow user guide

New here? Start with [Install](../README.md#install) and [First steps](../README.md#first-steps).

## Lighting

**Follow song · light and lyrics** is on by default. It takes one to three colors from the album cover and moves the light with the music. Gray covers get a tint that changes from song to song.

Turn it off to choose your own colors, motion and speed. You can save the result under **Manage presets**. Six presets are included: After Hours, Studio, Sunset, Orbit, Cinema and Quiet.

**Corner radius** matches the glow to your screen, from square at 0 to a wide curve at 100.

### ASUS keyboard and light bar

This section appears when the ASUS Aura SDK is installed, which comes with Aura Sync in Armoury Crate. It is on by default. It was tested on one ROG Strix G16 with a four-zone keyboard, so other models may not work.

Choose **Test lights** for a six-second sweep. AfterGlow takes over the lights while music plays, and gives control back to ASUS when you pause, hide the visuals, lock Windows or exit. Your previous Aura effect may need to be selected again.

## Lyrics

### Lyrics for Spotify

Lyrics load by themselves. AfterGlow asks LyricsDB first and then Better Lyrics. You can pick one of them, or turn both off with **Local files only**. Some songs have timing for each word, some only for each line, and some have none.

### Lyrics for Apple Music

Automatic lyrics are for Spotify only. For Apple Music you can:

- **Import file** for a lyric file you have. It accepts LRC, enhanced LRC, TTML, Lyricsfile YAML and plain text, up to 2 MB.
- **Tap to sync** to time plain lyrics yourself. Choose **Start tapping**, then press Space as each line starts.
- **Configure LRCLIB** to use that free lyrics service. It asks for a project URL or email address, and LRCLIB receives what you enter with every request. It also works as an extra source for Spotify.

### Fix the timing

A positive **Song advance** shows lyrics earlier. **Remember for this recording** keeps the correction for that song. **Output advance** is for speakers or headphones with a delay, such as Bluetooth. The two add together.

### While you work

Desktop lyrics fade when you type, scroll or move the mouse, and return after five seconds. Change the delay or turn this off under **Lyrics → Hide lyrics while working**. The lighting and Cinema stay visible.

## Cinema

Choose **Cinema** or press Ctrl + Alt + Shift + F. Press Esc to close it.

### Show Spotify's video

Cinema can show the Canvas loop or music video that is playing in your Spotify window.

1. In Spotify, open the Now Playing panel so the video is visible. Leave the Spotify window open.
2. In Cinema, select the video icon at the top right, or press **V**.
3. The first time, drag a box around the video.

Press **V** again to go back to the cover. Right-click the icon to choose the area again, for example after moving Spotify's panels.

Cinema shows whatever is in that part of the Spotify window. If you close, minimize or resize Spotify, it goes back to the cover. Some videos may appear black or frozen because Windows can't mirror protected video.

## Displays

Each display has its own background, lyrics, lighting, clock and brightness. Set Windows to **Extend** to use displays separately.

- **Cinema on second screen** opens Cinema on your other display and keeps lyrics off the main one.
- **Paired**, **Stage**, **Reverse** and **Work** are ready-made layouts for two displays.
- **Test layout** shows a layout for 15 seconds before you decide to keep it.
- **Fullscreen exceptions** lists programs that AfterGlow may appear over in full screen.

## Preferences

- **Capture mode** sets what the lights listen to. **Selected player** hears only your music app. **All sound on this output** includes other apps and notifications.
- **Find HD Spotify covers** looks for a sharper cover when Spotify's is small. AfterGlow compares the two on your PC before using it.
- **Reduced motion** calms the animation. AfterGlow also follows the Windows setting.
- **Restore defaults** resets your settings and presets. Imported lyrics stay.

## Command line

Exit AfterGlow from the tray before using these.

| Option | What it does |
|---|---|
| `--tray` | Starts in the tray without opening the window |
| `--demo` | Plays the built-in sample, without a music app or internet |
| `--safe-mode` | Starts with default settings and effects off, and saves nothing |
| `--check-spotify` | Tests the current Spotify song and writes `spotify-check.txt` |
| `--check-video` | Tests the Spotify video view and writes `video-check.txt` |
| `--check-aura` | Tests ASUS lighting and writes `aura-check.txt` |

The reports go to `%LOCALAPPDATA%\Afterglow`.

To keep settings somewhere else, set the `AFTERGLOW_DATA` environment variable to a folder before you start the app.
