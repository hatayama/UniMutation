using System;

namespace UniMutation.Editor.Protocol
{
    /// <summary>
    /// Everything the worker needs to write the reports of a finished session. The field names are the worker's
    /// protocol names.
    /// </summary>
    [Serializable]
    internal sealed class ReportInputData
    {
        public string projectRoot = "";

        public string[] targetAssemblies = Array.Empty<string>();

        public string unityVersion = "";

        /// <summary>Version of the UniMutation package that ran the session.</summary>
        public string frameworkVersion = "";

        /// <summary>The regular expressions that chose the tests by name, or none when all the tests ran.</summary>
        public string[] testFilters = Array.Empty<string>();

        /// <summary>The git revision the run was limited to the changes since, or "" when it mutated all the sources.</summary>
        public string since = "";

        /// <summary>The sources changed since that revision, relative to the project with '/'.</summary>
        public string[] changedFiles = Array.Empty<string>();

        /// <summary>The changed C# files that are neither in a target nor in a test assembly, relative to the project with '/'.</summary>
        public string[] changedOutsideTargets = Array.Empty<string>();

        /// <summary>The regular expression for the sources that were not mutated, or "" when none were left out.</summary>
        public string exclude = "";

        /// <summary>The regular expression for the code that was not mutated, or "" when none was left out.</summary>
        public string excludeCode = "";

        /// <summary>The folder of the earlier report whose missed mutants the run was limited to, or "" when it was not.</summary>
        public string onlyMissed = "";

        /// <summary>What became of the mutants of that report.</summary>
        public MissedData missed = new MissedData();

        /// <summary>The run only looked for tests that never fail, and stopped using a test once it had failed.</summary>
        public bool findUselessTests;

        /// <summary>
        /// Number of mutants after which the search stopped trying a test that had not failed a check, or 0 when the run was not
        /// a search.
        /// </summary>
        public int triedLimit;

        /// <summary>Every mutant the worker generated, including those that did not run.</summary>
        public MutantRecordData[] mutants = Array.Empty<MutantRecordData>();

        public MutantResultData[] results = Array.Empty<MutantResultData>();

        /// <summary>The tests that ran in the baseline.</summary>
        public TestRecordData[] tests = Array.Empty<TestRecordData>();
    }
}
