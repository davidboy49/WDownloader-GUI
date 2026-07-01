# Bundled tools

Place release binaries here when preparing a distributable build:

- `yt-dlp.exe`
- `ffmpeg.exe`

The app prefers binaries in this folder at runtime. If they are missing, it falls back to tools available on `PATH`.

Do not commit downloaded third-party binaries unless the release process explicitly records their source URL, version, checksum, and license.
