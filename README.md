# 3dmaster-quicklook 🚀

> **免费的 Windows QuickLook 插件：离线、轻量，不用打开重型 CAD，按空格即可预览 STEP / IGES 等模型（OpenCASCADE）**  
> **Free QuickLook plugin for Windows: offline and lightweight — preview STEP / IGES and similar models with the spacebar, without opening a heavy CAD application (OpenCASCADE)**

[🇨🇳 中文介绍](#-为什么做这个项目) | [🇺🇸 English](#-english)

[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)](LICENSE)
[![QuickLook Plugin](https://img.shields.io/badge/QuickLook-Plugin-blue.svg)](https://github.com/QL-Win/QuickLook)
[![Platform](https://img.shields.io/badge/Platform-Windows%2010%20%7C%2011%20(x64)-brightgreen.svg)]()
[![Language](https://img.shields.io/badge/UI-中文%20%7C%20English-informational.svg)]()

> 🧭 **找核心代码？** 解析器、模型数据与 OpenGL 渲染的共享核心已迁移至 **[3dmaster-core](https://github.com/luxp1990/3dmaster-core)**，本仓只保留 QuickLook 宿主外壳（预览窗口、IPC、C# 插件壳），并以 git submodule 引用 core。下载安装包仍在本仓 [Releases](https://github.com/luxp1990/3dmaster-quicklook/releases) 里。
> **Looking for the core code?** The shared core (parsers, model data, OpenGL renderer) now lives in **[3dmaster-core](https://github.com/luxp1990/3dmaster-core)**; this repo keeps only the QuickLook host shell and consumes the core as a git submodule. Downloads remain in this repo's [Releases](https://github.com/luxp1990/3dmaster-quicklook/releases).

> 🤖 **懒得自己手动下载配置？** 直接把下方 **[AI Agent 一键安装 Prompt](#-ai-agent-一键安装-prompt)** 复制发给你的 AI Agent（Antigravity / Claude Code / Cursor / Grok 等），它就能自动下载最新版并帮你完成安装（含微软商店版适配）！
> **Let an AI Agent install it for you:** Copy the **[AI Agent Install Prompt](#-ai-agent-install-prompt)** below and send it to your AI Agent (Antigravity, Claude Code, Cursor, Grok, etc.) to download and install it automatically (including Microsoft Store edition handling)!

---

## 💡 为什么做这个项目？

我是一名**独立 Windows 桌面工具开发者**。在资源管理器里用 **QuickLook** 看模型时，经常碰到这些情况：文件稍大就卡住，而 **STEP / IGES** 往往要先打开整套重型 CAD 才能看一眼。

- 预览稍大一点的 CAD 模型就**软件卡死**或**加载极慢**；
- 只为确认外形或装配，却得启动整套 CAD；
- 看不到内部构造（**没有截面剖切图**）；
- 装配件不能**隐藏单个零件**；
- 模型**丢失原始颜色**，一片白模看不清配合关系。

所以做了免费的 **3dmaster-quicklook**：基于 **OpenCASCADE (OCCT 8.0.0)**，作为 QuickLook 插件在本机**离线、轻量**地预览 **STEP / IGES** 等格式。不用打开重型 CAD，也不把文件送到云端转码。相对启动整套 CAD，这是看一眼模型的轻量做法。

- **即装即用**：直接按照 QuickLook 标准插件方式（双击 `.qlplugin` 或解压便携包）即可安装使用。
- **中英文支持**：界面支持 **中文 / English**，自动跟随 QuickLook / Windows 系统语言。
- **欢迎交流**：如果你在使用中有任何建议、Bug 反馈或功能想法，欢迎在 [Issues](https://github.com/luxp1990/3dmaster-quicklook/issues) 里讨论。

---

## 🌟 核心特性

![3dmaster-quicklook STEP 预览效果](docs/images/preview-heart-stp.jpg)

- ⚡ **空格极速预览不卡死**：采用独立守护进程（`3dmaster-preview`）+ Win32 原生嵌入（`HwndHost`）+ 后台子线程异步解析，大装配体离散计算不阻塞 QuickLook 宿主进程。
- 🛠️ **主要预览格式**（本机离线完成，不用打开重型 CAD）：
  - **STEP / STP** (`.step`, `.stp`)：完整装配体结构树、材质固有色渲染与拓扑实体解析。
  - **IGES / IGS** (`.iges`, `.igs`)：工业曲线曲面高保真缝合与几何特征呈现。
  - **常见 3D 网格**：**glTF / GLB** (`.gltf`, `.glb`)、**3MF** (`.3mf`，支持多色与原型实例化)、**STL** (`.stl`)、**OBJ** (`.obj`)、**PLY** (`.ply`)、**OFF** (`.off`)。

> **附注（不是主打格式）**：仅当本机已经装有 Siemens NX 时，可以尝试对 `.prt` 做本地转码；失败时会很快降级，QuickLook 不会因此崩溃。没有 NX 时，请从 CAD **导出 STEP** 再预览。本项目不提供云端转码。

- 📐 **结构工程级交互视口**：
  - **动态截面剖切 (Section View)**：支持 X / Y / Z 三向平滑拖动剖切，快速查看内部装配关系。
  - **装配体零件树显隐**：支持单个零件独立勾选显隐、右键隔离显示、全显/全隐/反选。
  - **CAD 特征棱线与色彩**：支持材质固有色、顶点色、白模、法线着色切换，清晰勾勒 CAD 特征棱线。
  - **操作手感预设**：支持 **西门子 UG/NX**、**SolidWorks**、**通用模式** 一键切换，附带六向标准视图与正交/透视切换。
- 📦 **离线、绿色自包含**：发行包内置 VC++ 2015-2022、TBB、Qt6 与 OCCT 8.0 运行时。复制到没有安装 CAD 的 Windows 10/11 上，即可离线预览 STEP / IGES，无需联网。

---

## 📥 安装指南

> 前提：先安装好 [QuickLook](https://github.com/QL-Win/QuickLook) 本体（微软商店版或 GitHub 安装版均可）并确认能正常运行；本项目是 QuickLook 的插件，不能独立使用。

### 🤖 AI Agent 一键安装 Prompt

把下面这段话直接复制发送给你的 AI Agent：

```text
请帮我在当前 Windows 电脑上安装或更新 QuickLook 的 3D 预览插件 3dmaster-quicklook（仓库：https://github.com/luxp1990/3dmaster-quicklook）：
1. 不要从源码编译！直接从该仓库 GitHub Releases 获取最新版本的预编译包（`QuickLook.Plugin.ThreeDMaster.qlplugin` 或 `QuickLook.Plugin.ThreeDMaster_Portable.zip`，内含全部 OCCT/Qt6 运行时依赖，`.qlplugin` 本质为 zip 压缩包）。
2. 先检测本机安装的是「微软商店版 QuickLook」还是「非商店版（GitHub 安装版 / 便携版）QuickLook」（可通过 `Get-Process QuickLook` 查看路径是否在 `C:\Program Files\WindowsApps\...` 下，或运行 `Get-AppxPackage *QuickLook*` 确认）。如果 QuickLook 正在运行，安装/覆盖前先停止进程。
3. 按版本区分安装路径与关键避坑：
   - **情况 A：微软商店版（MSIX，如 `21090PaddyXu.QuickLook_*`）**：
     - 用户插件目录位于 `%LOCALAPPDATA%\Packages\<QuickLook包目录>\LocalCache\Roaming\pooi.moe\QuickLook\QuickLook.Plugin\QuickLook.Plugin.ThreeDMaster`（解压到此处，注意不要多套一层同名目录）。
     - **⚠️ 关键避坑（必做，否则会报错 `找不到 TKDESTEP.dll`）**：商店版运行在 MSIX 虚拟文件系统（VFS）下，插件内的 `Assembly.Location` 会被解析为真实路径并不存在的 `%APPDATA%\pooi.moe\QuickLook\QuickLook.Plugin\QuickLook.Plugin.ThreeDMaster`，导致子进程 `3dmaster-preview.exe` 启动时 Windows 加载器找不到同目录的 `TKDESTEP.dll`。**必须**在 `%APPDATA%\pooi.moe\QuickLook\QuickLook.Plugin\QuickLook.Plugin.ThreeDMaster` 创建一个目录联接（Junction，`New-Item -ItemType Junction` 或 `mklink /J`）指向上述 `LocalCache\Roaming\...` 插件目录！
     - 安装完成后通过 `shell:AppsFolder\<PackageFamilyName>!<AppId>`（如 `21090PaddyXu.QuickLook_egxr34yet59cg!Main`）重启 QuickLook。
   - **情况 B：非商店版（GitHub 经典安装版 / 便携版）**：
     - 直接解压到 `<QuickLook程序目录>\QuickLook.Plugin\QuickLook.Plugin.ThreeDMaster`（或 `%APPDATA%\pooi.moe\QuickLook\QuickLook.Plugin\QuickLook.Plugin.ThreeDMaster`），注意不要多套一层同名文件夹。
     - 非商店版没有 MSIX VFS 虚拟化问题，无需创建 Junction，直接重启 `QuickLook.exe` 即可。
4. 安装完成并重启 QuickLook 后，清理临时下载的安装包或缓存文件，并引导我选中一个 `.stp` / `.step` / `.stl` 文件按空格键验证预览效果。
```

### 方式一：一键自动安装（首选推荐）
1. 从 [Release 页面](https://github.com/luxp1990/3dmaster-quicklook/releases) 下载 **`QuickLook.Plugin.ThreeDMaster.qlplugin`**。
2. 确保 QuickLook 正在运行，在资源管理器中选中该 `.qlplugin` 文件按**空格键**（或**双击**）。
3. 在弹出的安装提示中点击确认，**重启 QuickLook** 即可生效。

> **升级说明**：从 v1.2.5 起，后台守护进程（`3dmaster-preview`）按插件版本隔离管道，升级后旧进程会在空闲后自动退出，且插件启动时会根据 `files.manifest` 自动清理旧版本残留的 DLL/EXE。另请注意：**不要把旧版本插件的备份文件夹留在 `QuickLook.Plugin` 目录内**——QuickLook 会递归扫描该目录，备份里的插件 DLL 也会被当作独立插件重复加载；备份请放到该目录之外。

### 方式二：便携免安装（离线 / 手动放置目录）
1. 下载 **`QuickLook.Plugin.ThreeDMaster_Portable.zip`**（或将 `.qlplugin` 改后缀为 `.zip`）并解压，得到一个名为 `QuickLook.Plugin.ThreeDMaster` 的文件夹。
2. **解压到一个全新的空文件夹（或先删掉旧插件文件夹），不要往旧版本文件夹里覆盖合并**；然后将这个文件夹**整体**放入对应的插件目录下（注意不要多套一层同名文件夹 `QuickLook.Plugin.ThreeDMaster\QuickLook.Plugin.ThreeDMaster`，否则 QuickLook 发现不了插件）：
   - **微软商店版（MSIX）**：`%LOCALAPPDATA%\Packages\21090PaddyXu.QuickLook_*\LocalCache\Roaming\pooi.moe\QuickLook\QuickLook.Plugin\QuickLook.Plugin.ThreeDMaster`
   - **便携版 / 经典安装版**：`<QuickLook安装目录>\QuickLook.Plugin\QuickLook.Plugin.ThreeDMaster`（或 `%APPDATA%\pooi.moe\QuickLook\QuickLook.Plugin\QuickLook.Plugin.ThreeDMaster`）
3. 重启 QuickLook 即可使用。

> **🤖 给使用 AI Agent 自动安装的用户 / AI Agent 的提示**：
> 微软商店版 QuickLook（MSIX）存在虚拟文件系统（VFS）机制：如果手动解压到 `LocalCache\Roaming\pooi.moe\QuickLook\QuickLook.Plugin\QuickLook.Plugin.ThreeDMaster`，请务必同时在 `%APPDATA%\pooi.moe\QuickLook\QuickLook.Plugin\QuickLook.Plugin.ThreeDMaster` 建立指向它的目录联接（Junction），否则 `3dmaster-preview.exe` 启动时会弹出 `找不到 TKDESTEP.dll` 的系统错误。非商店版无此问题。

---

## ❓ 常见问题与排错

- **预览超复杂工业装配体时首次加载较久？**
  首次加载大型 STEP/IGES 时，OCCT 内核需要对 B-Rep 曲面进行三角化离散，插件全程在后台子线程异步计算（支持按 `Esc` 中止），QuickLook 主界面不会卡死。
- **提示缺少 `MSVCP140.dll` 或 `VCRUNTIME140.dll`？**
  发行版已内置运行库；如在精简版系统仍报错，可安装微软官方 [Visual C++ 2015-2022 Redistributable (x64)](https://aka.ms/vs/17/release/vc_redist.x64.exe)。

---

## 💻 编译构建

插件工程的**目标框架**是 **.NET Framework 4.6.2（`net462`）**，与 QuickLook 宿主一致。编译这个工程用的是 **.NET SDK 7.0.x**（与 [`.github/workflows/ci.yml`](.github/workflows/ci.yml) 和 [Release 工作流](.github/workflows/release.yml) 相同）。SDK 7.0.x 用来构建 `net462` 项目，**不是**把插件改成 `net7.0` / `net8.0`。请不要按旧说明安装 “.NET 8.0 SDK” 后再把目标框架改掉。

- **其他环境**：Windows 10 / 11 (x64)、Visual Studio 2022 (MSVC v143, C++17)、Qt 6.8.2 (MSVC 2022 64-bit)、OpenCASCADE Technology (OCCT) 8.0.0。
- **子模块**：解析与渲染核心在 `core/`（[3dmaster-core](https://github.com/luxp1990/3dmaster-core)）。克隆时带上子模块，否则 CMake 找不到 `../core`。

```powershell
# 克隆（推荐）
git clone --recurse-submodules https://github.com/luxp1990/3dmaster-quicklook.git

# 已经克隆过、但 core/ 是空的：
git submodule update --init
```

**依赖目录约定**（以仓库根目录为基准，不使用任何个人电脑上的绝对路径）：

| 依赖 | 代码 / 脚本默认位置 | 说明 |
| --- | --- | --- |
| OCCT 8.0.0 | 仓库根目录 `occt/` | `3dmaster-preview/CMakeLists.txt` 在未传入 `-DOCCT_DIR` 时，先找 `3dmaster-preview/../occt`（即仓库根的 `occt/`），其次找 `3dmaster-preview/../../3dmaster/occt`。需要有 `occt/inc` 以及 `occt/win64/vc14/lib`、`occt/win64/vc14/bin`。 |
| Qt 6.8.2 MSVC 2022 64-bit | 仓库根目录 `qt6/6.8.2/msvc2022_64/`，或环境变量 `QT_ROOT_DIR` | CMake 用 `find_package(Qt6)`，请把 kit 根目录放进 `CMAKE_PREFIX_PATH`（或设置 `Qt6_DIR`）。`pack-plugin.ps1` 先找上述仓库内目录的 `bin` 与 `plugins`，找不到再用 `QT_ROOT_DIR`。 |
| core 子模块 | 仓库根目录 `core/` | `add_subdirectory(../core)`。用 `--recurse-submodules` 或 `git submodule update --init` 检出当前已经记录的提交，不要改子模块指针。 |

`pack-plugin.ps1` 里如果还留有某台开发机的绝对路径，那只是本机兜底，**不是**上游默认布局，CI 也不会使用它。

```powershell
# 1. 编译 3dmaster-preview（把 Qt kit 指到本机的 6.8.2 msvc2022_64 目录）
cd 3dmaster-preview
cmake -B build -G "Visual Studio 17 2022" -A x64 `
  -DCMAKE_PREFIX_PATH="<Qt 6.8.2 msvc2022_64 根目录>"
# OCCT 若不在仓库根 occt/，再加：-DOCCT_DIR="<OCCT 根目录>"
cmake --build build --config Release

# 2. 打包 .qlplugin 与便携 zip（需要上一步的 exe，以及 Qt/OCCT 运行库目录）
cd ..\QuickLook.Plugin.3DMaster
.\pack-plugin.ps1
```

第三方组件（OCCT，以及打包时可能带上的 Qt / TBB / FreeType / jemalloc 等）只作清单，见 [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md)。该文件是草稿，不构成法律结论。

---

## 🤝 姐妹项目

- 🔍 **[3dmaster-seer](https://github.com/luxp1990/3dmaster-seer)**：面向 Windows **Seer** 用户的同核 3D/CAD 预览插件。

---

<a id="-english"></a>

## 🇺🇸 English

### Why I Built This

I am an **independent Windows desktop tool developer**. When previewing models with **QuickLook** in File Explorer, two things kept getting in the way: larger files would stall, and **STEP / IGES** usually meant launching a full CAD application just to take a look.

- **Freezing / crashing** and **slow loading** on medium-to-large CAD models;
- Opening a heavy CAD system only to check a shape or an assembly;
- **No section view** to inspect internal structures;
- **No way to hide/isolate individual parts** in an assembly;
- **Missing model colors** (everything rendered as plain white meshes).

So I built **3dmaster-quicklook**, a free QuickLook plugin powered by **OpenCASCADE (OCCT 8.0.0)**. It previews **STEP / IGES** and similar formats **offline, on this PC, and without opening a heavy CAD application** or uploading files for cloud transcoding. Compared with launching a full CAD system, it is the lightweight way to look at a model.

- **Standard Plugin Installation**: Install it directly via QuickLook's standard `.qlplugin` installer or portable `.zip` — all runtime dependencies are self-contained.
- **Bilingual UI (English & Chinese)**: Automatically follows QuickLook's / Windows' UI language.
- **Feedback Welcome**: Suggestions, bug reports, and ideas are welcome in [Issues](https://github.com/luxp1990/3dmaster-quicklook/issues).

### Key Features

![3dmaster-quicklook STEP preview](docs/images/preview-heart-stp.jpg)

- ⚡ **Non-Blocking Native Preview**: Runs an isolated `3dmaster-preview` daemon embedded via Win32 `HwndHost` with asynchronous background parsing so QuickLook never freezes.
- 🛠️ **Primary formats** (offline, on this PC — no heavy CAD app):
  - **STEP / STP** (`.step`, `.stp`): Full assembly tree, native material/face colors, and B-Rep solid parsing.
  - **IGES / IGS** (`.iges`, `.igs`): High-fidelity curve/surface sewing (`ShapeFix`) and geometry preview.
  - **Common 3D meshes**: **glTF / GLB** (`.gltf`, `.glb`), **3MF** (`.3mf`, with multi-color & instancing), **STL** (`.stl`), **OBJ** (`.obj`), **PLY** (`.ply`), **OFF** (`.off`).

> **Note (not a primary format):** If Siemens NX is already installed on this PC, `.prt` can be tried via local conversion. On failure the plugin backs off quickly and does not take QuickLook down with it. Without NX, **export STEP** and preview that. This project does not offer cloud transcoding.

- 📐 **Engineering Viewport Controls**:
  - **Dynamic Section View**: Smooth X / Y / Z clipping planes to inspect internal structures.
  - **Assembly Tree**: Toggle individual part visibility, right-click to isolate, show all, hide all, or invert selection.
  - **CAD Edges & Shading**: Material color, vertex color, pure white, and normals modes, plus crisp CAD feature edges.
  - **Navigation Presets**: Switch between **Siemens NX (UG)**, **SolidWorks**, and **Generic** mouse controls, plus 6 standard orthographic views and perspective/orthographic toggle.
- 📦 **Offline and self-contained**: The release bundles the VC++ 2015–2022, TBB, Qt 6, and OCCT 8.0 runtimes. Copy it to a Windows 10/11 PC with no CAD installed and preview STEP / IGES offline, with no network required.

### Installation

> Prerequisite: [QuickLook](https://github.com/QL-Win/QuickLook) itself must be installed and working first (Microsoft Store or the GitHub installer); this is a plugin and cannot run standalone.

#### 🤖 AI Agent Install Prompt

Copy and paste the following prompt to your AI Agent:

```text
Please install or update the 3dmaster-quicklook 3D preview plugin for QuickLook on my Windows PC (repo: https://github.com/luxp1990/3dmaster-quicklook):
1. Do NOT build from source! Download the latest prebuilt release (`QuickLook.Plugin.ThreeDMaster.qlplugin` or `QuickLook.Plugin.ThreeDMaster_Portable.zip`, which already bundles all OCCT/Qt6 runtime dependencies; `.qlplugin` is a standard zip archive) from GitHub Releases.
2. Detect whether I have the Microsoft Store (MSIX) edition or the classic/portable edition of QuickLook (check `Get-Process QuickLook` path for `C:\Program Files\WindowsApps\...`, or run `Get-AppxPackage *QuickLook*`). Stop QuickLook before installing/overwriting files.
3. Install according to the detected edition and avoid the MSIX VFS pitfall:
   - **Case A — Microsoft Store (MSIX, e.g., `21090PaddyXu.QuickLook_*`)**:
     - Extract the plugin into `%LOCALAPPDATA%\Packages\<QuickLookPackage>\LocalCache\Roaming\pooi.moe\QuickLook\QuickLook.Plugin\QuickLook.Plugin.ThreeDMaster` (no double-nested folder).
     - **CRITICAL PITFALL (prevents `TKDESTEP.dll not found`)**: Under MSIX VFS, .NET reports `Assembly.Location` as `%APPDATA%\pooi.moe\QuickLook\QuickLook.Plugin\QuickLook.Plugin.ThreeDMaster`, which does not exist on the real filesystem. When `3dmaster-preview.exe` spawns, the Windows PE loader will fail to find `TKDESTEP.dll`. You **MUST** also create a directory Junction (`New-Item -ItemType Junction` / `mklink /J`) at `%APPDATA%\pooi.moe\QuickLook\QuickLook.Plugin\QuickLook.Plugin.ThreeDMaster` pointing to the `LocalCache\Roaming\...` plugin directory!
     - Restart QuickLook via `shell:AppsFolder\<PackageFamilyName>!<AppId>` (e.g. `21090PaddyXu.QuickLook_egxr34yet59cg!Main`).
   - **Case B — Classic / Portable (Non-Store)**:
     - Extract into `<QuickLook>\QuickLook.Plugin\QuickLook.Plugin.ThreeDMaster` (or `%APPDATA%\pooi.moe\QuickLook\QuickLook.Plugin\QuickLook.Plugin.ThreeDMaster`), with no double-nested folder.
     - No Junction is needed because there is no MSIX VFS. Restart `QuickLook.exe`.
4. After restarting QuickLook, delete any temporary downloaded `.qlplugin` / `.zip` files and ask me to test by pressing Spacebar on a `.stp` / `.step` / `.stl` file.
```

#### Option 1: One-Click Install (Preferred & Recommended)
1. Download `QuickLook.Plugin.ThreeDMaster.qlplugin` from the [Releases](https://github.com/luxp1990/3dmaster-quicklook/releases) page.
2. With QuickLook running, select the `.qlplugin` file and press **Spacebar** (or **double-click** it).
3. Confirm the installation prompt and **restart QuickLook**.

> **Upgrade Note**: Starting from v1.2.5, the background daemon (`3dmaster-preview`) uses version-isolated named pipes. After an upgrade, old daemon processes exit automatically when idle, and leftover old DLLs/EXEs are cleaned up automatically on plugin startup based on `files.manifest`. Also note: **do not keep backup copies of old plugin versions inside the `QuickLook.Plugin` folder** — QuickLook scans that folder recursively and will load a backup copy's plugin DLL as a duplicate plugin; keep backups outside that folder.

#### Option 2: Portable / Manual Install
1. Download and extract `QuickLook.Plugin.ThreeDMaster_Portable.zip` (or rename `.qlplugin` to `.zip` and extract); extraction yields a folder named `QuickLook.Plugin.ThreeDMaster`.
2. **Extract into a brand-new empty folder (or delete the old plugin folder first) — do NOT overwrite/merge into an existing old-version folder.** Then move that whole folder into the QuickLook plugin directory (do not add another same-named level `QuickLook.Plugin.ThreeDMaster\QuickLook.Plugin.ThreeDMaster`, or QuickLook will not discover the plugin):
   - **Microsoft Store (MSIX)**: `%LOCALAPPDATA%\Packages\21090PaddyXu.QuickLook_*\LocalCache\Roaming\pooi.moe\QuickLook\QuickLook.Plugin\QuickLook.Plugin.ThreeDMaster`
   - **Portable / Classic**: `<QuickLook>\QuickLook.Plugin\QuickLook.Plugin.ThreeDMaster` (or `%APPDATA%\pooi.moe\QuickLook\QuickLook.Plugin\QuickLook.Plugin.ThreeDMaster`)
3. Restart QuickLook.

> **🤖 Note for users installing via an AI Agent (and for AI Agents)**:
> The Microsoft Store (MSIX) edition of QuickLook runs under a Virtual File System (VFS). If you extract manually into `LocalCache\Roaming\pooi.moe\QuickLook\QuickLook.Plugin\QuickLook.Plugin.ThreeDMaster`, make sure `%APPDATA%\pooi.moe\QuickLook\QuickLook.Plugin\QuickLook.Plugin.ThreeDMaster` also exists as a directory Junction pointing to it — otherwise `3dmaster-preview.exe` will fail on startup with `TKDESTEP.dll was not found`. Non-Store editions do not have this issue.

### Sister Project

- 🔍 **[3dmaster-seer](https://github.com/luxp1990/3dmaster-seer)** — The companion 3D/CAD preview plugin for Windows **Seer**.

### Building

The plugin **targets `net462`** (.NET Framework 4.6.2, the same framework as the QuickLook host). The **SDK on the build machine** is **.NET SDK 7.0.x**, the same version [CI](.github/workflows/ci.yml) and the [Release workflow](.github/workflows/release.yml) install. That SDK compiles the `net462` project; do not retarget the plugin to `net7.0` or `net8.0`.

Clone with the core submodule (`git clone --recurse-submodules`, or `git submodule update --init` when `core/` is empty). Put OCCT 8.0.0 at the repo-root `occt/` directory (`inc`, `win64/vc14/lib`, and `win64/vc14/bin`). When `-DOCCT_DIR` is omitted, CMake uses `../occt` relative to `3dmaster-preview/`. Point `find_package(Qt6)` at a Qt 6.8.2 MSVC 2022 64-bit kit with `CMAKE_PREFIX_PATH`. `pack-plugin.ps1` looks for `qt6/6.8.2/msvc2022_64` under the repo root, then `QT_ROOT_DIR`. Any absolute path still left in that script is a local-machine fallback, not the upstream default. Commands and the directory table are in [编译构建](#-编译构建).

### License

Open-sourced under the [MIT License](LICENSE). Known third-party components (OCCT, and Qt / TBB / FreeType / jemalloc that packaging may include) are listed in [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md). That file is a draft and is not a legal conclusion.
