using System;

namespace UniMutation.Worker.Protocol
{
    /// <summary>
    /// What the editor asks the worker to mutate: one assembly's sources with the settings Unity compiles them with.
    /// </summary>
    internal sealed class PrepareRequest
    {
        /// <summary>Absolute path of the Unity project root.</summary>
        public string ProjectRoot { get; set; } = "";

        /// <summary>Assembly name of the target asmdef.</summary>
        public string AssemblyName { get; set; } = "";

        /// <summary>Absolute path of the folder holding the target asmdef; the switch file is created here.</summary>
        public string AsmdefDirectory { get; set; } = "";

        /// <summary>Absolute paths of the target sources.</summary>
        public string[] SourceFiles { get; set; } = Array.Empty<string>();

        public string[] Defines { get; set; } = Array.Empty<string>();

        /// <summary>Absolute paths of the referenced DLLs.</summary>
        public string[] References { get; set; } = Array.Empty<string>();

        /// <summary>C# language version, for example "9.0".</summary>
        public string LanguageVersion { get; set; } = "";

        public bool AllowUnsafeCode { get; set; }

        /// <summary>Stryker mutator names to apply, for example "Arithmetic".</summary>
        public string[] MutatorTypes { get; set; } = Array.Empty<string>();

        /// <summary>
        /// A git revision, to mutate only the sources changed since the current branch left it, or "" to mutate all.
        /// </summary>
        public string Since { get; set; } = "";

        /// <summary>
        /// A regular expression for the sources that are not mutated, looked for in their path relative to the project with
        /// '/', or "" to leave none out.
        /// </summary>
        public string Exclude { get; set; } = "";

        /// <summary>True to only list the mutants without touching any file.</summary>
        public bool DryRun { get; set; }

        /// <summary>Absolute path of the session folder under Library.</summary>
        public string SessionDirectory { get; set; } = "";
    }
}
