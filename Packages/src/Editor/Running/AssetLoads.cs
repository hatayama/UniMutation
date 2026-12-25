using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace UniMutation.Editor.Running
{
    /// <summary>
    /// Knows the methods that load an asset, such as a prefab or a scene. A test that calls one may check the asset, which no mutant
    /// changes, so it can be right although it notices none.
    /// </summary>
    internal sealed class AssetLoads
    {
        private readonly IReadOnlyCollection<string> loading;

        /// <param name="loading">What the full names of the methods that load an asset start with.</param>
        public AssetLoads(IReadOnlyCollection<string> loading)
        {
            this.loading = loading;
        }

        /// <summary>
        /// Knows the methods of Unity.
        /// </summary>
        public static AssetLoads ByUnity()
        {
            return new AssetLoads(new[]
            {
                "UnityEditor.AssetDatabase.Load",
                "UnityEditor.AssetImporter.GetAtPath",
                "UnityEditor.PrefabUtility.LoadPrefabContents",
                "UnityEditor.SceneManagement.EditorSceneManager.Open",
                "UnityEngine.Resources.Load",
            });
        }

        /// <summary>
        /// Whether one of <paramref name="methods"/> loads an asset.
        /// </summary>
        public bool AreAmong(IEnumerable<MethodBase> methods)
        {
            return methods.Any(IsLoading);
        }

        private bool IsLoading(MethodBase method)
        {
            string name = method.DeclaringType?.FullName + "." + method.Name;
            return loading.Any(start => name.StartsWith(start, StringComparison.Ordinal));
        }
    }
}
