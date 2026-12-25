using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UniMutation.Editor.Protocol;
using UniMutation.Editor.Running;

namespace UniMutation.Editor.Tests.Running
{
    public class SearchedTestTests
    {
        private const string Name = "T.A";
        private const int No = SearchRound.NoMutant;

        /// <summary>
        /// A test that passes with a mutant has met it, and that counts right away.
        /// </summary>
        [Test]
        public void TakeIn_Passed_Counts()
        {
            SearchedTest test = NewTest();

            IReadOnlyList<MutantResultData> settled = test.TakeIn(Passed(1), 0);

            Assert.That(Described(settled), Is.EqualTo(new[] { "1 Survived" }));
            Assert.That(test.HasMet(1), Is.True);
            Assert.That(test.HasToPass, Is.False);
            Assert.That(test.IsDone, Is.False);
        }

        /// <summary>
        /// A test whose check failed is only done after it has passed without the mutant and failed with it once more. The test before
        /// it can have left something behind that made it fail, with another mutant.
        /// </summary>
        [Test]
        public void TakeIn_CheckFailedTwiceWithAPassBetween_IsDone()
        {
            SearchedTest test = NewTest();

            IReadOnlyList<MutantResultData> first = test.TakeIn(CheckFailed(1), 0);
            (bool, int, int) afterTheFirst = (test.HasToPass, test.FirstToFail, test.Doubted);
            IReadOnlyList<MutantResultData> passed = test.TakeInPass();
            (bool, int, int) afterThePass = (test.HasToPass, test.FirstToFail, test.Doubted);
            bool isDoneEarly = test.IsDone;
            IReadOnlyList<MutantResultData> last = test.TakeIn(CheckFailed(1), 1);

            Assert.That(first.Concat(passed), Is.Empty);
            Assert.That(afterTheFirst, Is.EqualTo((true, 1, No)));
            Assert.That(afterThePass, Is.EqualTo((false, No, 1)));
            Assert.That(isDoneEarly, Is.False);
            Assert.That(Described(last), Is.EqualTo(new[] { "1 Killed by check" }));
            Assert.That(test.IsDone, Is.True);
        }

        /// <summary>
        /// A check that fails with a mutant only once did not fail because of it. The test has met the mutant and goes on.
        /// </summary>
        [Test]
        public void TakeIn_PassesWhenItRunsWithTheMutantAgain_GoesOn()
        {
            SearchedTest test = NewTest();

            test.TakeIn(CheckFailed(1), 0);
            test.TakeInPass();
            IReadOnlyList<MutantResultData> last = test.TakeIn(Passed(1), 1);

            Assert.That(Described(last), Is.EqualTo(new[] { "1 Survived" }));
            Assert.That(test.IsDone, Is.False);
            Assert.That(test.Doubted, Is.EqualTo(No));
            Assert.That(test.Tried, Is.EqualTo(1));
        }

        /// <summary>
        /// A mutant that failed a check but does not run again, because it had to be stopped with another test, does not hold the test up.
        /// </summary>
        [Test]
        public void Forget_DoubtedMutant_GoesOnWithoutIt()
        {
            SearchedTest test = NewTest();
            test.TakeIn(CheckFailed(1), 0);
            test.TakeInPass();

            test.Forget(2);
            int stillDoubted = test.Doubted;
            test.Forget(1);

            Assert.That(stillDoubted, Is.EqualTo(1));
            Assert.That(test.Doubted, Is.EqualTo(No));
            Assert.That(test.HasMet(1), Is.True);
        }

        /// <summary>
        /// A failure without a check of the test, for example because the code threw, does not end the search for the test. It counts
        /// once the test passes again, with whatever mutant, because then nothing that was left behind had failed it.
        /// </summary>
        [Test]
        public void TakeIn_ThrewThenPassed_CountsBoth()
        {
            SearchedTest test = NewTest();

            IReadOnlyList<MutantResultData> first = test.TakeIn(Threw(1), 0);
            bool hasToPass = test.HasToPass;
            IReadOnlyList<MutantResultData> second = test.TakeIn(Passed(2), 1);

            Assert.That(first, Is.Empty);
            Assert.That(hasToPass, Is.False);
            Assert.That(Described(second), Is.EqualTo(new[] { "1 Killed", "2 Survived" }));
            Assert.That(test.IsDone, Is.False);
        }

        /// <summary>
        /// A test that keeps failing may do so because of something that was left behind, and would then fail with every mutant that is
        /// left. So it has to pass without one after a few failures in a row, and the first of them is the closest to the cause.
        /// </summary>
        [Test]
        public void HasToPass_SeveralFailuresInARow_BlamesTheFirst()
        {
            SearchedTest test = NewTest();
            int id = 0;
            while (!test.HasToPass)
            {
                id++;
                test.TakeIn(Threw(id), 10 + id);
            }

            (int, int) blamed = (test.FirstToFail, test.FailingSince);
            IReadOnlyList<MutantResultData> settled = test.TakeInPass();

            Assert.That(id, Is.EqualTo(3));
            Assert.That(blamed, Is.EqualTo((1, 11)));
            Assert.That(Described(settled), Is.EqualTo(new[] { "1 Killed", "2 Killed", "3 Killed" }));
            Assert.That(test.HasToPass, Is.False);
            Assert.That(test.Doubted, Is.EqualTo(No));
        }

        /// <summary>
        /// A check that fails after the code threw with another mutant: the pass without a mutant settles the earlier failure, and the
        /// check has to fail once more.
        /// </summary>
        [Test]
        public void TakeInPass_CheckFailedAfterAnotherFailure_SettlesTheOther()
        {
            SearchedTest test = NewTest();
            test.TakeIn(Threw(1), 0);
            test.TakeIn(CheckFailed(2), 1);

            IReadOnlyList<MutantResultData> settled = test.TakeInPass();

            Assert.That(Described(settled), Is.EqualTo(new[] { "1 Killed" }));
            Assert.That(test.Doubted, Is.EqualTo(2));
        }

        /// <summary>
        /// A run that had to be stopped, for example because the test never ended, counts right away: the mutant does not come back, so
        /// there is nothing to compare it with. The test did not run to its end, so it was not tried with the mutant.
        /// </summary>
        [Test]
        public void TakeIn_Stopped_CountsRightAway()
        {
            SearchedTest test = NewTest();

            IReadOnlyList<MutantResultData> settled = test.TakeIn(Stopped(1), 0);

            Assert.That(Described(settled), Is.EqualTo(new[] { "1 TimeoutRunDeadline" }));
            Assert.That(test.HasMet(1), Is.True);
            Assert.That(test.Tried, Is.EqualTo(0));
        }

        /// <summary>
        /// What stopped a test can be something that an earlier mutant left behind, and it would then be stopped with every mutant that is
        /// left. So it has to pass without one before it meets another. The result has counted already, so it does not count again.
        /// </summary>
        [Test]
        public void TakeIn_Stopped_HasToPass()
        {
            SearchedTest test = NewTest();

            test.TakeIn(Stopped(1), 7);
            (bool, int, int) blamed = (test.HasToPass, test.FirstToFail, test.FailingSince);
            IReadOnlyList<MutantResultData> settled = test.TakeInPass();

            Assert.That(blamed, Is.EqualTo((true, 1, 7)));
            Assert.That(settled, Is.Empty);
            Assert.That(test.HasToPass, Is.False);
            Assert.That(test.Doubted, Is.EqualTo(No));
        }

        /// <summary>
        /// A test that failed before it had to be stopped: the failure is closer to the cause than the stop, and it counts when the test
        /// passes without a mutant.
        /// </summary>
        [Test]
        public void TakeIn_StoppedAfterAFailure_BlamesTheFailure()
        {
            SearchedTest test = NewTest();
            test.TakeIn(Threw(1), 5);
            test.TakeIn(Stopped(2), 6);

            (bool, int, int) blamed = (test.HasToPass, test.FirstToFail, test.FailingSince);
            IReadOnlyList<MutantResultData> settled = test.TakeInPass();

            Assert.That(blamed, Is.EqualTo((true, 1, 5)));
            Assert.That(Described(settled), Is.EqualTo(new[] { "1 Killed" }));
        }

        /// <summary>
        /// A test has been tried with enough mutants after 100 results. One that a setup stopped did not try the test, but a test whose
        /// setup fails with nearly every mutant must come to an end too.
        /// </summary>
        [Test]
        public void HasTriedEnough_CountsTheMutantsThatTheTestRanWith()
        {
            SearchedTest tried = NewTest();
            Enumerable.Range(0, UselessTestSearch.EnoughMutants - 1).ToList().ForEach(id => tried.TakeIn(Passed(id), id));
            bool before = tried.HasTriedEnough;
            tried.TakeIn(Threw(500), 500);

            SearchedTest stopped = NewTest();
            Enumerable.Range(0, UselessTestSearch.EnoughMutants).ToList().ForEach(id => stopped.TakeIn(StoppedBySetUp(id), id));
            bool stoppedAsOften = stopped.HasTriedEnough;
            Enumerable.Range(1000, UselessTestSearch.EnoughMutants).ToList().ForEach(id => stopped.TakeIn(StoppedBySetUp(id), id));

            Assert.That(before, Is.False);
            Assert.That(tried.HasTriedEnough, Is.True);
            Assert.That(stoppedAsOften, Is.False);
            Assert.That(stopped.HasTriedEnough, Is.True);
        }

        /// <summary>
        /// A later launch of the Editor goes on where the last one stopped.
        /// </summary>
        [Test]
        public void Continue_TakesInWhatEarlierLaunchesFoundOut()
        {
            SearchedTest test = NewTest();

            test.Continue(UselessTestSearch.EnoughMutants - 1, new[] { 4, 5 });
            bool before = test.HasTriedEnough;
            test.TakeIn(Passed(6), 0);

            Assert.That(new[] { 4, 5, 6, 7 }.Select(test.HasMet), Is.EqualTo(new[] { true, true, true, false }));
            Assert.That(before, Is.False);
            Assert.That(test.HasTriedEnough, Is.True);
        }

        private static SearchedTest NewTest()
        {
            return new SearchedTest(Name, "T", 1, Array.Empty<int>(), Array.Empty<int>());
        }

        private static MutantResultData Passed(int id)
        {
            return new MutantResultData { id = id, outcome = RunnerOutcome.Survived, total = 1, passed = 1 };
        }

        private static MutantResultData Threw(int id)
        {
            return new MutantResultData { id = id, outcome = RunnerOutcome.Killed, failedTests = new[] { Name }, total = 1, passed = 0 };
        }

        private static MutantResultData CheckFailed(int id)
        {
            return new MutantResultData { id = id, outcome = RunnerOutcome.Killed, failedTests = new[] { Name }, failedByCheck = new[] { Name }, total = 1, passed = 0 };
        }

        private static MutantResultData Stopped(int id)
        {
            return new MutantResultData { id = id, outcome = RunnerOutcome.TimeoutRunDeadline, lastStartedTest = Name };
        }

        private static MutantResultData StoppedBySetUp(int id)
        {
            return new MutantResultData { id = id, outcome = RunnerOutcome.Killed, stoppedBySetUp = 1, total = 1, passed = 0 };
        }

        private static string[] Described(IEnumerable<MutantResultData> results)
        {
            return results.Select(result => result.id + " " + result.outcome + (result.failedByCheck.Length > 0 ? " by check" : "")).ToArray();
        }
    }
}
