using System;
using System.Linq;
using UnityEngine;

namespace UniMutation.Editor.Preparation
{
    /// <summary>
    /// The name of an assembly definition and whether it holds tests, or is there for them.
    /// </summary>
    internal sealed class AsmdefInfo
    {
        // The test runner assemblies by name and by the GUID of their asmdef, the two ways an asmdef can refer to them.
        private static readonly string[] TestRunnerReferences =
        {
            "UnityEngine.TestRunner", "UnityEditor.TestRunner",
            "GUID:27619889b8ba8c24980f49ee34dbb44a", "GUID:0acc523941302664db1f4e527237feb3",
        };

        private AsmdefInfo(string name, bool isTest, bool isOnlyForTests)
        {
            Name = name;
            IsTest = isTest;
            IsOnlyForTests = isOnlyForTests;
        }

        public string Name { get; }

        /// <summary>True for an assembly that can hold tests. So can one that only uses the test runner, such as a tool that starts it.</summary>
        public bool IsTest { get; }

        /// <summary>
        /// True for an assembly that is only compiled where tests are, by which Unity itself knows test assemblies. It holds tests or
        /// what they share, and no code that a test could be missing for.
        /// </summary>
        public bool IsOnlyForTests { get; }

        /// <summary>
        /// Reads the text of a .asmdef file, or returns null when the text is not JSON, as in a file that is being edited
        /// or holds merge conflict markers. It is a test assembly when it refers to a test runner assembly, asks for the
        /// test assemblies the older way, or refers to NUnit directly.
        /// </summary>
        public static AsmdefInfo ParseOrNull(string json)
        {
            AsmdefJson asmdef = new AsmdefJson();
            try
            {
                JsonUtility.FromJsonOverwrite(json, asmdef);
            }
            catch (ArgumentException)
            {
                return null;
            }

            bool isTest = asmdef.references.Any(reference => TestRunnerReferences.Contains(reference))
                || asmdef.optionalUnityReferences.Contains("TestAssemblies")
                || asmdef.precompiledReferences.Contains("nunit.framework.dll");
            bool isOnlyForTests = asmdef.defineConstraints.Contains("UNITY_INCLUDE_TESTS")
                || asmdef.optionalUnityReferences.Contains("TestAssemblies");
            return new AsmdefInfo(asmdef.name, isTest, isOnlyForTests);
        }

        // The fields of a .asmdef file that tell a test assembly, by their names in the file for JsonUtility.
        [Serializable]
        private sealed class AsmdefJson
        {
            public string name = "";
            public string[] references = new string[0];
            public string[] optionalUnityReferences = new string[0];
            public string[] precompiledReferences = new string[0];
            public string[] defineConstraints = new string[0];
        }
    }
}
