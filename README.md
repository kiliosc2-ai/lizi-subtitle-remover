# 栗子去字幕 · Lizi Subtitle Remover

> 让画面，回归纯粹。

**栗子去字幕**是一款面向 Windows 10 / 11 的本地视频字幕去除工具：**软字幕（内嵌字幕轨）无损移除**，**硬字幕（烧录进画面的文字）框选修复**。原生 C# / WPF 界面，自带 Python 推理运行时、FFmpeg 与 AI 模型，解压即用。

视频始终留在你的电脑里：不上传、不需要账号、不联网下载模型。

[English](README_EN.md) | 简体中文

| 深色主题 | 浅色主题 |
|:---:|:---:|
| ![深色主题主界面](docs/screenshots/main-dark.png) | ![浅色主题主界面](docs/screenshots/main-light.png) |

---

## 这是什么

栗子去字幕把「去字幕」拆成两件完全不同的事：

- **软字幕**：视频文件里可开关的内嵌字幕轨（SRT/ASS 字幕流）。程序自动检测并直接移除字幕轨，**音视频流无损复制、不重新编码**，速度取决于磁盘读写。
- **硬字幕**：已经烧进画面的文字。在预览画面上拖框圈出字幕区域（最多 16 个区域），程序用 FFmpeg 快速修复、LaMa、STTN 或 ProPainter 等算法逐帧 / 时序重建被遮挡的画面，再编码输出。

硬字幕修复属于「估计与重建」，被文字完全遮住的画面细节无法真实还原，复杂动态背景可能出现模糊或伪影，建议先用「效果对比」与「预览 5 秒」确认效果。

## 核心特性

- **双模式去字幕**：自动判断 / 软字幕无损移除 / 硬字幕修复画面。
- **硬字幕框选**：拖拽框选字幕区域，最多 16 个区域连续叠加；时间轴精确定位，`Delete` 撤销最后一个选区。
- **5 种处理引擎**：快速修复（FFmpeg）、LaMa、裁去底部字幕条、STTN、ProPainter。
- **效果确认**：单帧预览、±0.5 秒微调、效果对比、从当前时间点预览 5 秒。
- **编码控制**：CRF 16 / 20 / 24 三档质量，veryfast / medium / slow 三档速度，可选保留源位深（10bit 使用 HEVC）。
- **GPU 加速**：AI 推理（CUDA）与视频编码（NVIDIA NVENC）可分别开关，自动检测设备并在不可用时回退 CPU。
- **外观与壁纸**：深色 / 浅色 / 跟随 Windows 主题，12 套渐变配色，自定义壁纸（PNG / JPG / BMP / GIF / TIFF），可见度、模糊、遮罩可调。
- **缓存与清理**：一键清理预览片段、对比图片、修复遮罩、运行日志等临时文件，显示可清理空间。
- **安全输出**：先写临时文件并校验尺寸、位深、时长后再交付；不覆盖已有文件，不允许输出到原视频；取消任务会回收整个后台进程树。
- **单实例运行**：重复启动只会唤起已有窗口。
- **完全本地**：不上传视频，不下载额外模型。

## 界面预览

**外观与壁纸**：主题、渐变配色、自定义壁纸与背景模糊 / 遮罩，全部可调，设置自动保存。

![外观与壁纸](docs/screenshots/appearance-wallpaper.png)

**缓存与清理**：显示可清理空间，一键清理临时文件；原视频、导出成品、AI 模型、运行环境、个人壁纸与设置始终保留。

![缓存与清理](docs/screenshots/cache-cleanup.png)

## 处理引擎

| 引擎 | 原理 | 适用场景 | 注意事项 |
|---|---|---|---|
| 快速修复 · FFmpeg | FFmpeg 像素级填补，支持边缘羽化 | 纯色 / 简单背景、小区域 | 复杂背景仍可能留下模糊 |
| AI 修补 · LaMa | 逐帧图像修补（ONNX 模型） | 较小的字幕区域 | GPU 不可用时提示并回退 CPU |
| 裁去底部字幕条 | 从最上方选区开始裁掉画面底部 | 字幕固定在底部的视频 | 会改变视频高度（画面被裁掉） |
| STTN · 时序修复 | 联合邻近帧进行修复 | 持续出现的字幕区域 | 分段处理并保留相邻帧上下文，控制内存 |
| ProPainter · 光流时序修复 | 光流、传播和时序修复结合 | 复杂画面、动态背景 | 占用显存更多；原模型许可仅限非商业用途，详见 [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md) |

> AI 管线（LaMa / STTN / ProPainter）输出 **8bit、平均帧率的恒定帧率视频，不支持 HDR**；可变帧率素材可能改变时间节奏。需要保留 10bit 位深请选择「快速修复」并勾选「保留源位深」。

### 质量与速度

| 输出质量 | CRF |
|---|---|
| 高质量 | 16 |
| 均衡 | 20 |
| 小体积 | 24 |

| 编码速度 | 预设 |
|---|---|
| 快速 | veryfast |
| 均衡 | medium |
| 精细 | slow |

## 下载与安装

**系统要求**

- Windows 10 / 11 64 位（使用系统自带的 .NET Framework 4.8，无需另装）
- 完整运行目录约 6 GB 磁盘空间
- 显卡可选：NVIDIA 显卡可启用 CUDA 推理与 NVENC 编码（运行时已内置 CUDA 12.8）
- 界面语言：简体中文

**下载**

前往本仓库的 [Releases](../../releases) 页面，下载 `v2.1.3` 的 `lizi-subtitle-remover-v2.1.3-win64.zip`。

为了绕过 GitHub 单个附件 2 GB 的限制，完整包会切成分卷 `lizi-subtitle-remover-v2.1.3-win64.zip.001`、`.002`……：

1. 把 Release 中的**全部分卷**以及 `merge-parts.ps1` 下载到同一个文件夹。
2. 在该文件夹运行：

   ```powershell
   pwsh -File .\merge-parts.ps1
   ```

   脚本会按顺序合并分卷，并用 `SHA256SUMS.txt` 校验；校验通过后直接解压 `lizi-subtitle-remover-v2.1.3-win64.zip`。
3. 解压后得到 `栗子去字幕` 文件夹，双击 `栗子去字幕.exe`。

> 请保留整个文件夹：`bin` 是视频引擎，`py` 是 AI 运行环境，`models` 是 AI 模型，`vendor` 是模型代码，**不要只复制 EXE**。首次运行默认外观为「深色主题、无壁纸」；个人设置保存在 `%LOCALAPPDATA%\ZimuStudio\settings.json`，发布包中的 `config.json` 只提供出厂默认值。

## 快速上手

1. 把视频拖进窗口，或点击右上角「导入视频」（`Ctrl+O`），支持 MP4 / MKV / MOV / AVI / WEBM。
2. **选择处理方式**
   - 自动判断：发现内嵌字幕轨就无损移除；否则按硬字幕处理。
   - 软字幕 · 无损移除字幕轨：适用于文件内嵌的可开关字幕轨，不用框选，音视频流无损复制；界面会显示字幕轨数量。
   - 硬字幕 · 修复画面：适用于画面里烧录的文字。
3. **硬字幕框选**：在预览画面上拖框圈住文字，可连续添加最多 16 个区域；用时间轴定位字幕出现的位置；`Delete` 撤销最后一个选区。
4. **选择引擎与质量**：先用「效果对比」查看当前时间点的处理结果，再决定是否处理整段视频。
5. 「预览 5 秒」从当前时间点开始处理，接近片尾时只处理剩余部分。
6. 确认输出路径，点击「开始去字幕」（`Ctrl+Enter`）。
7. 处理完成后点击「打开输出文件夹」找到成品（默认命名为 `原文件名.clean.mp4`，MKV 保留 `.mkv`，重名时自动追加序号）。

**外挂字幕说明**：外挂 SRT / ASS 请在播放器里关闭；本程序只处理文件内嵌字幕轨与画面硬字幕。

## GPU 加速

- 「GPU 加速 AI 推理」控制 LaMa、STTN、ProPainter 的模型计算。
- 「GPU 加速视频编码」控制 NVIDIA NVENC 编码，两者互相独立。
- 「重新检测设备」会执行 CUDA 运算和短帧编码测试，显示实际设备与可用状态。
- 任务状态栏显示实际推理设备；没有可用显卡时显示 CPU。
- 软字幕是无损复制，无需启用 AI 或编码加速。

## 输出与安全

- 支持 MP4 / MKV / MOV 容器；容器不支持原音频编码时请改用 MKV。
- 完整处理时音频直接复制；短片预览会重编码音频，避免中途截取的音画偏移。
- 「保留源位深」对 10bit 素材使用 HEVC，可能较慢。
- 已存在的输出不会覆盖，也不允许把输出路径设为原视频。
- 结果先写入临时文件，通过尺寸、位深、时长等检查后再交付成品。
- 取消任务会回收当前任务的整棵后台进程树，并移除该任务未完成的输出。
- 断电或强杀主程序可能留下 `.partial` 文件，确认没有任务后手动删除即可。
- 关闭正在处理的窗口时会询问是否取消。

## 外观与壁纸

左侧「外观与壁纸」可以：

- 切换界面主题：深色 · 午夜 / 浅色 · 云白 / 跟随 Windows。
- 选择 12 套渐变配色，拖动「背景渐变浓度」调整强弱；配色与深浅模式、壁纸可自由搭配。
- 选择自己的 PNG / JPG / BMP / GIF / TIFF 作为壁纸，调整壁纸可见度、背景模糊（0–40）、背景遮罩（0–90）。
- 移除壁纸、恢复默认外观；头像和壁纸互相独立。
- 开启 / 关闭柔和过渡动画（页面、面板滚动与主题切换）。

壁纸在后台解码并缓存，完整加载后再切换；模糊在固定尺寸的图片上后台计算，拖动模糊滑块不会缩放或移动壁纸。请保留选中的壁纸文件，移动或删除它之后需要重新选择。

## 缓存与清理

左侧「缓存与清理」显示可清理空间与文件数量：

- **会清理**：预览片段、对比图片、修复遮罩、运行日志，以及已记录的断点任务临时输出。
- **始终保留**：原视频、导出成品、AI 模型、运行环境、个人壁纸和设置。
- 清理直接释放磁盘空间，不进入回收站。
- 播放结束自动删除预览片段；日志自动限量保留；处理视频时暂停清理，播放中的文件自动跳过。

## 设置与日志位置

- 设置：`%LOCALAPPDATA%\ZimuStudio\settings.json`
- 日志：`%LOCALAPPDATA%\ZimuStudio\studio.log`
- 预览缓存：`%LOCALAPPDATA%\ZimuStudio\cache`
- 界面内「运行记录」可展开查看日志。

恢复默认外观：在「外观与壁纸」点击「恢复默认外观」，或删除 `%LOCALAPPDATA%\ZimuStudio\settings.json` 后重启程序。

## 常见问题

**Q：字幕轨数量显示 0，但画面有文字？**
点「画面中有文字？切换硬字幕」并框选区域。画面里烧录的字幕无法通过删除字幕轨去掉，外挂 SRT/ASS 也不会被检测为内嵌字幕轨。

**Q：处理完背景模糊或有残影怎么办？**
先缩小框选区域；纯色或简单背景用「快速修复」即可；持续出现的字幕尝试「STTN」；复杂动态画面尝试「ProPainter」（先预览 5 秒确认效果与显存占用）。

**Q：显存不足或处理很慢？**
改用 LaMa / STTN、缩小选区、降低输出质量或关闭 GPU 推理与 NVENC 编码（改走 CPU），并关闭其他占用显卡的程序。

**Q：10bit / HDR 素材怎么处理？**
AI 管线输出 8bit 恒定帧率且不支持 HDR；10bit 素材请选择「快速修复」并勾选「保留源位深」（HEVC 编码）。

**Q：输出文件在哪？会覆盖原视频吗？**
输出到你在界面确认的路径，默认与原视频同目录，命名 `原文件名.clean`；不会覆盖已有文件，也不能把输出路径设为原视频。

**Q：如何彻底卸载？**
删除解压出的程序文件夹，再删除 `%LOCALAPPDATA%\ZimuStudio`（内含设置、日志与预览缓存）。

**Q：需要联网吗？**
不需要。程序不联网、不上传视频、不下载模型，AI 模型与运行时都在本地文件夹里。

## 从源码构建

仓库包含 C# / XAML / WPF 源码、Python 推理脚本、测试脚本与模型调用代码。编译使用 Windows 自带的 .NET Framework 4.8 `csc.exe`，不需要 Visual Studio：

```powershell
# 在仓库根目录（推荐 PowerShell 7）
pwsh -File .\build.ps1
# 输出：dist\栗子去字幕.exe 以及 lama_inpaint.py、gpu_runtime.py、temporal_inpaint.py
```

只编译 EXE 不会包含 FFmpeg、Python 运行时与 AI 模型。要得到可运行的完整目录，需要把 Release 包中的 `bin/`、`py/`、`models/`、`vendor/` 与编译产物放在同一目录（例如 `dist/`），再放入 `config.json` 与 `build.ps1` 复制的 Python 脚本。

### 目录结构

```
栗子去字幕/
├─ 栗子去字幕.exe          # 原生 C# / WPF 桌面程序
├─ config.json             # 首次运行的默认外观（发布包中为默认值）
├─ bin/                    # FFmpeg：ffmpeg.exe / ffprobe.exe / ffplay.exe
├─ py/                     # 便携式 Python 3.11 + PyTorch(CUDA 12.8) + ONNX Runtime GPU + OpenCV
├─ models/                 # LaMa ONNX、STTN、ProPainter 权重
├─ vendor/                 # ProPainter / STTN 模型代码与许可
├─ lama_inpaint.py         # LaMa 推理 worker
├─ temporal_inpaint.py     # STTN / ProPainter 推理 worker
├─ gpu_runtime.py          # GPU 运行时检测
├─ 使用说明.txt            # 随包中文说明
├─ README.md / README_EN.md
└─ docs/screenshots/       # 界面截图
```

源码仓库对应结构：`src/`（C# / XAML / Python 源码）、`tests/`（测试脚本）、`vendor/`、`docs/`、`build.ps1`、`tools/package-release.ps1`（打包脚本）、`tools/merge-parts.ps1`（分卷合并脚本）。

## 许可

- 本项目原创代码以 **MIT License** 发布，见 [LICENSE](LICENSE)。
- 随包附带的第三方组件遵循其各自许可，详见 [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md)。其中 **ProPainter 使用 S-Lab License 1.0（仅限非商业用途）**，因此包含 ProPainter 的完整发行包仅可用于非商业用途；商业使用请联系 ProPainter 原作者取得授权。
- FFmpeg、Python、PyTorch、ONNX Runtime、OpenCV 等二进制/运行时的许可归各自项目所有。

## 作者

- GitHub：[@kiliosc2-ai](https://github.com/kiliosc2-ai)
- 抖音：YZBI_AMV
- 快手：YZBI_amv
- QQ：2104136931

## 致谢

[ProPainter](https://github.com/sczhou/ProPainter)、[STTN](https://github.com/researchmm/STTN)、[LaMa](https://github.com/advimman/lama)、[FFmpeg](https://ffmpeg.org)、[ONNX Runtime](https://onnxruntime.ai)、[PyTorch](https://pytorch.org)、[OpenCV](https://opencv.org)、[.NET](https://dotnet.microsoft.com)。
