# ApkToUnity Protection SDK

This Unity package adds a marker to builds that tells the **official ApkToUnity desktop application** to refuse extraction.

## Install

1. Download or clone this repository.
2. In Unity, open **Window → Package Manager**.
3. Select **+ → Add package from disk...**.
4. Select this folder's `package.json`.

You can also copy the `Editor` folder into your Unity project's `Assets` folder.

## Use

There is no runtime component to add. When you build the player, the SDK temporarily creates:

`Assets/StreamingAssets/ApkToUnity/DO_NOT_EXTRACT`

Unity includes that marker in the built application. The SDK removes its generated marker after the build completes. The official ApkToUnity application checks for the marker before extracting any APK entries and blocks the extraction if it is present.

## Important security limitation

This is an opt-out signal enforced by the official ApkToUnity application. It is **not DRM or tamper-proof protection**. A modified, older, or unrelated extraction tool can ignore or remove the marker. Do not use this as a substitute for server-side authorization, secure asset delivery, or protecting confidential content.