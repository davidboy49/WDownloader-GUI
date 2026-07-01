# Dowloader

Dowloader is a native Windows WPF video download manager prototype built around `yt-dlp` and `ffmpeg`.

## Current capabilities

- Bulk URL intake from pasted text.
- Drag-and-drop intake for text, `.txt`, and `.csv` link files.
- Import and export plain link lists for bulk batches.
- Metadata fetch using `yt-dlp --dump-json`.
- Thumbnail, title, platform, duration, and estimated file-size preview.
- Local thumbnail cache in `%LOCALAPPDATA%\Dowloader\thumbnails`.
- Thumbnail cache retention is capped to the most recent 1,000 image files.
- Duration limit before download starts.
- Optional estimated per-video file-size limit before download starts.
- Preferred quality selection: best, 1080p, 720p, 480p, or audio-only.
- Optional per-download MB/s speed limit to reduce network overload during bulk runs.
- Configurable minimum free-space preflight guard for bulk download runs.
- Optional `yt-dlp` download archive caching to skip previously completed media across sessions.
- Optional Netscape `cookies.txt` file for sites that require signed-in browser cookies.
- Output folder selection.
- Output folder open action.
- Queue states for ready, skipped, downloading, paused, stopped, completed, and failed.
- Queue restore across app restarts.
- Queue summary counts for total, queued, ready, active, completed, failed, and skipped items.
- Queue summary estimated total size for items with metadata size estimates.
- Search and status filters for large queues.
- Downloaded output path tracking with open-file and open-folder actions.
- Start, pause, stop, and retry-by-starting-again behavior.
- Preflight checks for writable output folder and required tools before downloads start.
- Preflight checks for output drive free space.
- Preflight checks for configured cookies file existence.
- Settings normalization for duration, concurrency, cache hours, quality, and speed limits.
- Settings backup and corrupt-settings quarantine for safer recovery.
- Selected-item remove, copy URL, and open source URL actions.
- Clear finished and clear stopped queue actions.
- Controlled concurrent downloads.
- Metadata cache in `%LOCALAPPDATA%\Dowloader` to reduce repeated extractor calls.
- Metadata cache retention is capped to the most recent 1,000 entries.
- Download event log in `%LOCALAPPDATA%\Dowloader\download-events.jsonl`.
- Download event log rotates at 5 MB to `download-events.previous.jsonl`.
- Download archive in `%LOCALAPPDATA%\Dowloader\download-archive.txt`.
- Throttled passive queue persistence to reduce disk writes during progress updates.
- Diagnostics export bundle for settings, queue, cache, and event logs.
- Metadata request throttling to reduce extractor overload.
- Metadata fetch cancellation when stopping large batches.
- Window shutdown cancels metadata work, stops active downloads, and saves queue state.
- UI command re-entry guard to prevent overlapping fetch/start/update runs.
- Playlist expansion is disabled by default and must be explicitly enabled.
- Tool health check for local `yt-dlp` and `ffmpeg`.
- Download arguments pass bundled/local `ffmpeg` location explicitly to `yt-dlp`.
- Controlled `yt-dlp -U` update action from the GUI.
- Filename template grouped by extractor/platform.

## Requirements

- Windows
- .NET 8 SDK or runtime for development
- `yt-dlp.exe` and `ffmpeg.exe` in the app `Tools` folder, or available on `PATH`

## Run

```powershell
$env:DOTNET_CLI_HOME=(Resolve-Path .dotnet-home).Path
dotnet run --project Dowloader.App.csproj
```

## Verify

```powershell
dotnet build Dowloader.App.csproj --configfile NuGet.Config
dotnet run --project Tests/Dowloader.Tests.csproj --configfile NuGet.Config
```

## Publish

```powershell
.\publish.ps1
```

The publish script builds the app, runs the lightweight regression checks, and creates a Windows x64 folder under `artifacts\publish\Dowloader`.

The publish folder also includes release metadata:

- `VERSION.txt`
- `RELEASE-MANIFEST.txt`
- `SHA256SUMS.txt`

Verify a file checksum with:

```powershell
Get-FileHash -Algorithm SHA256 artifacts\publish\Dowloader\Dowloader.exe
```

By default the script creates a framework-dependent Windows x64 publish folder, which requires the .NET Desktop Runtime on the target machine. For a self-contained build, use:

```powershell
.\publish.ps1 -SelfContained
```

Self-contained publishing may require .NET runtime packs from NuGet if they are not already installed locally.

For a distributable build, place these files before publishing:

```text
Tools\yt-dlp.exe
Tools\ffmpeg.exe
```

Dowloader prefers the bundled `Tools` binaries at runtime. If they are absent, it falls back to `PATH`. Record source URLs, versions, checksums, and licenses for any third-party binaries used in a release.

## Architecture

- `MainWindow.xaml` and `MainWindow.xaml.cs`: WPF download manager UI.
- `Services/DownloadManager.cs`: queue state, metadata throttling, pause/stop/retry coordination.
- `Services/YtDlpService.cs`: process execution, metadata extraction, progress parsing, and tool updates.
- `Services/EngineLocator.cs`: bundled-tool-first resolution with PATH fallback.
- `Services/MetadataCache.cs`: local metadata cache in `%LOCALAPPDATA%\Dowloader`.
- `Services/ThumbnailCache.cs`: local thumbnail cache used by queue previews.
- `Services/QueueStore.cs`: queue snapshot persistence.
- `Services/DownloadEventLog.cs`: append-only status event log.
- `Services/DiagnosticsExporter.cs`: support bundle export for app diagnostics.
- `Tests/Program.cs`: no-dependency regression checks for core non-UI behavior.

## Notes

Only download content you own, have permission to download, or are legally allowed to archive. The app does not implement DRM bypassing.
