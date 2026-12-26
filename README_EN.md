# Lizi Subtitle Remover · 栗子去字幕

> Let the picture return to purity.

**Lizi Subtitle Remover** is a local video subtitle removal tool for Windows 10 / 11: **lossless removal of soft subtitles (embedded subtitle tracks)** and **box-select repair of burned-in (hard) subtitles**. It has a native C# / WPF interface and ships with a portable Python runtime, FFmpeg and AI models — extract and run.

Your videos never leave your computer: no uploads, no accounts, no model downloads.

English | [简体中文](README.md)

| Dark theme | Light theme |
|:---:|:---:|
| ![Dark theme main window](docs/screenshots/main-dark.png) | ![Light theme main window](docs/screenshots/main-light.png) |

---

## What it does

The app treats subtitle removal as two different problems:

- **Soft subtitles**: embedded, toggleable subtitle tracks (SRT/ASS subtitle streams) inside the video file. The program detects and removes the subtitle track directly — **video and audio streams are copied losslessly without re-encoding**.
- **Hard subtitles**: text already burned into the picture. Drag boxes over the subtitle areas in the preview (up to 16 regions) and the app reconstructs the occluded picture with FFmpeg quick repair, LaMa, STTN or ProPainter, then re-encodes the video.

Hard-subtitle repair is estimation and reconstruction: details fully covered by text cannot be truly restored, and busy/dynamic backgrounds may show blur or artifacts. Use **Compare** and **Preview 5 s** first.

## Features

- **Two removal modes**: Auto / soft-subtitle lossless removal / hard-subtitle picture repair.
- **Hard-subtitle box selection**: drag up to 16 regions; timeline for locating subtitles; `Delete` undoes the last box.
- **5 processing engines**: Quick repair (FFmpeg), LaMa, Crop bottom subtitle bar, STTN, ProPainter.
- **Preview tools**: frame preview, ±0.5 s stepping, effect comparison, 5-second preview from the current position.
- **Encoding controls**: quality CRF 16 / 20 / 24, encoding speed veryfast / medium / slow, optional source bit-depth retention (10-bit uses HEVC).
- **GPU acceleration**: AI inference (CUDA) and video encoding (NVIDIA NVENC) toggle independently; device detection falls back to CPU when unavailable.
- **Appearance & wallpaper**: dark / light / follow Windows, 12 gradient color themes, custom wallpaper (PNG / JPG / BMP / GIF / TIFF) with opacity, blur and tint.
- **Cache & cleanup**: one-click cleanup of preview segments, comparison images, repair masks, logs and interrupted-task temp output; shows reclaimable space.
- **Safe output**: writes to a temp file and validates size, bit depth and duration before delivering; never overwrites existing files, refuses to output over the source; cancelling kills the whole background process tree.
- **Single instance**: launching again activates the existing window.
- **Fully offline**: no uploads, no extra model downloads.

## Screenshots

**Appearance & wallpaper**: theme, 12 gradient palettes, custom wallpaper and blur / tint sliders — settings are saved automatically.

![Appearance and wallpaper](docs/screenshots/appearance-wallpaper.png)

**Cache & cleanup**: shows reclaimable space and clears temporary files; source videos, exported results, AI models, runtime, wallpaper and settings are always kept.

![Cache and cleanup](docs/screenshots/cache-cleanup.png)

## Processing engines

| Engine | How it works | Best for | Notes |
|---|---|---|---|
| Quick repair · FFmpeg | Pixel-level fill with edge feathering | Solid / simple backgrounds, small regions | Complex backgrounds may stay blurry |
| AI repair · LaMa | Frame-by-frame image inpainting (ONNX model) | Smaller subtitle regions | Falls back to CPU when GPU is unavailable |
| Crop bottom subtitle bar | Cuts the bottom of the picture from the topmost box | Subtitles fixed at the bottom | Changes the video height (picture is cropped) |
| STTN · temporal repair | Joint repair across neighbouring frames | Persistent subtitle areas | Segmented processing keeps adjacent-frame context to limit memory |
| ProPainter · optical-flow temporal repair | Optical flow + propagation + temporal inpainting | Complex, dynamic scenes | Uses more VRAM; upstream license is **non-commercial** (see [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md)) |

> The AI pipeline (LaMa / STTN / ProPainter) outputs **8-bit constant-frame-rate video and does not support HDR**; variable-frame-rate sources may change timing. To keep 10-bit, use **Quick repair** with **Keep source bit depth**.

### Quality and speed

| Output quality | CRF |
|---|---|
| High | 16 |
| Balanced | 20 |
| Small size | 24 |

| Encoding speed | Preset |
|---|---|
| Fast | veryfast |
| Balanced | medium |
| Fine | slow |

## Download and installation

**Requirements**

- Windows 10 / 11 64-bit (uses the built-in .NET Framework 4.8; nothing else to install)
- About 6 GB of disk space for the full folder
- Optional GPU: an NVIDIA GPU enables CUDA inference and NVENC encoding (CUDA 12.8 runtime is bundled)
- UI language: Simplified Chinese (current version)

**Download**

Open this repository's [Releases](../../releases) page and download `lizi-subtitle-remover-v2.1.3-win64.zip` for `v2.1.3`.

Because GitHub limits each release asset to 2 GB, the complete package is split into volumes `lizi-subtitle-remover-v2.1.3-win64.zip.001`, `.002`, ...:

1. Download **all** volumes plus `merge-parts.ps1` from the Release into one folder.
2. In that folder run:

   ```powershell
   pwsh -File .\merge-parts.ps1
   ```

   The script concatenates the volumes in order, verifies the result against `SHA256SUMS.txt`, and extracts `lizi-subtitle-remover-v2.1.3-win64.zip`.
3. Extract the `栗子去字幕` folder and double-click `栗子去字幕.exe`.

> Keep the whole folder: `bin` holds the video engine, `py` the AI runtime, `models` the AI models, `vendor` the model code — **do not copy the EXE alone**. On first run the appearance is the factory default (dark theme, no wallpaper); personal settings live in `%LOCALAPPDATA%\ZimuStudio\settings.json`, while `config.json` in the package only provides factory defaults.

## Quick start

1. Drag a video into the window or click **Import video** (`Ctrl+O`); MP4 / MKV / MOV / AVI / WEBM are supported.
2. **Choose a processing mode**
   - Auto: removes an embedded subtitle track if present; otherwise works as hard subtitles.
   - Soft subtitles · lossless subtitle-track removal: for embedded, toggleable subtitle tracks; no box selection needed, streams are copied losslessly; the UI shows the number of subtitle tracks.
   - Hard subtitles · repair picture: for text burned into the picture.
3. **Draw boxes** over the subtitle text in the preview; up to 16 regions can be added. Use the timeline to find subtitle timing; `Delete` undoes the last box.
4. **Pick engine and quality**; use **Compare** on the current frame first.
5. **Preview 5 s** processes from the current position; near the end it only processes the remainder.
6. Confirm the output path and click **Start removing subtitles** (`Ctrl+Enter`).
7. Click **Open output folder** when finished. The default name is `original-name.clean.mp4` (`.mkv` stays `.mkv`; duplicates get a numbered suffix).

**External subtitles**: turn off external SRT / ASS in your player. This app handles embedded subtitle tracks and burned-in picture text.

## GPU acceleration

- **GPU AI inference** controls LaMa / STTN / ProPainter model computation.
- **GPU video encoding** controls NVIDIA NVENC; the two switches are independent.
- **Detect devices again** runs a CUDA computation and a short-frame encode test, then shows the real device and availability.
- The task status bar shows the actual inference device; without a usable GPU it shows CPU.
- Soft-subtitle removal is a lossless stream copy and needs neither AI nor encoder acceleration.

## Output and safety

- Containers: MP4 / MKV / MOV. If the container cannot hold the original audio codec, choose MKV.
- Full processing copies audio; short previews re-encode audio to avoid A/V offset.
- **Keep source bit depth** uses HEVC for 10-bit sources and may be slower.
- Existing outputs are never overwritten; the output path cannot be the source video.
- Results are written to a temporary file and validated (size, bit depth, duration) before delivery.
- Cancelling kills the task's whole background process tree and removes its unfinished output.
- Power loss or force-killing the app may leave `.partial` files; delete them manually once no task is running.
- Closing the window during processing asks for confirmation.

## Appearance and wallpaper

Left panel **Appearance & wallpaper**:

- Theme: Dark · Midnight / Light · Cloud / Follow Windows.
- 12 gradient palettes with a background gradient strength slider; freely combined with dark/light mode and wallpaper.
- Custom PNG / JPG / BMP / GIF / TIFF wallpaper with wallpaper opacity, background blur (0–40) and background tint (0–90).
- Remove wallpaper / restore default appearance; avatar and wallpaper are independent.
- Toggle smooth transitions (pages, panels, theme changes).

Wallpaper is decoded and cached in the background and switched in only after loading; blur is computed on a fixed-size image, so dragging the blur slider does not rescale or move the wallpaper. Keep the selected image file — moving or deleting it requires choosing it again.

## Cache and cleanup

Left panel **Cache & cleanup** shows reclaimable space and file count:

- **Cleared**: preview segments, comparison images, repair masks, run logs and recorded temp output of interrupted tasks.
- **Always kept**: source videos, exported results, AI models, runtime, personal wallpaper and settings.
- Cleanup frees disk space directly (files do not go to the recycle bin).
- Preview segments are removed after playback; logs are capped; cleanup pauses while a video is being processed and skips files in use.

## Settings and logs

- Settings: `%LOCALAPPDATA%\ZimuStudio\settings.json`
- Log: `%LOCALAPPDATA%\ZimuStudio\studio.log`
- Preview cache: `%LOCALAPPDATA%\ZimuStudio\cache`
- **Run log** in the UI expands the log panel.

To restore default appearance: use **Restore default appearance** in the panel, or delete `%LOCALAPPDATA%\ZimuStudio\settings.json` and restart.

## FAQ

**Subtitle track count is 0 but there is text on screen?**
Click **Text in the picture? Switch to hard subtitles** and box the area. Burned-in text cannot be removed by deleting a subtitle track, and external SRT/ASS is not detected as an embedded track.

**The repaired background is blurry or ghosted?**
Shrink the box first; solid/simple backgrounds work well with Quick repair; persistent subtitles: try STTN; complex dynamic scenes: try ProPainter (preview 5 s first to check the result and VRAM use).

**Out of VRAM or too slow?**
Switch to LaMa / STTN, shrink the region, lower output quality, or turn off GPU inference and NVENC (use CPU), and close other GPU-heavy programs.

**How to handle 10-bit / HDR sources?**
The AI pipeline outputs 8-bit CFR and does not support HDR; for 10-bit sources use Quick repair with **Keep source bit depth** (HEVC encode).

**Where is the output? Does it overwrite the source?**
It goes to the confirmed output path, by default the source folder with the name `original-name.clean`; existing files are never overwritten and the source cannot be used as output.

**How to uninstall completely?**
Delete the extracted program folder and `%LOCALAPPDATA%\ZimuStudio` (settings, logs and preview cache).

**Does it need internet?**
No. It never uploads videos or downloads models; models and runtime are bundled locally.

## Build from source

The repository contains the C# / XAML / WPF sources, Python inference scripts, test scripts and model-calling code. The build uses the Windows built-in .NET Framework 4.8 `csc.exe` — Visual Studio is not required:

```powershell
# In the repository root (PowerShell 7 recommended)
pwsh -File .\build.ps1
# Output: dist\栗子去字幕.exe plus lama_inpaint.py, gpu_runtime.py, temporal_inpaint.py
```

Building only the EXE does not include FFmpeg, the Python runtime or the AI models. For a runnable folder, put the Release package's `bin/`, `py/`, `models/`, `vendor/` next to the build output (for example in `dist/`), together with `config.json` and the Python scripts copied by `build.ps1`.

### Repository layout

```
栗子去字幕/                 # extracted release folder
├─ 栗子去字幕.exe            # native C# / WPF desktop app
├─ config.json              # factory appearance defaults (defaults in the release package)
├─ bin/                     # FFmpeg: ffmpeg.exe / ffprobe.exe / ffplay.exe
├─ py/                      # portable Python 3.11 + PyTorch (CUDA 12.8) + ONNX Runtime GPU + OpenCV
├─ models/                  # LaMa ONNX, STTN and ProPainter weights
├─ vendor/                  # ProPainter / STTN model code and licenses
├─ lama_inpaint.py          # LaMa inference worker
├─ temporal_inpaint.py      # STTN / ProPainter inference worker
├─ gpu_runtime.py           # GPU runtime detection
├─ 使用说明.txt              # bundled Chinese manual
├─ README.md / README_EN.md
└─ docs/screenshots/        # UI screenshots
```

Source repository layout: `src/` (C# / XAML / Python sources), `tests/` (test scripts), `vendor/`, `docs/`, `build.ps1`, `tools/package-release.ps1` (release packaging) and `tools/merge-parts.ps1` (volume merging).

## License

- The project's original code is released under the **MIT License**; see [LICENSE](LICENSE).
- Bundled third-party components keep their own licenses; see [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md). In particular, **ProPainter is under the S-Lab License 1.0 (non-commercial only)**, so the complete distribution that includes ProPainter is for non-commercial use only; contact the ProPainter authors for commercial licensing.
- FFmpeg, Python, PyTorch, ONNX Runtime, OpenCV and other bundled binaries/runtimes remain under their respective licenses.

## Author

- GitHub: [@kiliosc2-ai](https://github.com/kiliosc2-ai)
- Douyin: YZBI_AMV
- Kuaishou: YZBI_amv
- QQ: 2104136931

## Acknowledgements

[ProPainter](https://github.com/sczhou/ProPainter), [STTN](https://github.com/researchmm/STTN), [LaMa](https://github.com/advimman/lama), [FFmpeg](https://ffmpeg.org), [ONNX Runtime](https://onnxruntime.ai), [PyTorch](https://pytorch.org), [OpenCV](https://opencv.org), [.NET](https://dotnet.microsoft.com).
