using System.Collections.Generic;
using NUnit.Framework;
using UniMutation.Editor.Running;
using UniMutation.Editor.Session;

namespace UniMutation.Editor.Tests.Running
{
    public class RoundRunTests
    {
        private const int No = SearchRound.NoMutant;

        private static readonly Dictionary<string, int> NoFixtures = new Dictionary<string, int>();

        /// <summary>
        /// Each test runs with its own mutant, and what runs before, between and after the tests runs without any.
        /// </summary>
        [Test]
        public void ActiveId_IsTheMutantOfTheTestThatRuns()
        {
            RoundRun run = new RoundRun(SearchRound.WithMutants(new Dictionary<string, int> { ["F.A"] = 3, ["F.B"] = 5 }, NoFixtures));
            List<int> active = new List<int> { run.ActiveId };

            run.SuiteStarted("F");
            active.Add(run.ActiveId);
            run.TestStarted("F.A");
            active.Add(run.ActiveId);
            run.TestFinished();
            active.Add(run.ActiveId);
            run.TestStarted("F.B");
            active.Add(run.ActiveId);
            run.TestFinished();
            active.Add(run.ActiveId);

            Assert.That(active, Is.EqualTo(new[] { No, No, 3, No, 5, No }));
        }

        /// <summary>
        /// In a round without mutants none is on. If the Editor freezes then, the mutant that the test failed with before is to blame, and
        /// the test is not named, because it did not run with it.
        /// </summary>
        [Test]
        public void RoundWithoutMutants_HasNoneOnAndBlamesTheOneBefore()
        {
            RoundRun run = new RoundRun(SearchRound.WithoutMutants(new Dictionary<string, int> { ["F.A"] = 3 }));

            run.TestStarted("F.A");

            Assert.That(run.ActiveId, Is.EqualTo(No));
            Assert.That(run.CurrentTest, Is.EqualTo("F.A"));
            Assert.That(run.Running.MutantId, Is.EqualTo(3));
            Assert.That(run.Running.TestName, Is.Empty);
        }

        /// <summary>
        /// Before the first mutant of an Editor there is none to blame, so a test that freezes it is to blame itself, but only while it runs.
        /// </summary>
        [Test]
        public void RoundWithoutMutants_WithNoneToBlame_BlamesTheTest()
        {
            RoundRun run = new RoundRun(SearchRound.WithoutMutants(new Dictionary<string, int> { ["F.A"] = No }));

            run.TestStarted("F.A");
            RunningMutant during = run.Running;
            run.TestFinished();

            Assert.That((during.MutantId, during.TestName), Is.EqualTo((No, "F.A")));
            Assert.That(run.Running, Is.Null);
            Assert.That(run.ActiveId, Is.EqualTo(No));
        }

        /// <summary>
        /// A test that the framework runs although it is not in the round, such as one that the filter cannot tell apart, runs without a
        /// mutant.
        /// </summary>
        [Test]
        public void TestThatIsNotInTheRound_RunsWithoutAMutant()
        {
            RoundRun run = new RoundRun(SearchRound.WithMutants(new Dictionary<string, int> { ["F.A"] = 3 }, NoFixtures));

            run.TestStarted("F.Other");

            Assert.That(run.ActiveId, Is.EqualTo(No));
            Assert.That(run.CurrentTest, Is.Empty);
        }

        /// <summary>
        /// The mutant of a fixture is on from before its one-time setup until after its teardown, also between its tests, and is to blame
        /// for a freeze there. Another fixture has nothing of it.
        /// </summary>
        [Test]
        public void MutantOfAFixture_IsOnAroundAllItsTests()
        {
            Dictionary<string, int> tests = new Dictionary<string, int> { ["F.A"] = 7, ["F.B"] = 7, ["G.A"] = 3 };
            RoundRun run = new RoundRun(SearchRound.WithMutants(tests, new Dictionary<string, int> { ["F"] = 7 }));
            List<int> active = new List<int>();

            run.SuiteStarted("Namespace");
            active.Add(run.ActiveId);
            run.SuiteStarted("F");
            active.Add(run.ActiveId);
            string blamedInTheSetUp = run.Running.MutantId + run.Running.TestName;
            foreach (string test in new[] { "F.A", "F.B" })
            {
                run.TestStarted(test);
                active.Add(run.ActiveId);
                run.TestFinished();
                active.Add(run.ActiveId);
            }

            run.SuiteFinished("F");
            active.Add(run.ActiveId);
            run.SuiteStarted("G");
            active.Add(run.ActiveId);

            Assert.That(active, Is.EqualTo(new[] { No, 7, 7, 7, 7, 7, No, No }));
            Assert.That(blamedInTheSetUp, Is.EqualTo("7"));
        }

        /// <summary>
        /// What a test left running can freeze the Editor after the test, so its mutant stays to blame until the next one. The test itself
        /// has ended and is not named.
        /// </summary>
        [Test]
        public void Running_BetweenTests_IsTheMutantBefore()
        {
            RoundRun run = new RoundRun(SearchRound.WithMutants(new Dictionary<string, int> { ["F.A"] = 3 }, NoFixtures));
            bool blamesBefore = run.Running != null;

            run.TestStarted("F.A");
            string whileItRuns = run.Running.TestName;
            run.TestFinished();

            Assert.That(blamesBefore, Is.False);
            Assert.That(whileItRuns, Is.EqualTo("F.A"));
            Assert.That(run.Running.MutantId, Is.EqualTo(3));
            Assert.That(run.Running.TestName, Is.Empty);
        }
    }
}
