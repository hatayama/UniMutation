using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UniMutation.Editor.Protocol;
using UniMutation.Editor.Running;

namespace UniMutation.Editor.Tests.Running
{
    public class UselessTestSearchTests
    {
        private const double GuardSeconds = 2;

        private readonly List<TestSetup> setups = new List<TestSetup>();
        private readonly Dictionary<int, string> kinds = new Dictionary<int, string>();

        [SetUp]
        public void SetUp()
        {
            setups.Clear();
            kinds.Clear();
        }

        /// <summary>
        /// Every test runs in the same round with a mutant that it reaches, and each with another one.
        /// </summary>
        [Test]
        public void Next_EveryTestHasAMutantOfItsOwn()
        {
            Test("F.A", 0, 1, 2);
            Test("F.B", 1, 2);
            Test("G.C", 2);

            SearchRound round = Search().NextOrNull();

            Assert.That(round.HasMutants, Is.True);
            Assert.That(Described(round), Is.EqualTo("F.A=0,F.B=1,G.C=2"));
        }

        /// <summary>
        /// Of the tests that wait for the same mutant, the one with the fewest others takes it, so that the others still find one.
        /// </summary>
        [Test]
        public void Next_TestWithFewMutants_ChoosesFirst()
        {
            Test("F.A", 0, 1);
            Test("F.B", 0);

            Assert.That(Described(Search().NextOrNull()), Is.EqualTo("F.A=1,F.B=0"));
        }

        /// <summary>
        /// A test meets first the mutants of the kind of code that made the checks of other tests fail.
        /// </summary>
        [Test]
        public void Next_TakesTheMutantThatACheckIsLikelyToNotice()
        {
            Test("F.A", 0, 1);
            Test("F.B", 2);
            Test("F.C", 3);
            kinds[0] = kinds[2] = "Precondition";
            kinds[1] = kinds[3] = "WholeBody";
            UselessTestSearch search = Search();

            search.Learn(Threw(2, "F.B"));
            search.Learn(CheckFailed(3, "F.C"));

            Assert.That(search.NextOrNull().MutantOf("F.A"), Is.EqualTo(1));
        }

        /// <summary>
        /// Of two mutants that the checks of as many tests noticed, the one that hung with none of them comes first, because the test is
        /// likely to be done with it sooner.
        /// </summary>
        [Test]
        public void Next_MutantThatHungSometimes_ComesAfterOneThatNeverDid()
        {
            Test("F.A", 0, 1);
            UselessTestSearch search = Search();
            string[] noticed = Enumerable.Range(0, 9).Select(test => "G." + test).ToArray();

            search.Learn(new MutantResultData
            {
                id = 0, outcome = RunnerOutcome.TimeoutGuard, failedTests = noticed.Append("G.Hung").ToArray(), failedByCheck = noticed, total = 20,
            });
            search.Learn(new MutantResultData { id = 1, outcome = RunnerOutcome.Killed, failedTests = noticed, failedByCheck = noticed, total = 20 });

            Assert.That(search.NextOrNull().MutantOf("F.A"), Is.EqualTo(1));
        }

        /// <summary>
        /// A mutant that has not run yet can hang, and would then hang every test that has it. So one test runs with it first, and the
        /// others follow in the next round.
        /// </summary>
        [Test]
        public void Next_MutantThatHasNotRun_IsGivenToOneTest()
        {
            Test("F.A", 0);
            Test("F.B", 0);
            Test("F.C", 0);

            Assert.That(Rounds(Search(), (test, id) => Passed(id)), Is.EqualTo(new[] { "F.A=0", "F.B=0,F.C=0" }));
        }

        /// <summary>
        /// A mutant that hung with one test comes after all the others, and one test at a time meets it.
        /// </summary>
        [Test]
        public void Next_MutantThatHung_ComesLast()
        {
            Test("F.A", 0);
            Test("F.B", 0, 1);
            Test("F.C", 0, 2);

            IReadOnlyList<string> rounds = Rounds(Search(), (test, id) => id == 0 ? Hung(0, test) : Passed(id));

            Assert.That(rounds, Is.EqualTo(new[] { "F.A=0,F.B=1,F.C=2", "F.B=0", "F.C=0", "without F.A,F.B,F.C" }));
        }

        /// <summary>
        /// A test that has met several other mutants is not tried with one that is likely to hang. It takes as long as dozens of others,
        /// and a test that hangs does not get to its checks.
        /// </summary>
        [Test]
        public void Next_MutantThatHung_IsLeftOutForATestThatMetSeveral()
        {
            Test("F.A", 0);
            Test("F.B", Enumerable.Range(0, 12).ToArray());

            IReadOnlyList<string> rounds = Rounds(Search(), (test, id) => id == 0 ? Hung(0, test) : Passed(id));

            Assert.That(rounds.Count(round => round.Contains("F.B=")), Is.EqualTo(11));
            Assert.That(rounds.Any(round => round.Contains("F.B=0")), Is.False);
        }

        /// <summary>
        /// A mutant that had to be stopped, for example because the tests never ended, does not come back, whatever test reaches it.
        /// </summary>
        [Test]
        public void Next_MutantThatWasStopped_DoesNotComeBack()
        {
            Test("F.A", 0, 1);
            Test("F.B", 0);
            UselessTestSearch search = Search();

            search.Learn(new MutantResultData { id = 0, outcome = RunnerOutcome.TimeoutRunDeadline });

            Assert.That(Rounds(search, (test, id) => Passed(id)), Is.EqualTo(new[] { "F.A=1" }));
        }

        /// <summary>
        /// The tests of one round take about a minute, because what it finds out is lost when the Editor freezes. The tests that found no
        /// room come first in the next one. One that takes longer alone still runs.
        /// </summary>
        [Test]
        public void Next_SlowTests_TakeTurns()
        {
            Test("F.A", 0, 10);
            Test("F.B", 1, 11);
            Test("G.C", 2);
            Test("G.D", 3);
            Test("H.E", 4);
            setups.ForEach(test => test.Seconds = test.Name == "H.E" ? 500 : 40);

            Assert.That(
                Rounds(Search(), (test, id) => Passed(id)), Is.EqualTo(new[] { "F.A=0,F.B=1", "G.C=2,G.D=3", "H.E=4", "F.A=10,F.B=11" }));
        }

        /// <summary>
        /// The slow tests of one fixture take turns too, whatever the number of their mutants.
        /// </summary>
        [Test]
        public void Next_SlowTestsOfAFixture_TakeTurns()
        {
            Test("F.A", 0, 1, 2);
            Test("F.B", 3, 4);
            Test("F.C", 5, 6);
            setups.ForEach(test => test.Seconds = 40);

            Assert.That(
                Rounds(Search(), (test, id) => Passed(id)), Is.EqualTo(new[] { "F.B=3,F.C=5", "F.A=0,F.B=4", "F.A=1,F.C=6", "F.A=2" }));
        }

        /// <summary>
        /// A test that passed with half of its mutants goes on with those that the fewest tests reach. One that shares a large setup
        /// with others would otherwise come to its end there, without ever meeting a mutant in the code that it is about.
        /// </summary>
        [Test]
        public void Next_TestThatMetManySharedMutants_GoesOnWithThoseOfItsOwn()
        {
            int[] shared = Enumerable.Range(0, 2 * UselessTestSearch.EnoughMutants).ToArray();
            int[] own = { 1000, 1001 };
            Test("F.A", shared.Concat(own).ToArray());
            Test("G.B", shared);
            int[] noticed = Enumerable.Range(400, 400).ToArray();
            foreach (int id in shared.Concat(noticed))
            {
                kinds[id] = "WholeBody";
            }

            UselessTestSearch search = Search();
            noticed.ToList().ForEach(id => search.Learn(CheckFailed(id, "H.C")));
            Enumerable.Range(800, 100).ToList().ForEach(id => search.Learn(Passed(id)));
            List<int> met = new List<int>();
            for (SearchRound round = search.NextOrNull(); round != null; round = search.NextOrNull())
            {
                met.Add(round.MutantOf("F.A"));
                Record(search, round, (test, id) => Passed(id));
            }

            Assert.That(met.Take(UselessTestSearch.EnoughMutants / 2).Intersect(own), Is.Empty);
            Assert.That(met.Skip(UselessTestSearch.EnoughMutants / 2).Take(2), Is.EqualTo(own));
        }

        /// <summary>
        /// A mutant that the one-time setup of a fixture runs has to be on for the whole fixture. The tests meet it after those of
        /// their own, all of them together once one of them has run with it.
        /// </summary>
        [Test]
        public void Next_MutantOfAOneTimeSetUp_IsOnForTheWholeFixture()
        {
            Test("F.A", 0);
            Test("F.B", 1);
            Test("F.C");
            Around("F", 2);
            Test("G.D", 3);
            UselessTestSearch search = Search();

            List<string> rounds = new List<string>();
            for (SearchRound round = search.NextOrNull(); round != null; round = search.NextOrNull())
            {
                rounds.Add(Described(round) + " F:" + round.MutantOfFixture("F") + " G:" + round.MutantOfFixture("G"));
                Record(search, round, (test, id) => Passed(id));
            }

            Assert.That(rounds, Is.EqualTo(new[] { "F.A=0,F.B=1,G.D=3 F:-1 G:-1", "F.C=2 F:2 G:-1", "F.A=2,F.B=2 F:2 G:-1" }));
        }

        /// <summary>
        /// A test that has met a mutant of the one-time setup does not run while the mutant is on for the other tests of the fixture.
        /// </summary>
        [Test]
        public void Next_MutantOfAOneTimeSetUp_LeavesOutTheTestsThatMetIt()
        {
            Test("F.A");
            Test("F.B");
            Around("F", 0, 1);
            UselessTestSearch search = Search();
            search.Learn(Passed(0));
            search.Learn(Passed(1));

            search.Continue("F.B", 1, new[] { 0 }, Array.Empty<int>());

            Assert.That(Rounds(search, (test, id) => Passed(id)), Is.EqualTo(new[] { "F.A=0", "F.A=1,F.B=1" }));
        }

        /// <summary>
        /// While tests of a fixture wait for a mutant that another one has in this round, the fixture does not switch to those of its
        /// one-time setup. The first of them would only run with one test, and nothing else of the fixture in the same round.
        /// </summary>
        [Test]
        public void Next_TestsWaitForAMutantOfTheirOwn_DoNotSwitchToTheSetUp()
        {
            Test("F.A", 0);
            Test("F.B", 0);
            Test("F.C", 0);
            Around("F", 1);

            Assert.That(Rounds(Search(), (test, id) => Passed(id)).Take(2), Is.EqualTo(new[] { "F.A=0", "F.B=0,F.C=0" }));
        }

        /// <summary>
        /// A check that failed with a mutant of the one-time setup has to fail with it once more, with the mutant on for the whole
        /// fixture again.
        /// </summary>
        [Test]
        public void Next_CheckFailedWithAMutantOfAOneTimeSetUp_RepeatsItForTheFixture()
        {
            Test("F.A");
            Around("F", 0);
            UselessTestSearch search = Search();
            Record(search, search.NextOrNull(), (test, id) => CheckFailed(id, test));
            Record(search, search.NextOrNull(), (test, id) => Passed(id));

            SearchRound round = search.NextOrNull();
            IReadOnlyList<string> settled = Record(search, round, (test, id) => CheckFailed(id, test));

            Assert.That((round.HasMutants, round.MutantOf("F.A"), round.MutantOfFixture("F")), Is.EqualTo((true, 0, 0)));
            Assert.That(settled, Is.EqualTo(new[] { "F.A 0 Killed" }));
        }

        /// <summary>
        /// A test whose check failed runs without the mutant, once more with it, and then never again. Its result counts only then.
        /// </summary>
        [Test]
        public void Record_CheckFailedAgain_EndsTheTest()
        {
            Test("F.A", 0, 1);
            UselessTestSearch search = Search();
            List<string> rounds = new List<string>();
            List<string> settled = new List<string>();
            for (SearchRound round = search.NextOrNull(); round != null; round = search.NextOrNull())
            {
                rounds.Add(Described(round));
                bool hasMutants = round.HasMutants;
                settled.AddRange(Record(search, round, (test, id) => hasMutants ? CheckFailed(id, test) : Passed(id)));
            }

            Assert.That(rounds, Is.EqualTo(new[] { "F.A=0", "without F.A", "F.A=0" }));
            Assert.That(settled, Is.EqualTo(new[] { "F.A 0 Killed" }));
            Assert.That(search.IsEditorBroken, Is.False);
        }

        /// <summary>
        /// A test that failed with a mutant before it got to its checks, because of what another mutant had left behind, meets the mutant
        /// once more after all the others. Its check then notices the mutant, so the test does not end up as one that checks nothing.
        /// </summary>
        [Test]
        public void Next_FailedOnceWithoutACheck_MeetsTheMutantAgainAtTheEnd()
        {
            Test("F.A", 0, 1);
            int runs = 0;

            IReadOnlyList<string> rounds = Rounds(Search(), (test, id) =>
            {
                runs += id == 0 ? 1 : 0;
                return id == 1 ? Passed(1) : runs == 1 ? Threw(0, test) : CheckFailed(0, test);
            });

            Assert.That(rounds, Is.EqualTo(new[] { "F.A=0", "F.A=1", "F.A=0", "without F.A", "F.A=0" }));
        }

        /// <summary>
        /// A test that fails without a check each time runs twice with the mutant and no more, also when it is a mutant of the one-time
        /// setup, which the tests of the fixture meet together both times.
        /// </summary>
        [TestCase(false)]
        [TestCase(true)]
        public void Next_FailsWithoutACheckAgain_IsOver(bool isInTheSetUp)
        {
            Test("F.A", isInTheSetUp ? Array.Empty<int>() : new[] { 0 });
            Test("F.B", isInTheSetUp ? Array.Empty<int>() : new[] { 0 });
            Around("F", isInTheSetUp ? new[] { 0 } : Array.Empty<int>());
            UselessTestSearch search = Search();
            search.Learn(Passed(0));

            IReadOnlyList<string> rounds = Rounds(search, (test, id) => Threw(id, test));

            Assert.That(rounds, Is.EqualTo(new[] { "F.A=0,F.B=0", "without F.A,F.B", "F.A=0,F.B=0", "without F.A,F.B" }));
        }

        /// <summary>
        /// A test that a setup stopped has not run with the mutant. The setup can have failed because of what another mutant left behind, so
        /// the test meets the mutant again, and only when the setup fails once more it goes on without it.
        /// </summary>
        [TestCase(1, "F.A=0;without F.A;F.A=0")]
        [TestCase(2, "F.A=0;without F.A;F.A=0;without F.A")]
        public void Next_SetUpStoppedTheTest_MeetsTheMutantAgain(int stops, string expected)
        {
            Test("F.A", 0);
            int runs = 0;

            IReadOnlyList<string> rounds = Rounds(Search(), (test, id) => ++runs <= stops ? StoppedBySetUp(id) : Passed(id));

            Assert.That(string.Join(";", rounds), Is.EqualTo(expected));
        }

        /// <summary>
        /// A test whose check failed does not wait for its mutant when that had to be stopped with another test in the meantime.
        /// </summary>
        [Test]
        public void Record_MutantStoppedBeforeTheCheckFailedAgain_EndsTheTest()
        {
            Test("F.A", 0);
            Test("F.B", 0);
            UselessTestSearch search = Search();
            Record(search, search.NextOrNull(), (test, id) => CheckFailed(id, test));
            Record(search, search.NextOrNull(), (test, id) => Passed(id));

            SearchRound round = search.NextOrNull();
            search.Record(round, new[] { ("F.B", new MutantResultData { id = 0, outcome = RunnerOutcome.TimeoutRunDeadline }) });

            Assert.That(Described(round), Is.EqualTo("F.A=0,F.B=0"));
            Assert.That(Rounds(search, (test, id) => Passed(id)), Is.EqualTo(new[] { "without F.B" }));
        }

        /// <summary>
        /// Right after a round in which a check failed, the tests that failed run without mutants, also those whose code only threw. No
        /// other test runs then, because its mutant could leave something behind that fails them.
        /// </summary>
        [Test]
        public void Next_CheckFailed_RunsAllThatFailedWithoutMutants()
        {
            Test("F.A", 0, 10);
            Test("F.B", 1, 11);
            Test("F.C", 2, 12);
            UselessTestSearch search = Search();
            Record(search, search.NextOrNull(), (test, id) => id == 0 ? CheckFailed(0, test) : id == 1 ? Threw(1, test) : Passed(id));

            SearchRound round = search.NextOrNull();
            IReadOnlyList<string> settled = Record(search, round, (test, id) => Passed(id));

            Assert.That(Described(round), Is.EqualTo("without F.A,F.B"));
            Assert.That((round.MutantOf("F.A"), round.MutantOf("F.B")), Is.EqualTo((0, 1)));
            Assert.That(settled, Is.EqualTo(new[] { "F.B 1 Killed" }));
            Assert.That(Described(search.NextOrNull()), Is.EqualTo("F.A=0,F.B=11,F.C=12"));
        }

        /// <summary>
        /// After a test had to be stopped it runs without its mutant. When an earlier mutant has left something behind that stops the test,
        /// every other one would seem to do so too, and would not run again.
        /// </summary>
        [Test]
        public void Next_TestWasStopped_RunsItWithoutItsMutant()
        {
            Test("F.A", 0, 10);
            Test("F.B", 1, 11);
            UselessTestSearch search = Search();
            search.Record(search.NextOrNull(), new[] { ("F.A", Stopped(0)) });

            SearchRound round = search.NextOrNull();
            IReadOnlyList<string> settled = Record(search, round, (test, id) => Passed(id));

            Assert.That(Described(round), Is.EqualTo("without F.A"));
            Assert.That(round.MutantOf("F.A"), Is.EqualTo(0));
            Assert.That(settled, Is.Empty);
            Assert.That(Described(search.NextOrNull()), Is.EqualTo("F.A=10,F.B=1"));
        }

        /// <summary>
        /// When a round without mutants has to be stopped too, the tests after that one have not run. The first failure of all is still the
        /// closest to the cause, also when it is one of theirs. Otherwise its mutant would do the same in the next Editor.
        /// </summary>
        [Test]
        public void Record_StoppedWithoutAMutant_BlamesTheFirstFailureOfAll()
        {
            Test("F.A", 0, 10);
            Test("F.B", 1, 11);
            UselessTestSearch search = Search();
            Record(search, search.NextOrNull(), (test, id) => test == "F.B" ? Threw(id, test) : Passed(id));
            search.Record(search.NextOrNull(), new[] { ("F.A", Stopped(10)) });

            SearchRound round = search.NextOrNull();
            IReadOnlyList<(string Test, MutantResultData Result)> settled = search.Record(round, new[] { ("F.A", Stopped(10)) });

            Assert.That(Described(round), Is.EqualTo("without F.A,F.B"));
            Assert.That(search.IsEditorBroken, Is.True);
            Assert.That(
                settled.Select(result => (result.Test, result.Result.id, result.Result.outcome)),
                Is.EqualTo(new[] { ("F.B", 1, RunnerOutcome.RuntimeError) }));
            Assert.That(search.FailedWithoutMutants, Is.EqualTo(new[] { "F.A" }));
        }

        /// <summary>
        /// The search does not end before a test that failed with its last mutant has passed without one, because its failure would not
        /// count.
        /// </summary>
        [Test]
        public void Next_LastMutantFailed_RunsTheTestWithoutIt()
        {
            Test("F.A", 0);
            UselessTestSearch search = Search();
            Record(search, search.NextOrNull(), (test, id) => Hung(0, test));

            SearchRound round = search.NextOrNull();
            IReadOnlyList<string> settled = Record(search, round, (test, id) => Passed(id));

            Assert.That(Described(round), Is.EqualTo("without F.A"));
            Assert.That(settled, Is.EqualTo(new[] { "F.A 0 TimeoutGuard" }));
            Assert.That(search.NextOrNull(), Is.Null);
        }

        /// <summary>
        /// What a mutant left behind can also fail a test without a mutant just once, such as an error that a background task logs only then.
        /// So the tests that failed run once more, and when they pass, the Editor is fine and no mutant is to blame.
        /// </summary>
        [Test]
        public void Record_TestFailsWithoutAMutantOnce_RunsItAgainAndGoesOn()
        {
            Test("F.A", 0, 10);
            Test("F.B", 1, 11);
            UselessTestSearch search = Search();
            Record(search, search.NextOrNull(), (test, id) => test == "F.A" ? Threw(id, test) : CheckFailed(id, test));
            SearchRound first = search.NextOrNull();
            IReadOnlyList<string> settled = Record(search, first, (test, id) => test == "F.A" ? Threw(id, test) : Passed(id));
            (bool isBroken, int failed) = (search.IsEditorBroken, search.FailedWithoutMutants.Count);

            SearchRound again = search.NextOrNull();
            IReadOnlyList<string> settledAgain = Record(search, again, (test, id) => Passed(id));

            Assert.That(new[] { Described(first), Described(again) }, Is.EqualTo(new[] { "without F.A,F.B", "without F.A" }));
            Assert.That(again.MutantOf("F.A"), Is.EqualTo(0));
            Assert.That(settled, Is.Empty);
            Assert.That((isBroken, failed), Is.EqualTo((false, 0)));
            Assert.That(settledAgain, Is.EqualTo(new[] { "F.A 0 Killed" }));
            Assert.That(search.IsEditorBroken, Is.False);
            Assert.That(Described(search.NextOrNull()), Is.EqualTo("F.A=10,F.B=1"));
        }

        /// <summary>
        /// The next time that a test fails without a mutant is a first time again, because what failed it before is over.
        /// </summary>
        [Test]
        public void Record_TestFailsWithoutAMutantOnceMoreLater_RunsItAgain()
        {
            Test("F.A", 0, 10);
            UselessTestSearch search = Search();
            Func<string, int, MutantResultData>[] endings =
            {
                (test, id) => CheckFailed(id, test), (test, id) => Threw(id, test), (test, id) => Passed(id),
                (test, id) => Passed(id), (test, id) => CheckFailed(id, test), (test, id) => Threw(id, test),
            };
            List<string> rounds = new List<string>();
            foreach (Func<string, int, MutantResultData> ending in endings)
            {
                SearchRound round = search.NextOrNull();
                rounds.Add(Described(round));
                Record(search, round, ending);
            }

            Assert.That(rounds, Is.EqualTo(new[] { "F.A=0", "without F.A", "without F.A", "F.A=0", "F.A=10", "without F.A" }));
            Assert.That(search.IsEditorBroken, Is.False);
            Assert.That(Described(search.NextOrNull()), Is.EqualTo("without F.A"));
        }

        /// <summary>
        /// When tests keep failing without a mutant, one of the mutants has left the Editor in a bad state. The mutant of the first failure
        /// is the closest to the cause: it is recorded as a runtime error and does not come back. The other failures do not count, so the
        /// next Editor tries those mutants again.
        /// </summary>
        [Test]
        public void Record_TestsFailWithoutAMutantTwice_BlamesTheFirstFailure()
        {
            Test("F.A", 0);
            Test("F.B", 1);
            Test("F.C", 2);
            Test("F.D", 3);
            UselessTestSearch search = Search();
            Record(search, search.NextOrNull(), (test, id) => id == 0 ? Passed(0) : CheckFailed(id, test));
            Record(search, search.NextOrNull(), (test, id) => CheckFailed(id, test));

            SearchRound round = search.NextOrNull();
            List<(string Test, MutantResultData Result)> results = round.Tests.OrderByDescending(test => test)
                .Select(test => (test, test == "F.D" ? Passed(3) : CheckFailed(round.MutantOf(test), test))).ToList();
            IReadOnlyList<(string Test, MutantResultData Result)> settled = search.Record(round, results);

            Assert.That(search.IsEditorBroken, Is.True);
            Assert.That(
                settled.Select(result => (result.Test, result.Result.id, result.Result.outcome)),
                Is.EqualTo(new[] { ("F.B", 1, RunnerOutcome.RuntimeError) }));
            Assert.That(settled[0].Result.failedTests, Is.Empty);
            Assert.That(settled[0].Result.detail, Does.Contain("also fail without it"));
            Assert.That(search.FailedWithoutMutants, Is.EquivalentTo(new[] { "F.B", "F.C" }));
        }

        /// <summary>
        /// Tests that failed without a mutant at the end of the last Editor run before anything else. One that fails there too cannot run
        /// without other tests before it, so the search goes on without it and does not ask for another Editor.
        /// </summary>
        [Test]
        public void RunAloneFirst_FailsAgain_IsLeftOut()
        {
            Test("F.A", 0);
            Test("F.B", 1);
            Test("F.C", 2);
            UselessTestSearch search = Search();
            search.RunAloneFirst(new[] { "F.B", "F.A", "Unknown" });

            SearchRound first = search.NextOrNull();
            IReadOnlyList<string> settled = Record(search, first, (test, id) => test == "F.A" ? CheckFailed(-1, test) : Passed(-1));

            Assert.That(Described(first), Is.EqualTo("without F.A,F.B"));
            Assert.That(settled, Is.Empty);
            Assert.That(search.FailedWithoutMutants, Is.EqualTo(new[] { "F.A" }));
            Assert.That(search.IsEditorBroken, Is.False);
            Assert.That(Rounds(search, (test, id) => Passed(id)), Is.EqualTo(new[] { "F.B=1,F.C=2" }));
        }

        /// <summary>
        /// The tests that had not had their turn when a round was stopped come back.
        /// </summary>
        [Test]
        public void Record_TestDidNotRun_ComesBack()
        {
            Test("F.A", 0, 1);
            UselessTestSearch search = Search();

            search.Record(search.NextOrNull(), Array.Empty<(string, MutantResultData)>());

            Assert.That(search.NextOrNull(), Is.Not.Null);
        }

        /// <summary>
        /// A test that was tried with enough mutants does not run again, although it, or the one-time setup of its fixture, reaches more.
        /// </summary>
        [TestCase(false)]
        [TestCase(true)]
        public void Next_TestTriedWithEnoughMutants_IsLeftOut(bool isInTheSetUp)
        {
            int[] many = Enumerable.Range(0, 2 * UselessTestSearch.EnoughMutants).ToArray();
            Test("F.A", isInTheSetUp ? Array.Empty<int>() : many);
            Around("F", isInTheSetUp ? many : Array.Empty<int>());

            Assert.That(Rounds(Search(), (test, id) => Passed(id)).Count, Is.EqualTo(UselessTestSearch.EnoughMutants));
        }

        /// <summary>
        /// A later launch of the Editor goes on with the mutants that a test has not met.
        /// </summary>
        [Test]
        public void Continue_TestHasMetMutants_GoesOnWithTheOthers()
        {
            Test("F.A", 0, 1, 2);
            UselessTestSearch search = Search();

            search.Continue("F.A", 2, new[] { 0, 2 }, Array.Empty<int>());
            search.Continue("Unknown", 1, new[] { 0 }, Array.Empty<int>());

            Assert.That(Rounds(search, (test, id) => Passed(id)), Is.EqualTo(new[] { "F.A=1" }));
        }

        /// <summary>
        /// A later launch goes on with the tests that can still turn out useful: not with one whose check
        /// failed, that has met enough mutants, reaches none, or that fails without mutants. One that only failed because the code threw may
        /// check nothing, so it goes on.
        /// </summary>
        [Test]
        public void TestsLeft_LeavesOutTheTestsThatAreDone()
        {
            TestRecordData[] tests =
            {
                new TestRecordData { fullName = "Left", reached = 500, tried = UselessTestSearch.EnoughMutants - 1 },
                new TestRecordData { fullName = "Threw", reached = 500, tried = 1 },
                new TestRecordData { fullName = "Detected", reached = 500, tried = 1 },
                new TestRecordData { fullName = "Tried", reached = 500, tried = UselessTestSearch.EnoughMutants },
                new TestRecordData { fullName = "Idle" },
                new TestRecordData { fullName = "Failing", reached = 500, failedWithoutMutants = true },
                new TestRecordData { fullName = "Left", reached = 500, tried = 1 },
            };
            MutantResultData[] results =
            {
                new MutantResultData { outcome = RunnerOutcome.Killed, failedTests = new[] { "Threw", "Detected" }, failedByCheck = new[] { "Detected" } },
            };

            Assert.That(UselessTestSearch.TestsLeft(tests, results), Is.EqualTo(new[] { "Left", "Threw" }));
        }

        // Adds a test, whose fixture is the part of the name before the dot, with the mutants that it reaches itself.
        private void Test(string name, params int[] mutants)
        {
            setups.Add(new TestSetup { Name = name, Fixture = name.Substring(0, name.IndexOf('.')), Own = mutants });
        }

        // The one-time setup of the fixture reaches the mutants.
        private void Around(string fixture, params int[] mutants)
        {
            setups.Where(test => test.Fixture == fixture).ToList().ForEach(test => test.Around = mutants);
        }

        private UselessTestSearch Search()
        {
            int mutantCount = setups.SelectMany(test => test.Own.Concat(test.Around)).Max() + 1;
            ReachRecorder recorder = new ReachRecorder(mutantCount, false);
            foreach (IGrouping<string, TestSetup> fixture in setups.GroupBy(test => test.Fixture))
            {
                recorder.SuiteStarted(new bool[mutantCount]);
                bool[] around = Marks(mutantCount, fixture.First().Around);
                foreach (TestSetup test in fixture)
                {
                    recorder.TestStarted(around);
                    recorder.TestFinished(test.Name, Marks(mutantCount, test.Own));
                }

                recorder.SuiteFinished(fixture.Key, fixture.Select(test => test.Name), false, new bool[mutantCount]);
            }

            string[] names = setups.Select(test => test.Name).ToArray();
            TestReach reach = recorder.Finish(names, Array.Empty<string>(), new bool[mutantCount]);
            MutantRecordData[] mutants = Enumerable.Range(0, mutantCount)
                .Select(id => new MutantRecordData { id = id, kind = kinds.TryGetValue(id, out string kind) ? kind : "Other", mutatorName = "Any", relativePath = "A.cs" })
                .ToArray();
            return new UselessTestSearch(reach, setups.ToDictionary(test => test.Name, test => test.Seconds), mutants, Enumerable.Range(0, mutantCount).ToArray(), GuardSeconds);
        }

        private static bool[] Marks(int mutantCount, int[] mutants)
        {
            return Enumerable.Range(0, mutantCount).Select(mutants.Contains).ToArray();
        }

        // Runs the search to its end, with every test passing without mutants and ending as resultOf says for its name and its mutant
        // otherwise. Returns the rounds as Described does.
        private static IReadOnlyList<string> Rounds(UselessTestSearch search, Func<string, int, MutantResultData> resultOf)
        {
            List<string> rounds = new List<string>();
            for (SearchRound round = search.NextOrNull(); round != null; round = search.NextOrNull())
            {
                rounds.Add(Described(round));
                bool hasMutants = round.HasMutants;
                Record(search, round, (test, id) => hasMutants ? resultOf(test, id) : Passed(id));
            }

            return rounds;
        }

        // Such as "F.A=0,F.B=1", or "without F.A,F.B".
        private static string Described(SearchRound round)
        {
            string[] tests = round.Tests.OrderBy(test => test).ToArray();
            return round.HasMutants ? string.Join(",", tests.Select(test => test + "=" + round.MutantOf(test))) : "without " + string.Join(",", tests);
        }

        // Every test of the round ends as resultOf says. Returns the results that count, such as "F.A 0 Killed".
        private static IReadOnlyList<string> Record(UselessTestSearch search, SearchRound round, Func<string, int, MutantResultData> resultOf)
        {
            List<(string, MutantResultData)> results =
                round.Tests.OrderBy(test => test).Select(test => (test, resultOf(test, round.MutantOf(test)))).ToList();
            return search.Record(round, results).Select(settled => settled.Test + " " + settled.Result.id + " " + settled.Result.outcome).ToList();
        }

        private static MutantResultData Passed(int id)
        {
            return new MutantResultData { id = id, outcome = RunnerOutcome.Survived, total = 1, passed = 1 };
        }

        private static MutantResultData Threw(int id, string test)
        {
            return new MutantResultData { id = id, outcome = RunnerOutcome.Killed, failedTests = new[] { test }, total = 1, passed = 0 };
        }

        private static MutantResultData StoppedBySetUp(int id)
        {
            return new MutantResultData { id = id, outcome = RunnerOutcome.Killed, stoppedBySetUp = 1, total = 1, passed = 0 };
        }

        private static MutantResultData Hung(int id, string test)
        {
            return new MutantResultData { id = id, outcome = RunnerOutcome.TimeoutGuard, failedTests = new[] { test }, total = 1, passed = 0 };
        }

        private static MutantResultData Stopped(int id)
        {
            return new MutantResultData { id = id, outcome = RunnerOutcome.LogFlood };
        }

        private static MutantResultData CheckFailed(int id, string test)
        {
            return new MutantResultData { id = id, outcome = RunnerOutcome.Killed, failedTests = new[] { test }, failedByCheck = new[] { test }, total = 1, passed = 0 };
        }

        private sealed class TestSetup
        {
            public string Name { get; set; }

            public string Fixture { get; set; }

            public int[] Own { get; set; }

            public int[] Around { get; set; } = Array.Empty<int>();

            public double Seconds { get; set; } = 0.1;
        }
    }
}
