# Third-party notices (draft)

草稿。这里只列出本仓库已经点名的第三方组件、常见许可名称和官网。不判断这些许可是否满足发行义务，也不代替各组件自带的许可证原文。

This is a draft inventory of third-party components this repository already names, plus the license name and website commonly associated with each one. It does not decide whether a license obligation is met, and it does not replace the license text shipped with that component.

## This repository

| Component | Where this repo names it | License name | Where to read it |
| --- | --- | --- | --- |
| 3dmaster-quicklook | This repository | MIT License | [LICENSE](LICENSE) |
| 3dmaster-core | Git submodule `core/` | See that repository | https://github.com/luxp1990/3dmaster-core |

## Open CASCADE Technology (OCCT) 8.0.0

| | |
| --- | --- |
| Role | Geometry kernel used to preview STEP / IGES and related formats. |
| How this repo obtains it | Release workflow downloads `occt-combined-release-pch.zip` from the V8_0_0 release. |
| License name | GNU Lesser General Public License (LGPL) version 2.1 with additional exception. The repository [LICENSE](LICENSE) uses the same wording. |
| Licensing page | https://dev.opencascade.org/resources/licensing |
| Source | https://github.com/Open-Cascade-SAS/OCCT |

## Qt 6.8.2 (MSVC 2022 64-bit)

| | |
| --- | --- |
| Role | GUI and OpenGL for `3dmaster-preview`. |
| How packaging uses it | `pack-plugin.ps1` copies `Qt6Core.dll`, `Qt6Gui.dll`, `Qt6Widgets.dll`, `Qt6OpenGL.dll`, `Qt6OpenGLWidgets.dll`, `Qt6Network.dll`, plus selected files under `platforms`, `styles`, and `imageformats`, when those files exist. |
| License name | Open-source Qt builds are commonly offered under the GNU LGPL v3. Some Qt modules and tools are under the GNU GPL. Use the `LICENSE` files inside the Qt 6.8.2 kit that was actually packaged. |
| Licensing pages | https://www.qt.io/licensing/ and https://doc.qt.io/qt-6/licensing.html |

Files the pack script also copies by name when present next to the Qt binaries:

| File | What this repo knows | License name to check |
| --- | --- | --- |
| `opengl32sw.dll` | Copied from the Qt `bin` directory. Qt's prebuilt kits usually ship Mesa's software OpenGL renderer under this filename. | Mesa's license, commonly the MIT License: https://docs.mesa3d.org/license.html . Confirm against the copy that was packaged. |
| `d3dcompiler_47.dll` | Copied from the Qt `bin` directory. This filename is a Microsoft Direct3D compiler DLL that Qt prebuilt kits often include. | The Microsoft terms that accompany that file. |

## OCCT 8.0.0 `3rdparty-vc14-64`

The Release workflow comment names this archive as the source of **TBB**, **jemalloc**, and **freetype**. If `3dmaster-preview.exe` or an OCCT DLL imports those DLLs, `pack-plugin.ps1` copies them as part of its PE import closure. This draft was written from that workflow comment and from the public projects below. It does not include a reading of the zip's own license files.

| Component | License name commonly published by the project | Project page |
| --- | --- | --- |
| Intel oneTBB / TBB | Apache License 2.0 | https://github.com/uxlfoundation/oneTBB and https://www.intel.com/content/www/us/en/developer/tools/oneapi/onetbb.html |
| jemalloc | BSD 2-Clause License | https://github.com/jemalloc/jemalloc |
| FreeType | FreeType License (FTL), dual-licensed with the GNU GPL v2 | https://freetype.org/license.html |

## Microsoft Visual C++ 2015–2022 Redistributable

| | |
| --- | --- |
| Role | `pack-plugin.ps1` copies CRT DLLs from a local Visual Studio VC Redist directory when the import closure asks for them. |
| License name | Microsoft Software License Terms for the Visual C++ Redistributable. This is not an open-source license. |
| Redistribution notes | https://learn.microsoft.com/en-us/cpp/windows/redistributing-visual-cpp-files |

## QuickLook.Common 4.5.0 (build time only)

| | |
| --- | --- |
| Role | NuGet `PackageReference` in `QuickLook.Plugin.3DMaster.csproj`. |
| Packaging | `pack-plugin.ps1` excludes `QuickLook.Common.dll` from the plugin folder. The QuickLook host supplies that assembly. |
| Upstream | https://github.com/QL-Win/QuickLook |
| License name | The upstream repository publishes its license under the name MIT License. This inventory does not copy that text. |

## Does the pack script copy LICENSE?

Facts as of this draft:

- `QuickLook.Plugin.3DMaster/pack-plugin.ps1` puts the C# plugin output, `3dmaster-preview.exe`, the Qt files listed above, the PE import closure found under the OCCT, Qt, and VC CRT directories, and `TKOpenGl.dll` / `TKOpenGles.dll` into `dist/`.
- It does **not** copy this repository's [LICENSE](LICENSE), this file, or the license texts of OCCT, Qt, TBB, FreeType, or jemalloc into `dist/`, the `.qlplugin`, or the portable zip.
- Whether those texts should be added to the package is left open. This draft does not say that they must be copied, and it does not say that the current package is sufficient.
