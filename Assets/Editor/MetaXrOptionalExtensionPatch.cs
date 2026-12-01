using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.Compilation;
using UnityEditor.PackageManager;
using UnityEngine;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;

namespace SurgerySimulation.Editor
{
    /// <summary>
    /// Reapplies the optional-function fix when Unity restores Meta XR Core 207's cache.
    /// Remove after upgrading to an SDK that guards this binding itself.
    /// </summary>
    [InitializeOnLoad]
    internal static class MetaXrOptionalExtensionPatch
    {
        private const string AffectedVersion = "207.0.0";
        private const string RelativeSourcePath = "Scripts/OpenXRFeatures/MetaXRFeature.cs";
        private const string AssetPath = "Packages/com.meta.xr.sdk.core/" + RelativeSourcePath;
        private const string Binding = "            GetInstanceDelegate(nameof(_command.xrAgenticRegisterExternalToolMETAX1), out _command.xrAgenticRegisterExternalToolMETAX1);";
        private const string PatchMarker = "// SurgerySimulation: bind the optional Operator command only when enabled.";

        static MetaXrOptionalExtensionPatch()
        {
            EditorApplication.delayCall += Apply;
        }

        private static void Apply()
        {
            // Never modify other SDK versions, embedded packages, or local/custom packages.
            var package = PackageInfo.FindForAssetPath(AssetPath);
            if (package == null || package.version != AffectedVersion || package.source != PackageSource.Registry)
                return;

            var cacheRoot = Path.GetFullPath(Path.Combine(Application.dataPath, "../Library/PackageCache"))
                + Path.DirectorySeparatorChar;
            var sourcePath = Path.GetFullPath(Path.Combine(package.resolvedPath, RelativeSourcePath));
            if (!sourcePath.StartsWith(cacheRoot, StringComparison.OrdinalIgnoreCase))
                return;

            try
            {
                var source = File.ReadAllText(sourcePath);
                if (source.Contains(PatchMarker))
                    return;

                // Fail closed if the expected source has changed instead of patching unrelated code.
                int index = source.IndexOf(Binding, StringComparison.Ordinal);
                if (index < 0 || index != source.LastIndexOf(Binding, StringComparison.Ordinal))
                {
                    Debug.LogWarning("[XR startup fix] Meta XR Core 207 source changed; optional-function patch was not applied.");
                    return;
                }

                string newline = source.Contains("\r\n") ? "\r\n" : "\n";
                string replacement = string.Join(newline, new[]
                {
                    "            " + PatchMarker,
                    "            if (_agenticExternalToolEnabled)",
                    "            {",
                    "    " + Binding,
                    "            }"
                });
                string patched = source.Substring(0, index) + replacement + source.Substring(index + Binding.Length);

                var attributes = File.GetAttributes(sourcePath);
                try
                {
                    File.SetAttributes(sourcePath, attributes & ~FileAttributes.ReadOnly);
                    File.WriteAllText(sourcePath, patched, new UTF8Encoding(false));
                }
                finally
                {
                    File.SetAttributes(sourcePath, attributes);
                }

                AssetDatabase.ImportAsset(AssetPath, ImportAssetOptions.ForceUpdate);
                CompilationPipeline.RequestScriptCompilation();
                Debug.Log("[XR startup fix] Applied Meta XR Core 207 optional-function guard; recompiling.");
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
                Debug.LogWarning("[XR startup fix] Could not patch Meta XR Core 207: " + exception.Message);
            }
        }
    }
}
