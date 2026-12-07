using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace ApkToUnity.Protection.Editor
{
    /// <summary>
    /// Adds the protection marker to builds. The official ApkToUnity desktop app
    /// checks for this marker before extracting any APK entries.
    /// </summary>
    public sealed class ProtectionBuildProcessor : IPreprocessBuildWithReport, IPostprocessBuildWithReport
    {
        private const string StreamingAssetsFolder = "Assets/StreamingAssets";
        private const string ProtectionFolder = "Assets/StreamingAssets/ApkToUnity";
        private const string MarkerPath = "Assets/StreamingAssets/ApkToUnity/DO_NOT_EXTRACT";

        public int callbackOrder => 0;

        public void OnPreprocessBuild(BuildReport report)
        {
            if (!Directory.Exists(StreamingAssetsFolder))
                Directory.CreateDirectory(StreamingAssetsFolder);

            Directory.CreateDirectory(ProtectionFolder);
            File.WriteAllText(MarkerPath, "ApkToUnity extraction is disabled by this project's developer.");
            AssetDatabase.Refresh();
            Debug.Log("[ApkToUnity Protection] Extraction-blocking marker added to this build.");
        }

        public void OnPostprocessBuild(BuildReport report)
        {
            if (File.Exists(MarkerPath))
                File.Delete(MarkerPath);

            if (Directory.Exists(ProtectionFolder) && Directory.GetFileSystemEntries(ProtectionFolder).Length == 0)
                Directory.Delete(ProtectionFolder);

            if (Directory.Exists(StreamingAssetsFolder) && Directory.GetFileSystemEntries(StreamingAssetsFolder).Length == 0)
                Directory.Delete(StreamingAssetsFolder);

            AssetDatabase.Refresh();
        }
    }
}