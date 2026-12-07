# APK to Unity — Beta 1

A desktop utility for unpacking Android APK files and locating Unity game data.

## Beta 1 features

- Desktop interface built with Avalonia UI.
- Extracts APK ZIP contents into an `APK_Contents` folder.
- Rejects absolute paths, path traversal, duplicate paths, and Unix symbolic-link entries.
- Detects common Unity data layouts through `globalgamemanagers`.
- Reports likely Unity version, IL2CPP runtime/metadata, serialized asset files, and AssetBundles.
- Writes an `extraction-report.txt` file.
- Provides direct buttons to open the extracted output and detected Unity Data folder.
- Supports cancellation; files already extracted remain in the destination.

## Build

Requires the .NET 8 SDK.

```sh
dotnet restore ApkToUnity.sln
dotnet run --project src/ApkToUnity/ApkToUnity.csproj
```

## Important limitations

Beta 1 is an APK unpacker and Unity-data detector. It does **not** yet convert Unity serialized files into FBX/OBJ models, PNG textures, WAV/MP3 audio, scenes, or prefabs, and it does not generate an editable Unity project. Use a compatible Unity asset exporter with the detected Data folder for those tasks.

This tool is intended for APKs you own or are authorized to inspect. It does not bypass encryption, licensing, DRM, or anti-cheat protections.

## Output layout

```text
chosen-output/
├── APK_Contents/
│   └── ... extracted APK files ...
└── extraction-report.txt
```

Choose a fresh output folder for each extraction. Beta 1 refuses to overwrite an existing non-empty `APK_Contents` directory.
