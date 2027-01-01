using System;

namespace UniMutation.Editor.Protocol
{
    /// <summary>
    /// The worker's prepare request as JSON: what to mutate, and how. The field names are the worker's protocol names.
    /// </summary>
    [Serializable]
    internal sealed class PrepareRequestData
    {
        /// <summary>Absolute path of the Unity project root.</summary>
        public string projectRoot;

        /// <summary>The assemblies to mutate.</summary>
        public PrepareTargetData[] targets;

        /// <summary>Stryker mutator names to apply, for example "Arithmetic".</summary>
        public string[] mutatorTypes;

        /// <summary>
        /// A git revision, to mutate only what changed since the current branch left it, or "" to mutate all.
        /// </summary>
        public string since;

        /// <summary>
        /// Absolute paths of the sources of the test assemblies, which are not expected in a target. Empty without a revision.
        /// </summary>
        public string[] testFiles;

        /// <summary>
        /// A regular expression for the sources that are not mutated, looked for in their path relative to the project with
        /// '/', or "" to leave none out.
        /// </summary>
        public string exclude;

        /// <summary>
        /// A regular expression for the code that is not mutated, looked for in each statement, or "" to leave none out.
        /// </summary>
        public string excludeCode;

        /// <summary>
        /// The folder of an earlier report, to run only the mutants that no test detected there, or "" to run all.
        /// </summary>
        public string onlyMissed;

        /// <summary>True to only list the mutants without changing any file.</summary>
        public bool dryRun;

        /// <summary>Absolute path of the session folder under Library.</summary>
        public string sessionDirectory;

        /// <summary>The process id of this Editor. When it is gone, the worker leaves the project as it is.</summary>
        public int editorProcessId;
    }
}
