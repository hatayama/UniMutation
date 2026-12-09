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

        /// <summary>A mutant with which every one of <paramref name="failedTests"/> failed by a check of its own.</summary>
        public static ReportedMutant Ran(int id, string outcome, params string[] failedTests)
        {
            return RanWithChecks(id, outcome, failedTests, failedTests);
        }

        /// <summary>A mutant with which only <paramref name="failedByCheck"/> failed by a check of their own.</summary>
        public static ReportedMutant RanWithChecks(int id, string outcome, string[] failedTests, string[] failedByCheck)
        {
            MutantRecord mutant = Mutant(id, "Pending", "");
            MutantResultRecord result = new MutantResultRecord
            {
                Id = id, Outcome = outcome, FailedTests = failedTests, FailedByCheck = failedByCheck, GuardKind = "Loop", Detail = "detail",
            };
            return new ReportedMutant(mutant, result, OutcomeMapping.Map(mutant, result));
        }

        /// <summary>A mutant of the given kind of code, with which only <paramref name="failedByCheck"/> failed by a check of their own.</summary>
        public static ReportedMutant RanIn(string kind, int id, string outcome, string[] failedTests, string[] failedByCheck)
        {
            ReportedMutant mutant = RanWithChecks(id, outcome, failedTests, failedByCheck);
            mutant.Mutant.Kind = kind;
            return mutant;
        }

        public static ReportedMutant NotRun(int id, string status, string reason)
        {
            MutantRecord mutant = Mutant(id, status, reason);
            return new ReportedMutant(mutant, null, OutcomeMapping.Map(mutant, null));
        }
    }
}
