using System;

namespace UniMutation.Worker.Protocol
{
    /// <summary>
    /// Everything the worker needs to write the reports after a run.
    /// </summary>
    internal sealed class ReportInput
    {
        public string ProjectRoot { get; set; } = "";

        public string TargetAssembly { get; set; } = "";

        public string UnityVersion { get; set; } = "";

        /// <summary>UniMutation's version.</summary>
        public string FrameworkVersion { get; set; } = "";

        public MutantRecord[] Mutants { get; set; } = Array.Empty<MutantRecord>();

        public MutantResultRecord[] Results { get; set; } = Array.Empty<MutantResultRecord>();

        public TestRecord[] Tests { get; set; } = Array.Empty<TestRecord>();
    }
}
