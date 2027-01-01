using System;

namespace UniMutation.Worker.Protocol
{
    /// <summary>
    /// Everything the worker needs to write the reports after a run.
    /// </summary>
    internal sealed class ReportInput
    {
        public string ProjectRoot { get; set; } = "";

        public string[] TargetAssemblies { get; set; } = Array.Empty<string>();

        public string UnityVersion { get; set; } = "";

        /// <summary>UniMutation's version.</summary>
        public string FrameworkVersion { get; set; } = "";

        /// <summary>The regular expressions that chose the tests by name, or none when all the tests ran.</summary>
        public string[] TestFilters { get; set; } = Array.Empty<string>();

        /// <summary>The git revision the run was limited to the changes since, or "" when it mutated all the sources.</summary>
        public string Since { get; set; } = "";

        /// <summary>The sources changed since that revision, relative to the project with '/'.</summary>
        public string[] ChangedFiles { get; set; } = Array.Empty<string>();

        /// <summary>The changed C# files that are neither in a target nor in a test assembly, relative to the project with '/'.</summary>
        public string[] ChangedOutsideTargets { get; set; } = Array.Empty<string>();

        /// <summary>The regular expression for the sources that were not mutated, or "" when none were left out.</summary>
        public string Exclude { get; set; } = "";

        /// <summary>The regular expression for the code that was not mutated, or "" when none was left out.</summary>
        public string ExcludeCode { get; set; } = "";

        /// <summary>The folder of the earlier report whose missed mutants the run was limited to, or "" when it was not.</summary>
        public string OnlyMissed { get; set; } = "";

        /// <summary>What became of the mutants of that report.</summary>
        public MissedRecord Missed { get; set; } = new MissedRecord();

        /// <summary>The run only looked for tests that never fail, and stopped using a test once it had failed.</summary>
        public bool FindUselessTests { get; set; }

        /// <summary>
        /// Number of mutants after which the search stopped trying a test that had not failed a check, or 0 when the run was not
        /// a search.
        /// </summary>
        public int TriedLimit { get; set; }

        public MutantRecord[] Mutants { get; set; } = Array.Empty<MutantRecord>();

        public MutantResultRecord[] Results { get; set; } = Array.Empty<MutantResultRecord>();

        public TestRecord[] Tests { get; set; } = Array.Empty<TestRecord>();
    }
}
