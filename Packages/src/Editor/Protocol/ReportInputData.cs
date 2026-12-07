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

        public string targetAssembly = "";

        public string unityVersion = "";

        /// <summary>Version of the UniMutation package that ran the session.</summary>
        public string frameworkVersion = "";

        /// <summary>The git revision the run was limited to the changes since, or "" when it mutated the whole target.</summary>
        public string since = "";

        /// <summary>The sources changed since that revision, relative to the project with '/'.</summary>
        public string[] changedFiles = Array.Empty<string>();

        /// <summary>Every mutant the worker generated, including those that did not run.</summary>
        public MutantRecordData[] mutants = Array.Empty<MutantRecordData>();

        public MutantResultData[] results = Array.Empty<MutantResultData>();

        /// <summary>The tests that ran in the baseline.</summary>
        public TestRecordData[] tests = Array.Empty<TestRecordData>();
    }
}
