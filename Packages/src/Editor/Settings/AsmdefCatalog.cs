using System;
using System.Collections.Generic;
using System.Linq;
using UniMutation.Editor.Preparation;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEditorInternal;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;

namespace UniMutation.Editor.Settings
{
    /// <summary>
    /// The assembly definitions of the project that a run can mutate or test.
    /// </summary>
    internal static class AsmdefCatalog
    {
        /// <summary>
        /// The asmdefs under Assets and in embedded or local packages, in ordinal order of their names. Packages from a
        /// registry or git are left out: their files are read-only copies a run cannot mutate. UniMutation's own are left
        /// out too, and so is an asmdef that is not JSON, which Unity cannot compile either.
        /// </summary>
        public static IReadOnlyList<AsmdefInfo> InProject()
        {
            return AssetDatabase.FindAssets("t:AssemblyDefinitionAsset")
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(IsEditable)
                // The asset's text, not the file at the asset path: a package's assets are under Packages/<package name>,
                // which is not the folder an embedded or local package has on disk.
                .Select(path => AsmdefInfo.ParseOrNull(AssetDatabase.LoadAssetAtPath<AssemblyDefinitionAsset>(path).text))
                .Where(info => info != null && info.Name != "UniMutation.Editor" && info.Name != "UniMutation.Editor.Tests")
                .OrderBy(info => info.Name, StringComparer.Ordinal)
                .ToList();
        }

        private static bool IsEditable(string assetPath)
        {
            if (assetPath.StartsWith("Assets/", StringComparison.Ordinal))
            {
                return true;
            }

            PackageInfo package = PackageInfo.FindForAssetPath(assetPath);
            return package != null && (package.source == PackageSource.Embedded || package.source == PackageSource.Local);
        }
    }
}
