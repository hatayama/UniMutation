using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Shouldly;
using UniMutation.Worker.Protocol;
using UniMutation.Worker.Reporting;

namespace UniMutation.Worker.Tests.Reporting
{
    [TestClass]
    public class OutcomeMappingTests
    {
        /// <summary>
        /// A killed mutant is Killed, says how many tests failed, and is killed by those tests.
        /// </summary>
        [TestMethod]
        public void Map_Killed_ListsFailedTests()
        {
            ReportedStatus status = OutcomeMapping.Map(Pending(), Result("Killed", new[] { "T.A", "T.B" }));

            status.Status.ShouldBe("Killed");
            status.StatusReason.ShouldBe("2 test(s) failed");
            status.KilledBy.ShouldBe(new[] { "T.A", "T.B" });
        }

        /// <summary>
        /// A mutant that only made a setup fail is Killed, but by no test: the tests of that setup did not run. The same holds
        /// when a guard stopped the setup.
        /// </summary>
        [TestMethod]
        [DataRow("Killed", "Killed", "0 test(s) failed, a failed setup stopped 3 more")]
        [DataRow("TimeoutGuard", "Timeout", "guard: Loop")]
        public void Map_OnlyASetupFailed_CreditsNoTest(string outcome, string expectedStatus, string expectedReason)
        {
            MutantResultRecord result = Result(outcome, Array.Empty<string>());
            result.GuardKind = "Loop";
            result.LastStartedTest = "T.Last";
            result.StoppedBySetUp = 3;

            ReportedStatus status = OutcomeMapping.Map(Pending(), result);

            status.Status.ShouldBe(expectedStatus);
            status.StatusReason.ShouldBe(expectedReason);
            status.KilledBy.ShouldBeEmpty();
        }

        /// <summary>
        /// A surviving mutant is Survived with no reason and no killer.
        /// </summary>
        [TestMethod]
        public void Map_Survived_HasNoReasonOrKiller()
        {
            ReportedStatus status = OutcomeMapping.Map(Pending(), Result("Survived", Array.Empty<string>()));

            status.Status.ShouldBe("Survived");
            status.StatusReason.ShouldBe("");
            status.KilledBy.ShouldBeEmpty();
        }

        /// <summary>
        /// A mutant that was not run because no test runs its code is NoCoverage, which tells it from one the tests ran
        /// without noticing.
        /// </summary>
        [TestMethod]
        public void Map_NoCoverage_SaysThatNoTestRunsTheCode()
        {
            ReportedStatus status = OutcomeMapping.Map(Pending(), Result("NoCoverage", Array.Empty<string>()));

            status.Status.ShouldBe("NoCoverage");
            status.StatusReason.ShouldBe("no test runs this code");
            status.KilledBy.ShouldBeEmpty();
        }

        /// <summary>
        /// A mutant in code that the tests did not run again is not a survivor, which would read as if a test was missing.
        /// </summary>
        [TestMethod]
        public void Map_RunsOnce_IsIgnored()
        {
            ReportedStatus status = OutcomeMapping.Map(Pending(), Result("RunsOnce", Array.Empty<string>()));

            status.Status.ShouldBe("Ignored");
            status.StatusReason.ShouldBe("evaluated once: the tests did not run this code again with the mutant on");
            status.KilledBy.ShouldBeEmpty();
        }

        /// <summary>
        /// A guard timeout names the guard and credits the failed tests.
        /// </summary>
        [TestMethod]
        public void Map_TimeoutGuard_CreditsFailedTests()
        {
            MutantResultRecord result = Result("TimeoutGuard", new[] { "T.A" });
            result.GuardKind = "Loop";
            result.LastStartedTest = "T.Other";

            ReportedStatus status = OutcomeMapping.Map(Pending(), result);

            status.Status.ShouldBe("Timeout");
            status.StatusReason.ShouldBe("guard: Loop");
            status.KilledBy.ShouldBe(new[] { "T.A" });
        }

        /// <summary>
        /// A guard timeout without failed tests credits the last test that started, and nobody when that is unknown.
        /// </summary>
        [TestMethod]
        [DataRow("T.Last", new[] { "T.Last" })]
        [DataRow("", new string[0])]
        public void Map_TimeoutGuardWithoutFailedTests_CreditsLastStartedTest(string lastStarted, string[] expected)
        {
            MutantResultRecord result = Result("TimeoutGuard", Array.Empty<string>());
            result.GuardKind = "Entry";
            result.LastStartedTest = lastStarted;

            ReportedStatus status = OutcomeMapping.Map(Pending(), result);

            status.Status.ShouldBe("Timeout");
            status.StatusReason.ShouldBe("guard: Entry");
            status.KilledBy.ShouldBe(expected);
        }

        /// <summary>
        /// A run the deadline cancelled is Timeout. It is credited to the tests that had failed by then and to the one that
        /// was running, once each.
        /// </summary>
        [TestMethod]
        [DataRow(new[] { "T.A", "T.B" }, "T.Last", new[] { "T.A", "T.B", "T.Last" })]
        [DataRow(new[] { "T.A", "T.Last" }, "T.Last", new[] { "T.A", "T.Last" })]
        [DataRow(new[] { "T.A" }, "", new[] { "T.A" })]
        [DataRow(new string[0], "T.Last", new[] { "T.Last" })]
        [DataRow(new string[0], "", new string[0])]
        public void Map_RunDeadline_CreditsTheFailedAndTheLastStartedTests(string[] failed, string lastStarted, string[] expected)
        {
            MutantResultRecord result = Result("TimeoutRunDeadline", failed);
            result.LastStartedTest = lastStarted;

            ReportedStatus status = OutcomeMapping.Map(Pending(), result);

            status.Status.ShouldBe("Timeout");
            status.StatusReason.ShouldBe("run deadline");
            status.KilledBy.ShouldBe(expected);
        }

        /// <summary>
        /// A watchdog timeout is Timeout, credited to the last started test when it is known, and its reason carries the
        /// detail.
        /// </summary>
        [TestMethod]
        [DataRow("TimeoutWatchdog", "watchdog: no heartbeat for 60s", "T.Last", new[] { "T.Last" })]
        [DataRow("TimeoutWatchdog", "watchdog: no heartbeat for 60s", "", new string[0])]
        public void Map_WatchdogTimeout_CreditsLastStartedTest(string outcome, string reason, string lastStarted, string[] expected)
        {
            MutantResultRecord result = Result(outcome, new[] { "T.Ignored" });
            result.LastStartedTest = lastStarted;
            result.Detail = "no heartbeat for 60s";

            ReportedStatus status = OutcomeMapping.Map(Pending(), result);

            status.Status.ShouldBe("Timeout");
            status.StatusReason.ShouldBe(reason);
            status.KilledBy.ShouldBe(expected);
        }

        /// <summary>
        /// Log floods, memory limits, crashes and runtime errors are RuntimeError with no killer, and the reason carries
        /// the detail.
        /// </summary>
        [TestMethod]
        [DataRow("LogFlood", "log flood: 10000 lines")]
        [DataRow("MemoryLimit", "memory limit: 10000 lines")]
        [DataRow("Crash", "editor exited: 10000 lines")]
        [DataRow("RuntimeError", "10000 lines")]
        public void Map_RuntimeErrors_CarryDetail(string outcome, string reason)
        {
            MutantResultRecord result = Result(outcome, new[] { "T.A" });
            result.Detail = "10000 lines";
            result.LastStartedTest = "T.Last";

            ReportedStatus status = OutcomeMapping.Map(Pending(), result);

            status.Status.ShouldBe("RuntimeError");
            status.StatusReason.ShouldBe(reason);
            status.KilledBy.ShouldBeEmpty();
        }

        /// <summary>
        /// Without a result, a mutant keeps the generation's status and reason, and a pending one was not run.
        /// </summary>
        [TestMethod]
        [DataRow("CompileError", "rolled back: does not compile", "CompileError", "rolled back: does not compile")]
        [DataRow("Ignored", "static context: evaluated once", "Ignored", "static context: evaluated once")]
        [DataRow("Pending", "", "Pending", "not run")]
        public void Map_NoResult_UsesCatalog(string catalogStatus, string catalogReason, string status, string reason)
        {
            MutantRecord mutant = Pending();
            mutant.Status = catalogStatus;
            mutant.StatusReason = catalogReason;

            ReportedStatus reported = OutcomeMapping.Map(mutant, null);

            reported.Status.ShouldBe(status);
            reported.StatusReason.ShouldBe(reason);
            reported.KilledBy.ShouldBeEmpty();
        }

        /// <summary>
        /// Without a result, a status the generation never writes, including an empty one, means the input is broken;
        /// it would otherwise reach the report as a status outside the schema.
        /// </summary>
        [TestMethod]
        [DataRow("")]
        [DataRow("Killed")]
        [DataRow("Bogus")]
        public void Map_NoResultUnknownCatalogStatus_Throws(string catalogStatus)
        {
            MutantRecord mutant = Pending();
            mutant.Status = catalogStatus;

            Should.Throw<InvalidReportInputException>(() => OutcomeMapping.Map(mutant, null));
        }

        /// <summary>
        /// An outcome the runner never writes means the input is broken; it is not mapped to a guess.
        /// </summary>
        [TestMethod]
        public void Map_UnknownOutcome_Throws()
        {
            Should.Throw<InvalidReportInputException>(() => OutcomeMapping.Map(Pending(), Result("Exploded", Array.Empty<string>())));
        }

        /// <summary>
        /// Only pending mutants run, so a result for a mutant the generation did not schedule means the input is broken.
        /// </summary>
        [TestMethod]
        public void Map_ResultForMutantThatDidNotRun_Throws()
        {
            MutantRecord mutant = Pending();
            mutant.Status = "CompileError";

            Should.Throw<InvalidReportInputException>(() => OutcomeMapping.Map(mutant, Result("Killed", new[] { "T.A" })));
        }

        private static MutantRecord Pending()
        {
            return new MutantRecord { Id = 3, Status = "Pending" };
        }

        private static MutantResultRecord Result(string outcome, string[] failedTests)
        {
            return new MutantResultRecord { Id = 3, Outcome = outcome, FailedTests = failedTests };
        }
    }
}
