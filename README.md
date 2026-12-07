<div align="center">

<img src="icon.svg" width="120" height="120" alt="APK to Unity app icon">

# APK to Unity

**A desktop workbench for unpacking Unity APKs and exporting recoverable assets.**

Inspect Android packages, locate Unity data, and rebuild an editable project  
with the help of the AssetRipper extraction engine.

<br>

[![Beta 1.0.0](https://img.shields.io/badge/Release-Beta%201.0.0-668CF5?style=for-the-badge)](https://github.com/ApkToUnity/ApkToUnity/releases/tag/Beta1.0.0)
[![.NET 8](https://img.shields.io/badge/.NET-8-512BD4?style=for-the-badge&logo=dotnet&logoColor=white)](https://dotnet.microsoft.com/en-us/download/dotnet/8.0)
[![Windows · Linux · macOS](https://img.shields.io/badge/Platforms-Windows%20%7C%20Linux%20%7C%20macOS-263858?style=for-the-badge)](https://github.com/ApkToUnity/ApkToUnity/#platfroms)
[![MIT License](https://img.shields.io/badge/License-MIT-667085?style=for-the-badge)](LICENSE)

[**Download APK to Unity**](https://apktoUnity.github.io/ApkToUnity/) · [**GitHub release**](https://github.com/ApkToUnity/ApkToUnity/releases/tag/Beta1.0.0) · [**AssetRipper releases**](https://github.com/AssetRipper/AssetRipper/releases) · [**MIT License**](LICENSE)

</div>

---

## Overview

APK to Unity is a cross-platform desktop application for inspecting Unity-based Android packages. It unpacks APK files, identifies common Unity data, and uses the separate AssetRipper application to export recoverable content.

> [!IMPORTANT]
> **AssetRipper is required separately.** APK to Unity does not bundle or redistribute it. Download the official build from the [AssetRipper releases page](https://github.com/AssetRipper/AssetRipper/releases).

## Features

| Feature | Beta 1 |
| --- | :---: |
| APK archive extraction | Available |
| Unity data and version detection | Available |
| Managed assembly and IL2CPP file detection | Available |
| Editable Unity project export | Via AssetRipper |
| Scenes, prefabs, materials and scripts | Where recoverable |
| PNG textures and audio export | Depends on AssetRipper output |
| GLB model export and GLB-to-OBJ conversion | Available |
| macOS IPA extraction | **Coming soon** |

## How it works

<details>
<summary><strong>01 · Unpack the APK</strong></summary>

The application extracts the Android package into `APK_Contents`, validates archive paths, and scans for common Unity data markers.

</details>

<details>
<summary><strong>02 · Identify Unity files</strong></summary>

It looks for Unity data directories, serialized assets, AssetBundles, managed assemblies, and IL2CPP metadata. It also attempts to detect the Unity version.

</details>

<details>
<summary><strong>03 · Export the Unity project</strong></summary>

APK to Unity starts AssetRipper's local headless interface and requests a Unity project export. Scenes, prefabs, materials, scripts, textures, and audio are restored when the source package and AssetRipper version support them.

</details>

<details>
<summary><strong>04 · Export portable assets</strong></summary>

A separate primary-content export is created. GLB meshes are additionally converted to OBJ geometry by the built-in converter. The original GLB files are retained.

</details>

## Output layout

A successful export will look similar to this:

```text
Your-Export/
├── APK_Contents/                  # Unpacked APK archive
├── UnityProject/
│   └── ExportedProject/           # Reconstructed editable Unity project
├── PrimaryAssets/
│   ├── Textures/                  # PNG files, when available
│   ├── Models/                    # GLB files and converted OBJ files
│   └── Audio/                     # WAV, OGG and other available audio
├── extraction-report.txt
└── asset-export-summary.txt
```

The exact folder structure and file types depend on the game and AssetRipper's export results.

## Supported Unity versions

APK to Unity uses AssetRipper to read and export Unity game data. According to the
[official AssetRipper documentation](https://github.com/AssetRipper/AssetRipper),
AssetRipper supports Unity versions **3.5.0 through 6000.4.X**.

This is the supported source-version range of AssetRipper, not a guarantee that
every game or every asset from every version will export perfectly. Compatibility
and recovery quality vary by Unity version, game build, file format, and the
AssetRipper release you install. APK to Unity Beta 1.0.0 has not been individually
tested against every Unity version in that range.

## Script extraction explained

APK to Unity extracts script-related files that are actually present in the APK. Extracting compiled files is not the same as recovering original source code.

- **Mono games:** Managed assemblies such as `Assembly-CSharp.dll` may be present under a `*_Data/Managed` directory. These are compiled .NET assemblies, not the original C# source files.
- **IL2CPP games:** These commonly include native compiled binaries and metadata. Beta 1 detects common IL2CPP files but does not turn them back into original C# source.
- **AssetRipper:** Can restore script assets and references when supported. It cannot guarantee recovery of source code that was never included in the package.

A separate decompiler may be needed to inspect managed assemblies. Decompiled output may not contain original comments, names, or project structure.

## Platforms

<a id="platfroms"></a>

APK to Unity Beta 1.0.0 provides separate desktop downloads for the three supported operating-system families:

- **Windows x64:** Download the Windows ZIP archive and extract it before launching the application.
- **macOS Intel x64:** Download the macOS TAR.GZ archive. This build targets Intel Macs; Apple Silicon Macs may need Rosetta. A native Apple Silicon build is not currently provided.
- **Linux x64:** Download the Linux TAR.GZ archive. Your distribution may need the WebKitGTK runtime packages for the embedded interface.

All three builds run the same APK extraction and AssetRipper export workflow. The current beta processes Android APK files; macOS IPA support is coming soon.

## Getting started

### Requirements

- Windows, Linux, or macOS computer.
- A Unity-based Android `.apk` that you own or are authorized to inspect.
- The [AssetRipper application](https://github.com/AssetRipper/AssetRipper/releases) for your operating system.
- A new, empty output folder with sufficient free space.

### 1. Download APK to Unity

Choose your platform from the [APK to Unity download page](https://apktoUnity.github.io/ApkToUnity/), or download Beta 1.0.0 directly:

| Platform | Download |
| --- | --- |
| [Windows x64](https://github.com/ApkToUnity/ApkToUnity/#platfroms) | [APK-to-Unity-Windows-x64.zip](https://github.com/ApkToUnity/ApkToUnity/releases/download/Beta1.0.0/APK-to-Unity-Windows-x64.zip) |
| [macOS Intel x64](https://github.com/ApkToUnity/ApkToUnity/#platfroms) | [APK-to-Unity-macOS-x64.tar.gz](https://github.com/ApkToUnity/ApkToUnity/releases/download/Beta1.0.0/APK-to-Unity-macOS-x64.tar.gz) |
| [Linux x64](https://github.com/ApkToUnity/ApkToUnity/#platfroms) | [APK-to-Unity-Linux-x64.tar.gz](https://github.com/ApkToUnity/ApkToUnity/releases/download/Beta1.0.0/APK-to-Unity-Linux-x64.tar.gz) |

The macOS download targets Intel x64. Apple Silicon users may need Rosetta; a native Apple Silicon build is not currently provided.

### 2. Download AssetRipper

Get the official release from [AssetRipper releases](https://github.com/AssetRipper/AssetRipper/releases), extract it, and keep its executable available.

On macOS, select the executable inside the downloaded application bundle when applicable.

### 3. Export your project

1. Launch APK to Unity.
2. Browse to your Android APK.
3. Select the AssetRipper executable.
4. Choose a new, empty output folder.
5. Click **Unpack + Export**.
6. When complete, click **Open Unity project** or **Open output**.

## iOS IPA support

<div align="center">

### macOS IPA extraction · COMING SOON

The current beta accepts Android APK files only.

IPA selection, unpacking, and Unity asset extraction are not implemented yet.

</div>

## Build from source

### Requirements

- [ .NET 8 SDK ](https://dotnet.microsoft.com/en-us/download/dotnet/8.0) (official download)
- Git

### Run locally

```bash
git clone https://github.com/ApkToUnity/ApkToUnity.git
cd ApkToUnity
dotnet restore ApkToUnity.sln
dotnet run --project src/ApkToUnity/ApkToUnity.csproj
```

### Publish a self-contained Windows build

```bash
dotnet publish src/ApkToUnity/ApkToUnity.csproj \
  -c Release \
  -r win-x64 \
  --self-contained true \
  -p:PublishSingleFile=true \
  -p:IncludeNativeLibrariesForSelfExtract=true \
  -o publish
```

GitHub Actions builds Windows x64, Linux x64, and macOS Intel x64 artifacts.

## Known limitations

- Recovery quality depends on the Unity version, APK layout, available data, and AssetRipper support.
- Some games use split APKs. All required split packages may need to be obtained before processing.
- Encrypted, packed, missing, or unsupported content cannot be reconstructed by this workflow.
- Audio formats depend on AssetRipper. WAV files are counted separately; OGG, MP3, and AIFF files are reported if present.
- OBJ is a geometry interchange format. It does not preserve complete Unity hierarchy, rigs, animation, shaders, or full material behavior. Keep the GLB files and reconstructed Unity project for richer data.
- The OBJ converter supports common GLB mesh layouts. Unsupported accessor formats or malformed mesh data may be skipped.
- AssetRipper's local headless API is used during export. Run trusted AssetRipper builds and only process files you are authorized to inspect.
- A successful application build does not guarantee that every game can be exported. Real-world recovery varies by title.

## Responsible use

Use APK to Unity only with packages and content you own or have permission to inspect. The tool does not bypass encryption, DRM, licensing, anti-cheat, or other access controls. Respect developers' rights and users' privacy.

## Credits

- [AssetRipper](https://github.com/AssetRipper/AssetRipper) — Unity asset extraction and project export engine.
- [Avalonia UI](https://avaloniaui.net/) — cross-platform desktop interface.

## License

APK to Unity is distributed under the [MIT License](LICENSE). Read the complete license text in the repository's **LICENSE** file.

---

<div align="center">

**APK to Unity · Beta 1**

[Download](https://apktoUnity.github.io/ApkToUnity/) · [Source code](https://github.com/ApkToUnity/ApkToUnity) · [License](LICENSE)

</div>

## HTML desktop interface

The desktop UI is written in HTML and CSS and rendered inside an embedded native Avalonia WebView. It remains inside the APK to Unity window and does not open the system browser. The native rendering engine is WebView2 on Windows, WKWebView on macOS, and WebKitGTK/WPE on Linux. Linux distributions may require WebKitGTK runtime packages.

## Error logs and webhook

When an operation fails, the app appends the full exception and stack trace to a local error log:

- Windows: %LOCALAPPDATA%/ApkToUnity/error.txt
- macOS: ~/Library/Application Support/ApkToUnity/error.txt
- Linux: ~/.local/share/ApkToUnity/error.txt

The app displays: **Opps youve hit a error! Go to [path]/error.txt to review it.**
