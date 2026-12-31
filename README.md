# AfterGlow

AfterGlow lights the edges of your Windows screen in the colors of the album you're playing, and shows the lyrics in time with the song. It works with the Spotify and Apple Music desktop apps, needs no account or API key, and is free and open source.

![AfterGlow in Cinema view, with lyrics over the sample album cover and a glow around the screen](docs/images/cinema.png)

**[Download the latest version](https://github.com/prathamjain671/AfterGlow/releases/latest)** · [User guide](docs/guide.md) · [Privacy](PRIVACY.md)

## What it does

- **Edge lighting** that takes its colors from the album cover and moves with the beat. Clicks pass straight through it.
- **Synced lyrics** for Spotify, found automatically. There are ten styles, from chat bubbles to star charts. You can also import your own lyric files.
- **Cinema**, a full-screen view with the cover or the video playing in your Spotify window.
- **Hides while you work.** Desktop lyrics fade when you type or move the mouse, then return.
- **Multiple displays**, with separate settings for each one.
- **ASUS laptop lighting.** The keyboard and light bar can follow the music on supported models.

| Conversation | Star Chart | Icon Lens |
|---|---|---|
| ![Lyrics as chat bubbles](docs/images/conversation.png) | ![Lyrics as linked stars](docs/images/star-chart.png) | ![Lyrics as a rolling stack of words](docs/images/icon-lens.png) |

The images use AfterGlow's built-in sample song and artwork.

## Install

You need a 64-bit (x64) PC with Windows 11. You don't need to install .NET.

1. Download `AfterGlow-…-win-x64.zip` from the [latest release](https://github.com/prathamjain671/AfterGlow/releases/latest).
2. Right-click the ZIP, choose **Extract All**, and open the `AfterGlow` folder.
3. Run `AfterGlow.exe`. The first start can take a few seconds.

**Windows may show a "Windows protected your PC" warning**, because the app isn't code-signed. To check your download first, run this in PowerShell and compare the result with the `.sha256` file on the release page:

```powershell
Get-FileHash .\AfterGlow-1.6.1-win-x64.zip
```

If they match, choose **More info → Run anyway**. You can also [build it yourself](#build-from-source).

Windows 10 (version 2004 or later) may work but hasn't been tested. There, the lights can't listen to just your music app. Set **Preferences → Capture mode** to **All sound on this output** instead.

## First steps

1. Play a song in the Spotify or Apple Music desktop app. The web players aren't supported.
2. In AfterGlow, choose **Use live music**. To look around without music, choose **Try preview**.
3. Pick a lyric style and choose **Select**.
4. Close the window. AfterGlow keeps running in the tray, next to the clock. Double-click its icon to open it again, or right-click it and choose **Exit** to quit.

| Shortcut | Action |
|---|---|
| Ctrl + Alt + Shift + H | Hide or restore everything |
| Ctrl + Alt + Shift + L | Lyrics on or off |
| Ctrl + Alt + Shift + G | Lighting on or off |
| Ctrl + Alt + Shift + F | Open Cinema |
| Esc | Close Cinema |

You can change these in **Preferences → Shortcuts**.

## Privacy

AfterGlow has no telemetry and never sends audio. **To find Spotify lyrics and covers, it sends the song's title, artist, album and duration to public services by default.** To stop this, choose **Lyrics → Spotify lyrics → Local files only**. [PRIVACY.md](PRIVACY.md) lists every service and what it receives.

## Troubleshooting

| Problem | Try this |
|---|---|
| No lyrics | Not every song has synced lyrics. Choose **Lyrics → Retry**, or import a file. Apple Music needs a file or [LRCLIB](docs/guide.md#lyrics-for-apple-music). |
| Lyrics are early or late | Move **Lyrics → Song advance**. For Bluetooth delay, use **Output advance** and **Remember for this output**. |
| Lights don't react to the music | Check **Preferences → Capture mode** and **Output**. |
| Nothing shows over a game | Exclusive full-screen games can block overlays. Try borderless mode. |
| The app won't start properly | Exit it from the tray, then run `AfterGlow.exe --safe-mode`. Your settings are left alone. |

Still stuck? [Open an issue](https://github.com/prathamjain671/AfterGlow/issues) and paste the text from **Preferences → Diagnostics → Copy redacted report**.

## Uninstall

Exit AfterGlow from the tray and delete its folder. To remove your settings too, delete `%LOCALAPPDATA%\Afterglow`.

## Build from source

You need Windows and the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0), version 10.0.400 or later.

```powershell
git clone https://github.com/prathamjain671/AfterGlow.git
cd AfterGlow
powershell -ExecutionPolicy Bypass -File scripts\build.ps1
.\src\Afterglow.App\bin\Release\net10.0-windows10.0.19041.0\AfterGlow.exe
```

[CONTRIBUTING.md](CONTRIBUTING.md) covers the tests, the code layout and making a release.

## License

AfterGlow is under the [MIT License](LICENSE). The libraries it uses are listed in [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).

AfterGlow is an independent project. It isn't affiliated with or endorsed by Spotify, Apple, ASUS, Microsoft or the lyric and artwork services it uses. Lyrics and covers belong to their owners.
