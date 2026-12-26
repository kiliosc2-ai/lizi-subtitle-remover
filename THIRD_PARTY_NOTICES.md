# Third-Party Notices / 第三方组件声明

栗子去字幕（Lizi Subtitle Remover）的完整发行包包含下列第三方组件。各组件的版权与许可归其原作者所有，并按其各自许可分发。本仓库原创代码采用 MIT License（见 LICENSE）；但由于随包附带的 ProPainter 采用 S-Lab License 1.0（仅限非商业用途），**包含 ProPainter 的完整发行包仅可用于非商业用途**。商业使用请联系 ProPainter 原作者取得授权。

This project's original code is MIT-licensed (see LICENSE). However, the complete distribution includes ProPainter, which is licensed under the S-Lab License 1.0 (non-commercial only); the full package is therefore for non-commercial use only. Contact the ProPainter authors for commercial licensing.

## ProPainter

- Upstream: https://github.com/sczhou/ProPainter
- License: S-Lab License 1.0 — non-commercial only. Full text: `vendor/ProPainter/LICENSE` (in the release package and in this repository).
- Bundled parts: `vendor/ProPainter/` (model code), `models/propainter/ProPainter.pth`, `models/propainter/raft-things.pth`, `models/propainter/recurrent_flow_completion.pth`, and the ProPainter branch of `temporal_inpaint.py`.
- Commercial inquiries: see the license header in `vendor/ProPainter/LICENSE` (contact the ProPainter authors: Dr. Shangchen Zhou / Prof. Chen Change Loy).

## STTN

- Upstream: https://github.com/researchmm/STTN
- License: MIT. Full text: `vendor/STTN/LICENSE`.
- Bundled parts: `vendor/STTN/` (model code), `models/sttn/sttn.pth`, and the STTN branch of `temporal_inpaint.py`.

## LaMa

- Upstream: https://github.com/advimman/lama
- Bundled part: `models/lama_fp32.onnx` (ONNX export of LaMa used for frame inpainting) and `lama_inpaint.py` (inference worker).
- The LaMa model and its ONNX export remain under the license declared by their upstream projects; see the upstream repositories for details.

## FFmpeg

- Upstream: https://ffmpeg.org (legal information: https://ffmpeg.org/legal.html)
- Bundled parts: `bin/ffmpeg.exe`, `bin/ffprobe.exe`, `bin/ffplay.exe`.
- FFmpeg is a separate project; the bundled binaries are governed by the license of the build used (GPL / LGPL depending on compilation). See the FFmpeg legal page and the binary's `-version` output for configuration details.

## Python runtime and Python packages

- Python 3.11 — PSF License (bundled in `py/`, see `py/LICENSE.txt`)
- PyTorch 2.8.0 (CUDA 12.8) — BSD-3-Clause
- torchvision 0.23.0 (CUDA 12.8) — BSD-3-Clause
- ONNX Runtime GPU 1.22.0 — MIT
- OpenCV (opencv-python-headless) — Apache-2.0
- NumPy, SciPy — BSD-3-Clause
- Pillow — HPND / MIT-CMU
- einops, tqdm — MIT
- colorama — BSD-3-Clause
- networkx — BSD-3-Clause
- sympy — BSD-3-Clause
- protobuf, flatbuffers — BSD-3-Clause / Apache-2.0
- Other transitive dependencies keep their own licenses; see the `.dist-info` metadata under `py/Lib/site-packages/` in the release package.

## .NET Framework 4.8

- The application is built against Windows' built-in .NET Framework 4.8 (Microsoft). No .NET runtime files are redistributed in this repository; users run it with the system component.

## Reporting and updates

If you believe a bundled component is missing an attribution or the information above is inaccurate, please open an issue or contact the author.
