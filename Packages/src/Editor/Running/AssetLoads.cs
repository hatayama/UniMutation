using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace UniMutation.Editor.Running
{
    /// <summary>
    /// Finds out from their code which tests load an asset, such as a prefab or a scene. Such a test may check the asset, which no mutant
    /// changes, so it can be right although it notices none.
    /// </summary>
    internal sealed class AssetLoads
    {
        private const string TestLibrary = "nunit.framework";

        private static readonly string[] SetUps =
        {
            "SetUpAttribute", "OneTimeSetUpAttribute", "UnitySetUpAttribute", "UnityOneTimeSetUpAttribute",
        };

        private readonly IReadOnlyCollection<string> loading;
        private readonly Dictionary<MethodBase, IReadOnlyList<MethodBase>> called = new Dictionary<MethodBase, IReadOnlyList<MethodBase>>();
        private readonly Dictionary<Assembly, bool> areTests = new Dictionary<Assembly, bool>();

        /// <param name="loading">What the full names of the methods that load an asset start with.</param>
        public AssetLoads(IReadOnlyCollection<string> loading)
        {
            this.loading = loading;
        }

        /// <summary>
        /// Looks for the methods of Unity.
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
        /// Whether <paramref name="test"/> or a setup of its <paramref name="fixture"/> loads an asset, also by way of other methods in the
        /// code of the tests.
        /// </summary>
        public bool IsDoneBy(MethodInfo test, Type fixture)
        {
            Stack<MethodBase> left = new Stack<MethodBase>(SetUpsOf(fixture).Prepend(test));
            HashSet<MethodBase> seen = new HashSet<MethodBase>(left);
            while (left.Count > 0)
            {
                IReadOnlyList<MethodBase> next = CalledBy(left.Pop());
                if (next.Any(IsLoading))
                {
                    return true;
                }

                foreach (MethodBase method in next.Where(method => IsOfTests(method.Module.Assembly) && seen.Add(method)))
                {
                    left.Push(method);
                }
            }

            return false;
        }

        private static IEnumerable<MethodInfo> SetUpsOf(Type fixture)
        {
            return fixture
                .GetMethods(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)
                .Where(method => CompiledCode.HasAttribute(method, SetUps));
        }

        private IReadOnlyList<MethodBase> CalledBy(MethodBase method)
        {
            if (!called.TryGetValue(method, out IReadOnlyList<MethodBase> methods))
            {
                methods = CompiledCode.CalledBy(method);
                called.Add(method, methods);
            }

            return methods;
        }

        private bool IsLoading(MethodBase method)
        {
            string name = method.DeclaringType?.FullName + "." + method.Name;
            return loading.Any(start => name.StartsWith(start, StringComparison.Ordinal));
        }

        // Test code has checks, also when it is in an assembly of helpers.
        private bool IsOfTests(Assembly assembly)
        {
            if (!areTests.TryGetValue(assembly, out bool isOfTests))
            {
                isOfTests = assembly.GetReferencedAssemblies().Any(reference => reference.Name == TestLibrary);
                areTests.Add(assembly, isOfTests);
            }

            return isOfTests;
        }
    }
}
