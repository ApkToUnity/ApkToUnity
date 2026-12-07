# ApkToUnity .NET SDK

A local, in-process .NET API for integrating ApkToUnity into another .NET desktop application or tool.

## Requirements

- .NET 8 or later
- A Unity Android APK that you are authorized to inspect
- AssetRipper installed separately for Unity project export

## Add it to your app

Clone this repository, then add a project reference to src/ApkToUnity.SDK/ApkToUnity.SDK.csproj:

~~~xml
<ItemGroup>
  <ProjectReference Include="path/to/ApkToUnity.SDK/ApkToUnity.SDK.csproj" />
</ItemGroup>
~~~

## Example

~~~csharp
using ApkToUnity.SDK;

var apkToUnity = new ApkToUnityClient();
var progress = new Progress<string>(message => Console.WriteLine(message));

var result = await apkToUnity.ExportUnityProjectAsync(
    apkPath: "game.apk",
    assetRipperExecutablePath: "/path/to/AssetRipper",
    outputDirectory: "UnityExport",
    progress: progress);

Console.WriteLine(result.Export.UnityProjectDirectory);
Console.WriteLine($"OBJ models: {result.Export.ObjCount}");
~~~

For archive-only extraction, call ExtractApkAsync(...).

## How it works

The SDK runs locally inside your application. It does not upload APK files or call a hosted ApkToUnity API. AssetRipper remains a separate local dependency. The SDK exposes the same extraction/export services used by the desktop application.

## Current limitations

- This is a .NET SDK, not a hosted REST API.
- The SDK targets .NET 8.
- Unity export quality depends on AssetRipper and the APK contents.
- The ApkToUnity Protection marker is checked before APK entries are unpacked.
- Do not use it to bypass DRM, access controls, or permissions.