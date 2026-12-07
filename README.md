<div align="center">

<img src="icon.svg" width="112" height="112" alt="APK to Unity icon">

# APK to Unity

### Turn a Unity Android package into an inspectable Unity project.

A desktop extraction workbench for unpacking Android APKs, locating Unity data, and exporting recoverable game assets with AssetRipper.

<br>

![Beta](https://img.shields.io/badge/status-beta%201-668CF5?style=for-the-badge)
![.NET 8](https://img.shields.io/badge/.NET-8-512BD4?style=for-the-badge&logo=dotnet&logoColor=white)
![Platforms](https://img.shields.io/badge/builds-Windows%20%7C%20Linux%20%7C%20macOS-263858?style=for-the-badge)
![License](https://img.shields.io/badge/license-project%20source-667085?style=for-the-badge)

[Build downloads](../../actions) · [AssetRipper releases](https://github.com/AssetRipper/AssetRipper/releases)

</div>

---

## At a glance

| Feature | Current status |
| --- | --- |
| Android APK unpacking | Available |
| Unity data and version detection | Available |
| Editable Unity project export | Available through AssetRipper |
| Script-related file extraction | Available where files are packaged |
| PNG, audio, and GLB asset export | Depends on AssetRipper support |
| GLB-to-OBJ mesh conversion | Available |
| iOS IPA extraction on macOS | **Coming soon** |

> **Important:** APK to Unity is an extraction and conversion frontend. AssetRipper is a separate application and must be downloaded separately.

## What it does

### 1. Unpacks the APK

Extracts the APK archive into `APK_Contents`, checks archive paths, and scans for common Unity data markers.

### 2. Finds Unity data

Looks for Unity data folders, serialized assets, AssetBundles, managed assemblies, and IL2CPP metadata. It also attempts to identify the Unity version.

### 3. Exports an editable Unity project

Runs AssetRipper's local headless interface to export a Unity project. Scenes, prefabs, materials, scripts, textures, and audio are restored when the source data and AssetRipper version support them.

### 4. Exports portable assets

Creates a separate primary-content export. GLB meshes are additionally converted to OBJ geometry by the built-in converter.

## Exported files

A successful run creates an output folder similar to this:

```text
Your-Export/
├── APK_Contents/                 # Unpacked APK files
├── UnityProject/
│   └── ExportedProject/           # Reconstructed Unity project
├── PrimaryAssets/
│   ├── Textures/                  # PNG files, when available
│   ├── Models/                    # GLB files and converted OBJ files
│   └── Audio/                     # WAV/OGG and other supported formats
├── extraction-report.txt
└── asset-export-summary.txt
```

The exact folders and file types depend on the source game and AssetRipper's export output.

## Script extraction: what to expect

APK to Unity preserves script-related files that are present in the package. For example, Unity Mono games may contain managed assemblies such as `Assembly-CSharp.dll` under a `*_Data/Managed` directory.

There is an important difference between extracting compiled code and recovering the original source:

- **Mono:** Managed DLL assemblies may be present. They are compiled assemblies, not the original C# source files. Reconstructing readable source requires a separate decompiler and may not reproduce comments, original project structure, or exact source.
- **IL2CPP:** The package contains native compiled code and metadata rather than ordinary original C# source files. This beta detects common IL2CPP files but does **not** decompile them into original C# scripts.
- **AssetRipper:** Can restore script assets and references where supported, but it cannot guarantee recovery of source code that was not included in the package.

## Getting started

### Requirements

- Windows, Linux, or macOS desktop computer.
- A Unity-based Android `.apk` file you own or are authorized to inspect.
- The separate AssetRipper application for your operating system.
- A new, empty destination folder with enough free disk space.

### 1 — Download the app

Open the repository's [Actions builds](../../actions), select a successful workflow run, and download the artifact for your operating system:

- `APK-to-Unity-win-x64`
- `APK-to-Unity-linux-x64`
- `APK-to-Unity-osx-x64`

The macOS artifact is currently **Intel x64**. Apple Silicon compatibility depends on Rosetta being available.

### 2 — Download AssetRipper

Download the official release from the [AssetRipper releases page](https://github.com/AssetRipper/AssetRipper/releases). Extract it and keep the executable available.

On macOS, choose the AssetRipper executable inside the downloaded application bundle, if applicable.

### 3 — Run an export

1. Open APK to Unity.
2. Select your Android APK.
3. Select the AssetRipper executable.
4. Choose a new, empty output folder.
5. Press **Unpack + Export**.
6. When the operation finishes, use **Open Unity project** or **Open output**.

## iOS IPA support

<div align="center">

### macOS IPA extraction — COMING SOON

The current beta accepts Android APK files only.  
IPA selection, unpacking, and Unity asset extraction are not implemented yet.

</div>

## Build from source

### Requirements

- .NET 8 SDK
- Git

### Build and run

```bash
git clone https://github.com/ApkToUnity/ApkToUnity.git
cd ApkToUnity
dotnet restore ApkToUnity.sln
dotnet run --project src/ApkToUnity/ApkToUnity.csproj
```

### Build a release locally

```bash
dotnet publish src/ApkToUnity/ApkToUnity.csproj \
  -c Release \
  -r win-x64 \
  --self-contained true \
  -p:PublishSingleFile=true \
  -p:IncludeNativeLibrariesForSelfExtract=true \
  -o publish
```

The repository's GitHub Actions workflow builds Windows x64, Linux x64, and macOS Intel x64 artifacts.

## Known limitations

- Recovery quality depends on the Unity version, APK layout, available data, and AssetRipper support.
- Some Android games use split APKs. You may need to combine/extract all required splits before processing.
- Encrypted, packed, missing, or unsupported content cannot be reconstructed by this workflow.
- Audio formats are controlled by AssetRipper. WAV files are counted separately; OGG, MP3, and AIFF files are reported if present.
- OBJ is a geometry interchange format. It does not preserve complete Unity hierarchy, rigs, animation, shaders, or full material behavior. Keep the GLB and reconstructed Unity project for richer data.
- The OBJ converter supports common GLB mesh layouts; unsupported accessor formats or malformed mesh data may be skipped.
- The local AssetRipper API is used during export. Only run trusted AssetRipper builds and inspect files you choose to process.
- A successful application build does not guarantee every game can be exported. Real-world recovery varies by title.

## Responsible use

Use this tool only with APKs and content you own or have permission to inspect. It does not bypass encryption, DRM, licensing, anti-cheat, or other access controls. Respect the rights and privacy of developers and users.

## Credits

- [AssetRipper](https://github.com/AssetRipper/AssetRipper) — Unity asset extraction and project export engine.
- [Avalonia UI](https://avaloniaui.net/) — cross-platform desktop interface.

---

<div align="center">

**APK to Unity · Beta 1**

Built for inspecting and recovering your own Unity project assets.

</div>
