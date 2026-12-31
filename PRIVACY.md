# Privacy

AfterGlow has no account, analytics, telemetry, ads or update checker, and its developer receives nothing from the app. It does contact third-party services to find lyrics and album covers. **For Spotify songs, those lookups are on by default.**

## What leaves your PC

Every service below also sees your IP address, as with any web request.

| Service | Receives | When | How to turn it off |
|---|---|---|---|
| [LyricsDB](https://github.com/Anson10124/LyricsDB) | Song title, artist, duration | A Spotify song plays | **Lyrics → Spotify lyrics → Local files only** |
| [Better Lyrics](https://docs.betterlyrics.org/) | Song title, artist, album, duration | LyricsDB has no word-timed match | Same setting |
| [MusicBrainz](https://musicbrainz.org/) | Artist, and album or song title | The Spotify cover is small | **Preferences → Find HD Spotify covers** |
| [Cover Art Archive](https://coverartarchive.org/) and Internet Archive | The release being fetched | MusicBrainz finds a match | Same setting |
| [TheAudioDB](https://www.theaudiodb.com/) | Artist and album | No cover was found above | Same setting |
| [LRCLIB](https://lrclib.net/) | Song title, artist, album, duration, and the contact you enter | Off until you turn it on | **Lyrics → Configure LRCLIB** |

**Local files only** also turns off the cover search. AfterGlow never sends audio, artwork, your Spotify login or your files.

## What stays on your PC

- **Sound** is analyzed in memory to move the lights. It is never recorded or saved, and the microphone is not used.
- **Spotify video in Cinema** is a live Windows thumbnail of your Spotify window. AfterGlow cannot read or save the picture. It saves only the position of the area you chose.
- **Hide lyrics while working** reads the time of your last input from Windows. It does not see which keys you press.
- **Settings** are in `%LOCALAPPDATA%\Afterglow\settings.json`. They hold your preferences, per-song timing, display and audio device IDs, and your LRCLIB contact if you entered one. Place labels are saved with the song's title and artist.
- **Imported lyrics** are copied to the same folder, under a file name that does not show the song.

To erase everything, exit AfterGlow from the tray and delete `%LOCALAPPDATA%\Afterglow`.

## Sharing a bug report

**Preferences → Diagnostics → Copy redacted report** leaves out song titles, device names and your contact. Don't post `settings.json`, because it can contain all of the above.
