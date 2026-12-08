using System;

namespace UniMutation.Editor.Protocol
{
    /// <summary>
    /// The worker's prepare request as JSON: one assembly's sources with the settings Unity compiles them with. The
    /// field names are the worker's protocol names.
    /// </summary>
    [Serializable]
    internal sealed class PrepareRequestData
    {
        /// <summary>Absolute path of the Unity project root.</summary>
        public string projectRoot;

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

        /// <summary>Stryker mutator names to apply, for example "Arithmetic".</summary>
        public string[] mutatorTypes;

        /// <summary>
        /// A git revision, to mutate only the sources changed since the current branch left it, or "" to mutate all.
        /// </summary>
        public string since;

        /// <summary>
        /// A regular expression for the sources that are not mutated, looked for in their path relative to the project with
        /// '/', or "" to leave none out.
        /// </summary>
        public string exclude;

        /// <summary>True to only list the mutants without changing any file.</summary>
        public bool dryRun;

        /// <summary>Absolute path of the session folder under Library.</summary>
        public string sessionDirectory;
    }
}
