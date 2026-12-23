using System;

namespace UniMutation.Editor.Protocol
{
    /// <summary>
    /// One assembly to mutate: its sources with the settings Unity compiles them with. The field names are the worker's
    /// protocol names.
    /// </summary>
    [Serializable]
    internal sealed class PrepareTargetData
    {
        public string assemblyName;

        /// <summary>Absolute path of the folder holding the target's asmdef; the mutant switch is created there.</summary>
        public string asmdefDirectory;

        /// <summary>Absolute paths of the target's sources.</summary>
        public string[] sourceFiles;

        public string[] defines;

        /// <summary>Absolute paths of the assemblies the target is compiled against.</summary>
        public string[] references;

        /// <summary>C# language version, for example "9.0".</summary>
        public string languageVersion;

        public bool allowUnsafeCode;

        /// <summary>Absolute paths of the DLLs that Unity hands to the compiler as analyzers, the source generators among them.</summary>
        public string[] analyzers;

        /// <summary>Absolute paths of the files that the analyzers can read.</summary>
        public string[] additionalFiles;
    }
}
