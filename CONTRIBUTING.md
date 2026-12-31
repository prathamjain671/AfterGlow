# Contributing to AfterGlow

Bug reports, fixes and new lyric styles are welcome. For a large change, please open an issue first so we can agree on the approach.

## Set up

You need Windows, the .NET 10 SDK (10.0.400 or later) and any editor. Run the scripts from the repository root, for example `powershell -ExecutionPolicy Bypass -File scripts\test.ps1`.

| Script | What it does |
|---|---|
| `scripts\build.ps1` | Restores and builds everything |
| `scripts\test.ps1` | Builds, then runs both test projects |
| `scripts\review.ps1` | Renders every lyric style to `artifacts\review` and checks the results |
| `scripts\benchmark.ps1` | Measures CPU and memory, with overlays on screen for about 7½ minutes. Add `-Quick` for a short run |
| `scripts\publish.ps1` | Tests, then builds the standalone EXE and release ZIP in `artifacts\release` |

The benchmark, review and publish scripts use their own data folder, so they don't change your AfterGlow settings. To run a development build the same way, set `AFTERGLOW_DATA` to an empty folder first.

Two tests are skipped unless you turn them on:

- `AFTERGLOW_MUTED_TEST=1` plays a muted sample through Windows. Close all media apps first.
- `AFTERGLOW_CHECK_SPOTIFY=1` reads the current Spotify song and looks up its lyrics online.

## Code layout

| Project | Contents |
|---|---|
| `src/Afterglow.Core` | Playback clock, lyric parsers and services, cover search, color and beat logic. No Windows code |
| `src/Afterglow.Windows` | Media sessions, audio capture, displays, settings and ASUS lighting |
| `src/Afterglow.App` | The WPF app: windows, tray, lyric styles and edge lighting |
| `tests` | Tests for Core and Windows |

Lyric styles are in `Scenes.cs` and `Chat.cs`. The settings panels are in `Shell.cs`, `Editor.cs` and `Panels.cs`.

## Pull requests

- Run `scripts\test.ps1`. For visual changes, also run `scripts\review.ps1` and include an image.
- Update [PRIVACY.md](PRIVACY.md) if your change sends or stores anything new.
- Don't add real lyrics, album covers or your own `settings.json`. Use the built-in sample song.
- Your contribution will be under the [MIT License](LICENSE).

## Make a release

1. Set `<Version>` in `src/Afterglow.App/Afterglow.App.csproj`, then update `CHANGELOG.md` and `docs/release-notes.md`.
2. Run the **Release** workflow by hand on GitHub for a trial build. Check that the .NET version in `THIRD-PARTY-NOTICES.md` matches the one it used.
3. Push a matching tag, such as `v1.6.1`. GitHub Actions tests, builds and publishes the ZIP with its SHA-256 file.
