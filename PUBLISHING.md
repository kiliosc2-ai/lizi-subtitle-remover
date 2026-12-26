# 发布步骤（GitHub）

本文说明如何把「栗子去字幕」发布到 GitHub。仓库与发布包都已在本机准备好，你只需要在浏览器里点完成最后几步。

## 已准备好的两个文件夹

| 路径 | 用途 | 大小 |
|---|---|---|
| `D:\栗子去字幕-github` | **源码仓库**（要推到 GitHub 的内容：源码、README、LICENSE、截图、打包脚本） | 约 2 MB |
| `D:\栗子去字幕-release` | **Release 附件**（完整运行目录的压缩包 / 分卷、`merge-parts.ps1`、`SHA256SUMS.txt`） | 见文件夹 |

> 不要试图把 `D:\栗子去字幕` 整个文件夹直接传到源码仓库：里面包含一个约 5 GB 的 Python 运行时和 450 MB 模型，超过 GitHub 的仓库与单文件限制。源码进仓库、完整包走 Releases，这是正确做法。

## 第一步：创建仓库

1. 用 Edge 打开 <https://github.com/new>（已登录 `kiliosc2-ai`）。
2. Repository name 填 **`lizi-subtitle-remover`**（推荐，README 里的相对链接会自动生效；也可以用 `栗子去字幕`，但英文地址更利于别人搜索）。
3. Description 填：

   ```
   栗子去字幕 — Windows 本地视频字幕去除工具：软字幕无损移除 + 硬字幕 AI 修复（LaMa / STTN / ProPainter）
   ```

4. 选择 **Public**。
5. **不要**勾选 Add a README / .gitignore / license（仓库里已经有）。
6. 点击 **Create repository**。

## 第二步：上传源码（二选一）

### 方式 A：网页上传（最省事）

1. 打开刚创建的仓库，点 **Add file → Upload files**。
2. 打开资源管理器进入 `D:\栗子去字幕-github`，全选其中的内容（`src`、`tests`、`vendor`、`docs`、`tools`、所有 `.md`、`.gitignore`、`LICENSE`、`config.json`、`build.ps1`、`使用说明.txt`）拖进上传区域。
3. 等待上传完成，底部 Commit changes 填 `Initial commit`，点 **Commit changes**。

> 网页上传一次最多 100 个文件、单文件 25 MB。本仓库共约 94 个文件、约 2 MB，一次能传完。

### 方式 B：Git 推送（适合以后更新）

在 PowerShell 7 里：

```powershell
cd D:\栗子去字幕-github
git remote add origin https://github.com/kiliosc2-ai/lizi-subtitle-remover.git
git push -u origin main
```

首次推送会弹出 GitHub 登录窗口（浏览器授权），登录 `kiliosc2-ai` 即可。
本机已生成过一次本地提交（`main` 分支）。

> 如果提示远端已有内容，先执行 `git pull --rebase origin main` 再 push。

## 第三步：创建 Release 并上传附件

1. 打开仓库右侧 **Releases → Create a new release**。
2. **Choose a tag**：输入 `v2.1.3`，选择 “+ Create new tag: v2.1.3 on publish”。
3. **Release title**：

   ```
   栗子去字幕 v2.1.3 · Windows 便携版 / Portable (win64)
   ```

4. **Describe this release**：把下面这段贴进去（中英双语，可自行删改）：

   ```markdown
   ## 栗子去字幕 v2.1.3（Windows 10/11 64 位便携版）

   本地视频字幕去除工具：软字幕无损移除 + 硬字幕 AI 修复（FFmpeg / LaMa / STTN / ProPainter）。完全离线处理，无需安装。

   ### 下载与使用
   1. 下载本页全部附件（`lizi-subtitle-remover-v2.1.3-win64.zip.001`、`.002`…… 以及 `merge-parts.ps1`、`SHA256SUMS.txt`），放到同一文件夹。
   2. 在该文件夹运行：`pwsh -File .\merge-parts.ps1`（会自动合并分卷、校验 SHA256 并解压）。
   3. 解压后双击 `栗子去字幕.exe`。**请保留整个文件夹**（bin / py / models / vendor 缺一不可）。

   ### 系统要求
   - Windows 10 / 11 64 位（系统自带 .NET Framework 4.8）
   - 完整目录约 6 GB 磁盘空间
   - NVIDIA 显卡可选（CUDA 12.8 运行时已内置；无显卡自动回退 CPU）
   - 首次运行外观为出厂默认：深色主题、无壁纸；个人设置保存在 `%LOCALAPPDATA%\ZimuStudio\settings.json`

   ### 许可
   原创代码 MIT；随包的 ProPainter 采用 S-Lab License 1.0（仅限非商业用途），完整包仅限非商业使用。详见仓库 `THIRD_PARTY_NOTICES.md`。

   ---

   ## Lizi Subtitle Remover v2.1.3 (Windows 10/11 x64 portable)

   Local subtitle removal tool: lossless soft-subtitle removal + burned-in subtitle repair (FFmpeg / LaMa / STTN / ProPainter). Fully offline.

   ### Download & run
   1. Download all assets on this page (`lizi-subtitle-remover-v2.1.3-win64.zip.001`, `.002`, ... plus `merge-parts.ps1` and `SHA256SUMS.txt`) into one folder.
   2. In that folder run `pwsh -File .\merge-parts.ps1` — it merges the volumes, verifies SHA256 and extracts the zip.
   3. Run `栗子去字幕.exe` and keep the whole folder (bin / py / models / vendor are required).

   ### Requirements
   - Windows 10 / 11 64-bit (.NET Framework 4.8 built in)
   - About 6 GB of disk space for the extracted folder
   - Optional NVIDIA GPU (CUDA 12.8 runtime bundled; falls back to CPU)
   - Default first-run appearance: dark theme, no wallpaper; personal settings live in `%LOCALAPPDATA%\ZimuStudio\settings.json`

   ### License
   Original code is MIT. Bundled ProPainter uses the S-Lab License 1.0 (non-commercial only), so the full package is for non-commercial use. See `THIRD_PARTY_NOTICES.md`.
   ```

5. **Attach binaries**：把 `D:\栗子去字幕-release` 里的全部附件拖进上传区域：
   - `lizi-subtitle-remover-v2.1.3-win64.zip.001`、`.002`……
   - `merge-parts.ps1`（从 `D:\栗子去字幕-github\tools\merge-parts.ps1` 复制/上传，或直接拖这个文件）
   - `SHA256SUMS.txt`
   - **不要上传** 合并后的完整 `lizi-subtitle-remover-v2.1.3-win64.zip`（它超过 GitHub 单附件 2 GB 限制，上传会失败）。
6. 点击 **Publish release**。

> 本机 `D:\栗子去字幕-release` 中同时保留了合并后的完整 zip（用于本地使用/自测）与分卷；上传时只选分卷、merge 脚本与校验文件。每个分卷 1,992,294,400 字节（约 1.86 GiB），低于 GitHub 的 2 GiB 单附件上限。

## 第四步：发布后检查

1. 仓库首页：README 中英切换链接、4 张截图是否正常显示。
2. About 区域（仓库右侧齿轮）填 Description 与 Topics：

   ```
   windows, video, subtitle-removal, inpainting, lama, sttn, propainter, ffmpeg, wpf, csharp, python
   ```

3. Release 页面：附件数量齐全；在一个**没有设置过的环境/全新用户**下载分卷，运行 `merge-parts.ps1` 能否合并并通过 SHA256。
4. 下载解压后的 `config.json` 应为 `{"bgPath":"","darkMode":true}`，首次打开是默认深色主题、无壁纸。
   （如果在本机测试仍看到你的壁纸，是 `%LOCALAPPDATA%\ZimuStudio\settings.json` 里保存了你的个人设置；这属于正常现象，删掉该文件或点「恢复默认外观」即回到默认。）

## 以后更新版本

1. 改完源码后在 `D:\栗子去字幕-github` 提交并推送（网页上传或 `git add -A; git commit; git push`）。
2. 更新应用目录 `D:\栗子去字幕` 里的 `源码` 与 EXE 后，重新运行打包：

   ```powershell
   pwsh -File D:\栗子去字幕-github\tools\package-release.ps1 `
     -SourceDir "D:\栗子去字幕" -OutDir "D:\栗子去字幕-release" -Version 2.2.0
   ```

3. 新建 `v2.2.0` Release，上传新的分卷、`merge-parts.ps1` 与 `SHA256SUMS.txt`。

## 常见问题

- **GitHub 提示文件超过 25 MB（网页上传）？** 说明把 `bin/`、`py/`、`models/` 或完整 zip 拖进去了。源码仓库里不应该有这些；请只上传 `D:\栗子去字幕-github` 的内容，或用 `git push`。
- **Release 附件上传失败 / 超 2 GB？** 确认上传的是 `.zip.001` 这类分卷，而不是合并后的完整 zip；每个分卷约 1.86 GiB。
- **Git 推送要求身份？** 在仓库里执行 `git config user.name "kiliosc2-ai"` 与 `git config user.email "kiliosc2-ai@users.noreply.github.com"`（本机提交已设置过本地身份）。
- **想换仓库名？** 只需在 GitHub 仓库 Settings 里改名；README 使用的是相对链接，通常无需改动，但 `PUBLISHING.md` 里的命令要同步改成新地址。
- **想换许可证？** 原创代码当前是 MIT（`LICENSE`），可随时替换；但 ProPainter 的非商业限制来自第三方，不能通过改本项目 LICENSE 去掉。
