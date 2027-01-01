using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Compilation;
using UnityEditorInternal;

namespace UniMutation.Editor.Preparation
{
    /// <summary>
    /// The sources of the project's tests, which nobody expects to be mutated.
    /// </summary>
    internal static class TestSources
    {
        /// <summary>
        /// Absolute paths of the sources of every assembly that is only there for tests, and of <paramref name="testAssemblies"/>,
        /// whatever their assembly definitions say.
        /// </summary>
        public static IReadOnlyList<string> InProject(IReadOnlyList<string> testAssemblies, string projectRoot)
        {
            return CompilationPipeline.GetAssemblies(AssembliesType.Editor)
                .Where(assembly => testAssemblies.Contains(assembly.name) || IsOnlyForTests(assembly.name))
                .SelectMany(assembly => assembly.sourceFiles)
                .Select(file => Path.GetFullPath(Path.Combine(projectRoot, file)))
                .ToList();
        }

        private static bool IsOnlyForTests(string assemblyName)
        {
            string asmdefPath = CompilationPipeline.GetAssemblyDefinitionFilePathFromAssemblyName(assemblyName);
            if (string.IsNullOrEmpty(asmdefPath))
            {
                return false;
            }

            AsmdefInfo asmdef = AsmdefInfo.ParseOrNull(AssetDatabase.LoadAssetAtPath<AssemblyDefinitionAsset>(asmdefPath).text);
            return asmdef != null && asmdef.IsOnlyForTests;
        }
    }
}
