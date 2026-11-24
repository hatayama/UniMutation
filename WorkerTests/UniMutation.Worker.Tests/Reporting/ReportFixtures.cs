using UniMutation.Worker.Protocol;
using UniMutation.Worker.Reporting;

namespace UniMutation.Worker.Tests.Reporting
{
    /// <summary>
    /// Builds mutants as the reports receive them, mapped the way the report builder maps them.
    /// </summary>
    internal static class ReportFixtures
    {
        public static MutantRecord Mutant(int id, string status, string reason)
        {
            return new MutantRecord
            {
                Id = id, FilePath = "/project/Assets/A.cs", RelativePath = "Assets/A.cs", MutatorName = "Arithmetic",
                OriginalText = "a + 1", Replacement = "a - 1", StartLine = 3, StartColumn = 27, EndLine = 3, EndColumn = 32,
                Status = status, StatusReason = reason,
            };
        }

        public static ReportedMutant Ran(int id, string outcome, params string[] failedTests)
        {
            MutantRecord mutant = Mutant(id, "Pending", "");
            MutantResultRecord result = new MutantResultRecord
            {
                Id = id, Outcome = outcome, FailedTests = failedTests, GuardKind = "Loop", Detail = "detail",
            };
            return new ReportedMutant(mutant, result, OutcomeMapping.Map(mutant, result));
        }

        public static ReportedMutant NotRun(int id, string status, string reason)
        {
            MutantRecord mutant = Mutant(id, status, reason);
            return new ReportedMutant(mutant, null, OutcomeMapping.Map(mutant, null));
        }
    }
}
