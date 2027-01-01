using System;
using System.Collections.Generic;
using System.Linq;
using UniMutation.Worker.Generation;
using UniMutation.Worker.Protocol;

namespace UniMutation.Worker.Reporting
{
    /// <summary>
    /// Turns the runner's outcome for a mutant, or the generation's status when it did not run, into the status the
    /// Stryker report format knows.
    /// </summary>
    internal static class OutcomeMapping
    {
        public const string Killed = "Killed";
        public const string Survived = "Survived";
        public const string NoCoverage = "NoCoverage";
        public const string Timeout = "Timeout";
        public const string RuntimeError = "RuntimeError";
        public const string CompileError = "CompileError";
        public const string Ignored = "Ignored";
        public const string Pending = "Pending";

        /// <summary>The status reason of a mutant that the tests did not come to, although they run its code without mutants.</summary>
        public const string RunsOnceReason = "evaluated once: the tests did not run this code again with the mutant on";

        private static readonly IReadOnlyList<string> NoTests = Array.Empty<string>();

        /// <summary>
        /// Maps <paramref name="mutant"/> with its <paramref name="result"/>, or null when it did not run.
        /// </summary>
        /// <exception cref="InvalidReportInputException">The outcome or the generation's status is unknown, or a mutant
        /// that was not scheduled to run has a result.</exception>
        public static ReportedStatus Map(MutantRecord mutant, MutantResultRecord? result)
        {
            if (result == null)
            {
                switch (mutant.Status)
                {
                    case MutantRecords.Pending:
                        return new ReportedStatus(Pending, "not run", NoTests);
                    case MutantRecords.CompileError:
                        return new ReportedStatus(CompileError, mutant.StatusReason, NoTests);
                    case MutantRecords.Ignored:
                        return new ReportedStatus(Ignored, mutant.StatusReason, NoTests);
                    default:
                        throw new InvalidReportInputException("Mutant " + mutant.Id + " has the unknown status '" + mutant.Status + "'.");
                }
            }

            if (mutant.Status != MutantRecords.Pending)
            {
                throw new InvalidReportInputException(
                    "Mutant " + mutant.Id + " has a result but was " + mutant.Status + ", so it never ran.");
            }

            switch (result.Outcome)
            {
                case "Killed":
                    return new ReportedStatus(Killed, KilledReason(result), result.FailedTests);
                case "Survived":
                    return new ReportedStatus(Survived, "", NoTests);
                case "NoCoverage":
                    return new ReportedStatus(NoCoverage, "no test runs this code", NoTests);
                case "RunsOnce":
                    return new ReportedStatus(Ignored, RunsOnceReason, NoTests);
                case "TimeoutGuard":
                    // The guard throws inside the test that ran the mutant, so that test usually fails with it.
                    return new ReportedStatus(Timeout, "guard: " + result.GuardKind,
                        result.FailedTests.Length > 0 || result.StoppedBySetUp > 0 ? result.FailedTests : LastStarted(result));
                case "TimeoutRunDeadline":
                    // The tests that failed before the deadline detected the mutant as well as the one it stopped.
                    return new ReportedStatus(Timeout, "run deadline", result.FailedTests.Union(LastStarted(result)).ToArray());
                case "TimeoutWatchdog":
                    return new ReportedStatus(Timeout, "watchdog: " + result.Detail, LastStarted(result));
                case "LogFlood":
                    return new ReportedStatus(RuntimeError, "log flood: " + result.Detail, NoTests);
                case "MemoryLimit":
                    return new ReportedStatus(RuntimeError, "memory limit: " + result.Detail, NoTests);
                case "Crash":
                    return new ReportedStatus(RuntimeError, "editor exited: " + result.Detail, NoTests);
                case "RuntimeError":
                    return new ReportedStatus(RuntimeError, result.Detail, NoTests);
                default:
                    throw new InvalidReportInputException("Mutant " + mutant.Id + " has the unknown outcome '" + result.Outcome + "'.");
            }
        }

        private static string KilledReason(MutantResultRecord result)
        {
            string failed = result.FailedTests.Length + " test(s) failed";
            return result.StoppedBySetUp > 0 ? failed + ", a failed setup stopped " + result.StoppedBySetUp + " more" : failed;
        }

        // A timeout stops the test that was running, which is the best guess at the test that detected the mutant.
        private static IReadOnlyList<string> LastStarted(MutantResultRecord result)
        {
            return result.LastStartedTest.Length > 0 ? new[] { result.LastStartedTest } : NoTests;
        }
    }
}
