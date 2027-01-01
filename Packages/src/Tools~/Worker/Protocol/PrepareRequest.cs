using System;

namespace UniMutation.Worker.Protocol
{
    /// <summary>
    /// What the editor asks the worker to mutate, and how.
    /// </summary>
    internal sealed class PrepareRequest
    {
        /// <summary>Absolute path of the Unity project root.</summary>
        public string ProjectRoot { get; set; } = "";

        /// <summary>The assemblies to mutate. Their mutants share one sequence of ids.</summary>
        public PrepareTarget[] Targets { get; set; } = Array.Empty<PrepareTarget>();

        /// <summary>Stryker mutator names to apply, for example "Arithmetic".</summary>
        public string[] MutatorTypes { get; set; } = Array.Empty<string>();

        /// <summary>
        /// A git revision, to mutate only what changed since the current branch left it, or "" to mutate all.
        /// </summary>
        public string Since { get; set; } = "";

        /// <summary>
        /// Absolute paths of the sources of the test assemblies, which are not expected in a target. Only needed with a revision.
        /// </summary>
        public string[] TestFiles { get; set; } = Array.Empty<string>();

        /// <summary>
        /// A regular expression for the sources that are not mutated, looked for in their path relative to the project with
        /// '/', or "" to leave none out.
        /// </summary>
        public string Exclude { get; set; } = "";

        /// <summary>
        /// A regular expression for the code that is not mutated, looked for in each statement, or "" to leave none out.
        /// </summary>
        public string ExcludeCode { get; set; } = "";

        /// <summary>
        /// The folder of an earlier report, to run only the mutants that no test detected there, or "" to run all.
        /// </summary>
        public string OnlyMissed { get; set; } = "";

        /// <summary>True to only list the mutants without touching any file.</summary>
        public bool DryRun { get; set; }

        /// <summary>Absolute path of the session folder under Library.</summary>
        public string SessionDirectory { get; set; } = "";

        /// <summary>The process id of the Editor that waits for the mutants.</summary>
        public int EditorProcessId { get; set; }
    }
}
