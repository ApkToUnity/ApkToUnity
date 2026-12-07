# APK to Unity — Beta 1

Desktop APK unpacker and Unity asset export frontend.

## Beta 1 workflow

1. Download and extract the official AssetRipper release for your operating system.
2. Launch APK to Unity.
3. Select an APK you own or are authorized to inspect.
4. Select the AssetRipper executable. On macOS, select the executable inside the downloaded app bundle.
5. Choose a new, empty output folder and press **Unpack + Export**.

The app unpacks the APK, locates Unity data, then runs AssetRipper's local headless API to create two exports:

- `UnityProject/ExportedProject`: editable Unity project with recovered scenes, prefabs, scripts, materials, textures, and audio where supported.
- `PrimaryAssets`: standalone primary-content exports, including PNG textures and audio in formats supported by AssetRipper (commonly WAV/OGG), plus GLB model files.
- GLB meshes are additionally converted to OBJ geometry by the included converter. OBJ conversion preserves positions, normals, UVs, and triangle faces when present; it does not preserve complete Unity hierarchy, rigs, animation, or material behavior. Keep the GLB and editable Unity project for those features.

## AssetRipper dependency

AssetRipper is a separate GPL-3.0 project. APK to Unity does not bundle or redistribute it. Download the official build from the [AssetRipper releases](https://github.com/AssetRipper/AssetRipper/releases) or the official downloads page. Its local API is bound to loopback and used only during the export operation.

## Output layout

```text
chosen-output/
├── APK_Contents/
├── UnityProject/
│   └── ExportedProject/
├── PrimaryAssets/
│   ├── ... PNG / WAV / GLB / OBJ ...
│   └── ...
├── extraction-report.txt
└── asset-export-summary.txt
```

## Build from source

Requires .NET 8 SDK.

```sh
dotnet restore ApkToUnity.sln
dotnet run --project src/ApkToUnity/ApkToUnity.csproj
```

## Notes and limitations

- Asset recovery depends on the Unity version, APK layout, available files, and AssetRipper support. Split APKs may require extracting all APK splits into one folder first.
- Encrypted, packed, missing, or unsupported content cannot be reconstructed by this workflow.
- Audio export formats are controlled by the selected AssetRipper release/settings. WAV files are counted separately; OGG/MP3/AIFF files are also reported if produced.
- The OBJ conversion is a geometry interchange export. The Unity project remains the editable source for scenes, prefabs, materials, scripts, rigs, and animation.
- This tool does not bypass encryption, DRM, licensing, anti-cheat, or other access controls.

