# LAFM — Local Media Staging & Rename

Windows desktop app for renaming staged movies and TV episodes before copying them to a NAS with robocopy.

## Requirements

- Windows 10 or later
- [.NET 10 SDK](https://dotnet.microsoft.com/download) (or the SDK matching `TargetFramework` in the projects)
- NAS paths reachable in Explorer (UNC or mapped drive)
- `robocopy` (included with Windows)
- `ffprobe` from [FFmpeg](https://ffmpeg.org/download.html) (optional; detects embedded subtitles inside video files)
- [OpenSubtitles API key](https://www.opensubtitles.com/en/consumers) (optional; required for subtitle download)

## Subtitle download

When a movie or episode is missing subtitles, use **Download subtitles…** to search [OpenSubtitles.com](https://www.opensubtitles.com), pick a result, and save a `.srt` sidecar next to the video file.

1. Open **Settings → Subtitles** and paste your OpenSubtitles API key.
2. Set preferred languages (comma-separated, e.g. `en,nl`).
3. Select a movie or episode with **No subs**, click **Download subtitles…**, choose a result, and confirm.

LAFM searches by file hash first (most accurate), then falls back to title/year or show/season/episode metadata. The pick dialog shows video duration and can check subtitle duration for the **selected row only** (each check uses one download). After download, it compares video duration (via ffprobe) to the subtitle’s last cue and warns if they differ by more than a few minutes.

**OpenSubtitles download limit:** free API keys are limited to about **5 subtitle downloads per 24 hours**. Searching does not count; previewing subtitle duration and saving a file each use one download. If you hit the limit, wait until the quota resets (the app shows the reset time when available).

Downloaded sidecars are renamed and copied to NAS with the rest of the folder.

## Subtitle editor

Fix typos in `.srt` subtitle files without leaving LAFM.

1. Select a movie or episode that has an `.srt` sidecar (colocated or in a subtitle subfolder).
2. Click **Edit subtitles…** in the movie panel, or the **✎** button in the Subs column of an episode or collection row.
3. The editor opens a cue list with index, timestamps (read-only), and editable text.
4. Use **Find / Replace / Replace all** to fix recurring typos. Toggle **Match case** as needed.
5. Misspelled words are underlined in red via Windows spell-check. Select the spell-check language from the dropdown (detected from the file suffix, e.g. `.en.srt` → `en-US`).
6. Press **Ctrl+S** to save, or close the window (you will be prompted if there are unsaved changes).

**Notes:**
- Only `.srt` files can be edited. `.vtt`/`.ass` files are not supported in the editor.
- Files are saved as UTF-8. Legacy encodings (Windows-1252) are detected on load.
- Spell-check red underlines require the Windows language pack for that language to be installed. SRT formatting tags like `<i>` may produce false positives.
- If multiple `.srt` sidecars exist for the same video, use the file dropdown to switch between them.

**Embedded subtitles:** If a video has no `.srt` sidecars but has embedded subtitle streams, clicking **Edit subtitles…** will offer to extract them first. You can also click **Manage embedded subs…** (or the **⚙** button in rows) to directly manage embedded streams:

- **Extract** text-based embedded streams (SRT, ASS, WebVTT, etc.) as `.srt` sidecar files next to the video. Bitmap subtitles (PGS, VobSub) cannot be extracted to `.srt`.
- **Delete** unwanted embedded subtitle streams (e.g. languages you don't speak) by remuxing the video. Video and audio are copied without re-encoding, so quality is preserved and the operation is fast.
- Requires [FFmpeg](https://ffmpeg.org/download.html) (`ffmpeg.exe` on PATH, typically installed alongside `ffprobe`).

## Build and run

```powershell
cd d:\Dev\Projects\lafm
dotnet build
dotnet run --project src/Lafm.App/Lafm.App.csproj
```

## First-time setup

1. Open **Settings** and set:
   - **PC Movies** — local staging folder for films
   - **PC Documentaries** — local staging folder for documentaries
   - **PC Series** — local staging folder for TV
   - **NAS Movies** — destination on the NAS (e.g. `\\nas\media\movies`)
   - **NAS Documentaries** — destination on the NAS (e.g. `\\nas\media\documentaries`)
   - **NAS Shows** — destination on the NAS (e.g. `\\nas\media\shows`)
2. Settings are stored in `%AppData%\Lafm\settings.json`.

## Workflow

### Movies / Documentaries

1. Expand **Movies** or **Documentaries** in the tree and select a film folder.
2. Review the **suggested name** (`Title (year)`). Click token chips to exclude release info (1080p, WEBRip, etc.).
3. Adjust **Year** if needed. A warning appears if year is missing; you can still apply.
4. **Apply rename** — folder and video file (and matching `.srt`/`.nfo` sidecars) are renamed, then the next title in the folder is selected automatically.
5. Select the folder and click **Copy to NAS**. Files are copied and size-verified. Local files are left in place.

Folders still being downloaded (incomplete `.part` / `.!qB` files, or videos locked by another program) show a **busy** badge in the tree and a “Download in progress” panel instead of the rename UI. Use **Check again** after the download finishes.

**Documentaries** also supports multi-episode titles: folders with `S01E01` or bare `E01`/`E02` episode markers open the season rename UI automatically. For edge cases, use **Treat folder as** (Auto / Movie / Series) at the top of the detail panel — the choice applies to that top-level Documentaries folder and is saved in settings.

### Keyboard shortcuts (movies / documentaries)

| Key | Action |
|-----|--------|
| **Ctrl+Enter** | Apply rename and jump to next title |
| **Enter** (tree focused) | Same as Ctrl+Enter |
| **Ctrl+↑ / Ctrl+↓** | Previous / next title without applying |
| **Space** | Toggle focused token (blue outline) |
| **← / →** | Move token focus |
| **1–9** | Toggle token 1–9 |
| **B** | Add/remove focused token from blacklist |
| **F2** | Edit suggested name |
| **Ctrl+R** | Reset name from tokens |
| **Ctrl+Z** | Undo last rename batch |
| **F1** | Open keyboard shortcuts reference |
| **Esc** (in name field) | Focus folder tree |

Press **F1** or use **Shortcuts** in the toolbar for the full cheat sheet.

### Activity log

Renames, copies, subtitle downloads, folder operations, and undo actions are recorded in the **Activity log** (`Activity` in the toolbar or status bar). The log is stored at `%AppData%\Lafm\activity.jsonl` and can be searched and exported from the dialog.

### TV (season bulk)

1. Expand **Series** and select a season folder (with `S01E05`-style files).
2. Set **Show name** (inferred from the first episode).
3. Optionally set per-episode **Episode title** (omitted from the filename when empty).
4. Use **Pin** on rows that should not follow global token rules.
5. **Apply all** — confirms the preview list, renames episodes and normalizes the season folder to `Season 01`.
6. **Copy to NAS** works the same as for movies.

### Undo

**Undo** reverses only the **last** rename batch (movie or season).

## Naming conventions

| Type | Result |
|------|--------|
| Movie folder + file | `Movie Name (year)` |
| Episode file | `Show Name - s01e05.ext` or `Show Name - s01e05 - Episode Title.ext` |
| Season folder | `Season 01` |

## Tests

```powershell
dotnet test
```
