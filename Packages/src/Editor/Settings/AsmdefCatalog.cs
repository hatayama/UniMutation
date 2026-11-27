using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.PackageManager;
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
        /// out too.
        /// </summary>
        public static IReadOnlyList<AsmdefInfo> InProject()
        {
            return AssetDatabase.FindAssets("t:AssemblyDefinitionAsset")
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(IsEditable)
                .Select(path => AsmdefInfo.Parse(File.ReadAllText(path)))
                .Where(info => info.Name != "UniMutation.Editor" && info.Name != "UniMutation.Editor.Tests")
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
