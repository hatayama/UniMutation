using System;
using NUnit.Framework;
using UniMutation.Editor.Running;
using UniMutation.Editor.Session;

namespace UniMutation.Editor.Tests.Session
{
    public class PreviousExitRecorderTests
    {
        /// <summary>
        /// When the previous Editor was not running anything, there is nothing to record, whatever the exit record says.
        /// </summary>
        [Test]
        public void Decide_NothingRunning_None()
        {
            PreviousExitDecision decision = PreviousExitRecorder.Decide(-2, "", "code=137 reason=stale", false);

            Assert.That(decision.Kind, Is.EqualTo(PreviousExitKind.None));
        }

        /// <summary>
        /// A baseline that did not finish leaves nothing to compare the mutants with, so the session stops. A crash has no
        /// limit of the watchdog behind it, so the reason is the record alone.
        /// </summary>
        [Test]
        public void Decide_BaselineCrashed_Fatal()
        {
            PreviousExitDecision decision = PreviousExitRecorder.Decide(-1, "", "code=139 reason=exited", false);

            Assert.That(decision.Kind, Is.EqualTo(PreviousExitKind.Fatal));
            Assert.That(decision.Detail, Is.EqualTo("baseline did not finish: code=139 reason=exited"));
        }

        /// <summary>
        /// A baseline that the watchdog stopped for a stale heartbeat may only have been slow, as with a very long
        /// --test-filter, so the reason names the option that gives it more time.
        /// </summary>
        [Test]
        public void Decide_BaselineStale_FatalNamesTheStaleLimit()
        {
            PreviousExitDecision decision = PreviousExitRecorder.Decide(-1, "", "code=137 reason=stale\n", false);

            Assert.That(decision.Kind, Is.EqualTo(PreviousExitKind.Fatal));
            Assert.That(decision.Detail, Does.StartWith("baseline did not finish: code=137 reason=stale ("));
            Assert.That(decision.Detail, Does.Contain("higher --stale-seconds"));
        }

        /// <summary>
        /// The Editor that compiled the mutated code still has the memory of that when it runs the tests, so they are not known to use too
        /// much until another Editor runs out of memory on them too.
        /// </summary>
        [Test]
        public void Decide_BaselineMemoryAfterSomethingElse_RunsAgain()
        {
            PreviousExitDecision decision = PreviousExitRecorder.Decide(-1, "", "code=137 reason=memory", true);

            Assert.That(decision.Kind, Is.EqualTo(PreviousExitKind.RunAgain));
            Assert.That(decision.Detail, Is.EqualTo("code=137 reason=memory"));
        }

        /// <summary>
        /// Only the memory of an Editor comes from what it did before. One that froze or crashed without mutants does so again.
        /// </summary>
        [TestCase("code=137 reason=stale")]
        [TestCase("code=139 reason=exited")]
        public void Decide_BaselineEndedOtherwiseAfterSomethingElse_Fatal(string lastExitText)
        {
            Assert.That(PreviousExitRecorder.Decide(-1, "", lastExitText, true).Kind, Is.EqualTo(PreviousExitKind.Fatal));
        }

        /// <summary>
        /// A baseline that the watchdog stopped for its memory use may fit under a higher limit, so the reason names that option.
        /// </summary>
        [Test]
        public void Decide_BaselineMemory_FatalNamesTheMemoryLimit()
        {
            PreviousExitDecision decision = PreviousExitRecorder.Decide(-1, "", "code=137 reason=memory", false);

            Assert.That(decision.Kind, Is.EqualTo(PreviousExitKind.Fatal));
            Assert.That(decision.Detail, Does.StartWith("baseline did not finish: code=137 reason=memory ("));
            Assert.That(decision.Detail, Does.Contain("higher --memory-limit-mb"));
        }

        /// <summary>
        /// Without an exit record, the watchdog was stopped together with the Editor, as by Ctrl+C. Nothing went wrong with the
        /// tests, so a resumed session runs them again, as every launch does.
        /// </summary>
        [Test]
        public void Decide_BaselineNoRecord_None()
        {
            PreviousExitDecision decision = PreviousExitRecorder.Decide(-1, "", " \n", false);

            Assert.That(decision.Kind, Is.EqualTo(PreviousExitKind.None));
        }

        /// <summary>
        /// An Editor the watchdog killed for a stale heartbeat froze on the mutant, and the record is kept as written
        /// without its line break.
        /// </summary>
        [Test]
        public void Decide_Stale_RecordsWatchdog()
        {
            AssertRecord(PreviousExitRecorder.Decide(5, "", "code=137 reason=stale\n", false), RunnerOutcome.TimeoutWatchdog, "code=137 reason=stale");
        }

        /// <summary>
        /// An Editor the watchdog killed for its memory use on the first mutant after the tests without mutants ran out of
        /// memory on that mutant.
        /// </summary>
        [Test]
        public void Decide_MemoryOnTheFirstMutant_RecordsMemoryLimit()
        {
            AssertRecord(PreviousExitRecorder.Decide(5, "", "code=137 reason=memory", false), RunnerOutcome.MemoryLimit, "code=137 reason=memory");
        }

        /// <summary>
        /// An Editor killed for its memory use on a mutant that ran after others may have filled up on the earlier ones, so
        /// the mutant runs again in the next Editor instead of being recorded.
        /// </summary>
        [Test]
        public void Decide_MemoryAfterAnotherMutant_RunsAgain()
        {
            PreviousExitDecision decision = PreviousExitRecorder.Decide(5, "", "code=137 reason=memory", true);

            Assert.That(decision.Kind, Is.EqualTo(PreviousExitKind.RunAgain));
            Assert.That(decision.Outcome, Is.EqualTo(""));
            Assert.That(decision.Detail, Is.EqualTo("code=137 reason=memory"));
        }

        /// <summary>
        /// Only a memory stop runs the mutant again: an Editor that froze after other mutants froze on this one.
        /// </summary>
        [Test]
        public void Decide_StaleAfterAnotherMutant_RecordsWatchdog()
        {
            AssertRecord(PreviousExitRecorder.Decide(5, "", "code=137 reason=stale", true), RunnerOutcome.TimeoutWatchdog, "code=137 reason=stale");
        }

        /// <summary>
        /// A mutant that was already being cancelled for its log keeps that outcome when the Editor then ran out of memory
        /// after other mutants, because the cancel reason is the cause.
        /// </summary>
        [Test]
        public void Decide_LogFloodThenMemoryAfterAnotherMutant_RecordsLogFlood()
        {
            AssertRecord(PreviousExitRecorder.Decide(5, "LogFlood", "code=137 reason=memory", true), RunnerOutcome.LogFlood, "code=137 reason=memory");
        }

        /// <summary>
        /// An Editor that exited by itself in the middle of a mutant crashed.
        /// </summary>
        [Test]
        public void Decide_Segfault_RecordsCrash()
        {
            AssertRecord(PreviousExitRecorder.Decide(5, "", "code=139 reason=exited", false), RunnerOutcome.Crash, "code=139 reason=exited");
        }

        /// <summary>
        /// The watchdog leaves a record of every Editor that ended by itself. Without one, the run was stopped from outside in the middle
        /// of the mutant, which has done nothing wrong and runs again.
        /// </summary>
        [TestCase(false)]
        [TestCase(true)]
        public void Decide_MutantNoRecord_None(bool hasEarlierMemory)
        {
            Assert.That(PreviousExitRecorder.Decide(5, "", " \n", hasEarlierMemory).Kind, Is.EqualTo(PreviousExitKind.None));
        }

        /// <summary>
        /// A mutant that had already run past its deadline keeps that outcome when the run was stopped from outside.
        /// </summary>
        [Test]
        public void Decide_RunDeadlineThenNoRecord_RecordsDeadline()
        {
            AssertRecord(PreviousExitRecorder.Decide(5, "RunDeadline", "", false), RunnerOutcome.TimeoutRunDeadline, "");
        }

        /// <summary>
        /// An Editor that froze while cancelling a run past its deadline is recorded as the deadline, the cause, rather
        /// than as the stale heartbeat that followed.
        /// </summary>
        [Test]
        public void Decide_RunDeadlineThenStale_RecordsDeadline()
        {
            AssertRecord(
                PreviousExitRecorder.Decide(5, "RunDeadline", "code=137 reason=stale", false), RunnerOutcome.TimeoutRunDeadline, "code=137 reason=stale");
        }

        /// <summary>
        /// An Editor that ran out of memory while cancelling a flooding run is recorded as the log flood, the cause.
        /// </summary>
        [Test]
        public void Decide_LogFloodThenMemory_RecordsLogFlood()
        {
            AssertRecord(PreviousExitRecorder.Decide(5, "LogFlood", "code=137 reason=memory", false), RunnerOutcome.LogFlood, "code=137 reason=memory");
        }

        /// <summary>
        /// An exit record without a reason is still a crash, and its text is kept for the report.
        /// </summary>
        [Test]
        public void Decide_MalformedRecord_RecordsCrash()
        {
            AssertRecord(PreviousExitRecorder.Decide(5, "", "garbage", false), RunnerOutcome.Crash, "garbage");
        }

        /// <summary>
        /// A cancel reason the runner never writes means the state is not one this version saved, so it is rejected
        /// rather than recorded as a crash.
        /// </summary>
        [Test]
        public void Decide_UnknownCancelReason_Throws()
        {
            Assert.Throws<ArgumentException>(() => PreviousExitRecorder.Decide(5, "Other", "code=137 reason=stale", false));
        }

        private static void AssertRecord(PreviousExitDecision decision, string outcome, string detail)
        {
            Assert.That(decision.Kind, Is.EqualTo(PreviousExitKind.Record));
            Assert.That(decision.Outcome, Is.EqualTo(outcome));
            Assert.That(decision.Detail, Is.EqualTo(detail));
        }
    }
}
