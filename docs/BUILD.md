# 构建细节 / Build details

本页承接 README 中“从源码构建”省略的细节。所有路径以**仓库根目录**为基准。本项目是免费开源软件，按 [MIT License](../LICENSE) 发布。

This page holds the dependency layout and troubleshooting notes that the README build section omits. Paths are relative to the **repository root**. The project is free and open source under the [MIT License](../LICENSE).

## 依赖目录约定 / Dependency layout

| 依赖 / Dependency | 默认位置 / Default location | 说明 / Notes |
| --- | --- | --- |
| OCCT 8.0.0 | 仓库根目录 `occt/` | `3dmaster-preview/CMakeLists.txt` 在未传 `-DOCCT_DIR` 时，先找 `3dmaster-preview/../occt`（即仓库根的 `occt/`），其次找 `3dmaster-preview/../../3dmaster/occt`。需要 `occt/inc`、`occt/win64/vc14/lib`、`occt/win64/vc14/bin`。 |
| Qt 6.8.2 MSVC 2022 64-bit | 仓库根目录 `qt6/6.8.2/msvc2022_64/`，或环境变量 `QT_ROOT_DIR` | CMake 用 `find_package(Qt6)`，请把 kit 根目录放进 `CMAKE_PREFIX_PATH`（或设置 `Qt6_DIR`）。`pack-plugin.ps1` 先找上述仓库内目录的 `bin` 与 `plugins`，找不到再用 `QT_ROOT_DIR`。 |
| core 子模块 | 仓库根目录 `core/` | 通过 `add_subdirectory(../core)` 引入。用 `--recurse-submodules` 或 `git submodule update --init` 检出已记录的提交，不要改子模块指针。 |

When `-DOCCT_DIR` is omitted, CMake looks for `../occt` relative to `3dmaster-preview/`, then `../../3dmaster/occt`. Point `CMAKE_PREFIX_PATH` at the Qt 6.8.2 kit root. `pack-plugin.ps1` looks for `qt6/6.8.2/msvc2022_64` under the repo root, then `QT_ROOT_DIR`.

## 关键约束 / Constraints

- 插件目标框架是 **`net462`**，与 QuickLook 宿主一致；构建用的 SDK 是 **7.0.x**。CI 与 Release 工作流安装的也是 7.0.x。
- **不要把插件重定向到 `net7.0` / `net8.0`**，宿主进程加载不了。CI 里的 reconnect / cleaner 测试宿主使用 .NET 8，那只是测试进程，不是插件目标框架。
- `pack-plugin.ps1` 中若残留某台开发机的绝对路径，那只是本机兜底，不是上游默认布局，CI 也不会使用它。
- The plugin TargetFramework stays `net462`. Do not retarget it to `net7.0` or `net8.0`.
- Any absolute path still left in `pack-plugin.ps1` is a local-machine fallback, not the upstream default.

## 排错 / Troubleshooting

| 现象 / Symptom | 原因 / Cause | 处理 / Fix |
| --- | --- | --- |
| CMake 报找不到 `../core` | 子模块未检出 | `git submodule update --init` |
| 链接报 OCCT 符号未定义 | OCCT 路径不对 | 显式传 `-DOCCT_DIR="<OCCT 根目录>"` |
| 预览窗口空白 | Qt 平台插件未随包分发 | 确认 `platforms/qwindows.dll` 在 exe 同级 |
| CMake cannot find `../core` | Submodule was not checked out | `git submodule update --init` |
| Unresolved OCCT symbols at link time | OCCT is not at the default path | Pass `-DOCCT_DIR="<OCCT root>"` |
| Preview window stays blank | Qt platform plugin missing from the package | Confirm `platforms/qwindows.dll` sits next to the exe |

第三方组件清单见 [THIRD_PARTY_NOTICES.md](../THIRD_PARTY_NOTICES.md)。该文件是草稿，不构成法律结论。
