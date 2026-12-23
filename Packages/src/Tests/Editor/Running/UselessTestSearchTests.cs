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
        private const int MutantCount = 4;

        private static readonly int[] Plan = { 0, 1, 2, 3 };

        /// <summary>
        /// While nothing is known about the mutants, the one that the most tests reach comes first, since it can clear the
        /// most of them at once, and it runs with those tests.
        /// </summary>
        [Test]
        public void Next_TakesTheMutantOfTheMostTests()
        {
            UselessTestSearch search = SearchWithEqualTests(0.1, ("A", new[] { 0, 2 }), ("B", new[] { 2 }), ("C", new[] { 1 }));

            SearchStep step = search.NextOrNull(Plan, 0);

            Assert.That(step.Position, Is.EqualTo(2));
            Assert.That(step.Selection.Names, Is.EquivalentTo(new[] { "A", "B" }));
            Assert.That(step.Selection.Count, Is.EqualTo(2));
        }

        /// <summary>
        /// Mutants like the ones the tests passed with are put off, even when more tests reach them: they would cost the same
        /// time again and clear as little. Mutants 0 and 1 are alike, and so are 2 and 3.
        /// </summary>
        [Test]
        public void Next_PutsOffMutantsLikeTheOnesThatClearedNothing()
        {
            (string, int[])[] tests = Enumerable.Range(0, 20).Select(index => ("T" + index, index < 15 ? new[] { 0, 1, 2 } : new[] { 0, 1 })).ToArray();
            UselessTestSearch search = SearchWithEqualTests(0.1, tests);

            SearchStep first = search.NextOrNull(Plan, 0);
            search.Record(0, first.Selection.Names, Array.Empty<string>());

            Assert.That(first.Position, Is.EqualTo(0));
            Assert.That(search.NextOrNull(Plan, 1).Position, Is.EqualTo(2));
        }

        /// <summary>
        /// A mutant that had to be stopped, for example because it hangs, cleared no test and took long. Mutants like it are put off
        /// until the others have run, but they still run. Mutants 0 and 1 are alike, and so are 2 and 3.
        /// </summary>
        [Test]
        public void Next_PutsOffMutantsLikeTheOnesThatWereStopped()
        {
            (string, int[])[] tests = Enumerable.Range(0, 20).Select(index => ("T" + index, index < 5 ? new[] { 0, 1, 2 } : new[] { 0, 1 })).ToArray();
            UselessTestSearch search = SearchWithEqualTests(0.1, tests);

            search.LearnStopped(0);

            Assert.That(search.NextOrNull(Plan, 1).Position, Is.EqualTo(2));
            search.Clear(search.NextOrNull(Plan, 1).Selection.Names);
            Assert.That(search.NextOrNull(Plan, 1).Position, Is.EqualTo(1));
        }

        /// <summary>
        /// A test that has failed no longer counts: its mutants are only worth the tests that are left, and it does not run
        /// again.
        /// </summary>
        [Test]
        public void Clear_LeavesTheFailedTestsOut()
        {
            UselessTestSearch search = SearchWithEqualTests(0.1, ("A", new[] { 1 }), ("B", new[] { 1, 2 }), ("C", new[] { 2 }), ("D", new[] { 2, 1 }));

            search.Clear(new[] { "A", "D" });
            SearchStep step = search.NextOrNull(Plan, 0);

            Assert.That(step.Position, Is.EqualTo(2));
            Assert.That(step.Selection.Names, Is.EquivalentTo(new[] { "B", "C" }));
        }

        /// <summary>
        /// Clearing a test twice, or one that this launch does not know, changes nothing else.
        /// </summary>
        [Test]
        public void Clear_TwiceOrUnknown_IsIgnored()
        {
            UselessTestSearch search = SearchWithEqualTests(0.1, ("A", new[] { 1 }), ("B", new[] { 1 }));

            search.Clear(new[] { "A", "Unknown" });
            search.Clear(new[] { "A" });

            Assert.That(search.NextOrNull(Plan, 0).Selection.Names, Is.EqualTo(new[] { "B" }));
        }

        /// <summary>
        /// A mutant that slow tests reach runs with only some of them at a time, so one that fails none of them costs little.
        /// The others meet it in a later step, and no test meets it twice. Here 10 seconds have room for two tests of 4.
        /// </summary>
        [Test]
        public void Next_SlowTests_RunInParts()
        {
            UselessTestSearch search = SearchWithEqualTests(4, ("A", new[] { 1 }), ("B", new[] { 1 }), ("C", new[] { 1 }));

            SearchStep first = search.NextOrNull(Plan, 0);
            search.Record(1, first.Selection.Names, Array.Empty<string>());
            bool waits = search.HasWaiting(1);
            SearchStep second = search.NextOrNull(Plan, 0);
            search.Record(1, second.Selection.Names, Array.Empty<string>());

            Assert.That(first.Selection.Count, Is.EqualTo(2));
            Assert.That(waits, Is.True);
            Assert.That(second.Selection.Count, Is.EqualTo(1));
            Assert.That(first.Selection.Names.Concat(second.Selection.Names), Is.EquivalentTo(new[] { "A", "B", "C" }));
            Assert.That(search.HasWaiting(1), Is.False);
        }

        /// <summary>
        /// A test that alone takes longer than a step should still runs.
        /// </summary>
        [Test]
        public void Next_TestLongerThanAStep_Runs()
        {
            UselessTestSearch search = SearchWithEqualTests(60, ("A", new[] { 1 }), ("B", new[] { 1 }));

            Assert.That(search.NextOrNull(Plan, 0).Selection.Count, Is.EqualTo(1));
        }

        /// <summary>
        /// The search goes on while a test is left that reaches a mutant it has not met, so a test only ends up useless after
        /// it has met all of them. Mutants before the start do not run again.
        /// </summary>
        [Test]
        public void Next_EndsWhenTheTestsLeftHaveMetTheirMutants()
        {
            UselessTestSearch search = SearchWithEqualTests(0.1, ("A", new[] { 0 }), ("B", new[] { 0, 1 }), ("C", Array.Empty<int>()));
            search.Clear(new[] { "A" });

            Assert.That(search.NextOrNull(Plan, 1).Position, Is.EqualTo(1));
            Assert.That(search.NextOrNull(Plan, 2), Is.Null);
            search.Record(0, new[] { "B" }, Array.Empty<string>());
            search.Record(1, new[] { "B" }, Array.Empty<string>());
            Assert.That(search.NextOrNull(Plan, 0), Is.Null);
        }

        /// <summary>
        /// A test that has passed with many mutants of code that it shares with others goes on with the mutants that the fewest
        /// tests reach, because what it checks is more likely there. Before that, the mutants of the most tests come first.
        /// </summary>
        [Test]
        public void Limit_TestTriedWithManyMutants_GoesOnWithThoseOfTheFewestTests()
        {
            UselessTestSearch search = SearchWithSharedMutants(out int[] plan, out int[] ownMutants);

            search.Limit(new[] { Tried("A", UselessTestSearch.SharedMutants - 1) });
            int before = plan[search.NextOrNull(plan, 0).Position];
            search.Limit(new[] { Tried("A", UselessTestSearch.SharedMutants) });
            search.Clear(new[] { "Shared1", "Shared2" });
            int[] after = ownMutants.Select(_ => TakeStep(search, plan)).ToArray();

            Assert.That(ownMutants, Has.No.Member(before));
            Assert.That(after, Is.EquivalentTo(ownMutants));
        }

        /// <summary>
        /// A mutant that was stopped does not come back, so a test can run out of the mutants picked for it before it was tried
        /// with enough. It then goes on with the others: it must not end up as passed with all it reaches.
        /// </summary>
        [Test]
        public void Limit_PickedMutantsRunOut_GoesOnWithTheOthers()
        {
            UselessTestSearch search = SearchWithSharedMutants(out int[] plan, out int[] ownMutants);
            search.Limit(new[] { Tried("A", UselessTestSearch.SharedMutants) });
            search.Clear(new[] { "Shared1", "Shared2" });

            SearchStep step = search.NextOrNull(plan.Except(ownMutants).ToArray(), 0);

            Assert.That(step.Selection.Names, Is.EqualTo(new[] { "A" }));
        }

        /// <summary>
        /// A test that was tried with enough mutants does not run again.
        /// </summary>
        [Test]
        public void Limit_TestTriedWithEnoughMutants_IsLeftOut()
        {
            UselessTestSearch search = SearchWithEqualTests(0.1, ("A", new[] { 0 }), ("B", new[] { 1 }));

            search.Limit(new[] { Tried("A", UselessTestSearch.EnoughMutants) });

            Assert.That(search.HasWaiting(0), Is.False);
            Assert.That(search.HasWaiting(1), Is.True);
        }

        /// <summary>
        /// The test to confirm a failure with is the fastest of the given ones, and none when there are none.
        /// </summary>
        [Test]
        public void FastestOf_IsTheFastestOfTheGivenTests()
        {
            UselessTestSearch search = Search(new Dictionary<string, double> { ["A"] = 1, ["B"] = 3, ["C"] = 2 }, ("A", new[] { 1 }), ("B", new[] { 1 }), ("C", new[] { 1 }));

            Assert.That(search.FastestOf(new[] { "B", "C" }), Is.EqualTo(new[] { "C" }));
            Assert.That(search.FastestOf(Array.Empty<string>()), Is.Empty);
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

        // Test A reaches all the mutants, the last of them alone. The other two tests reach the rest too.
        private static UselessTestSearch SearchWithSharedMutants(out int[] plan, out int[] ownMutants)
        {
            int ownCount = UselessTestSearch.EnoughMutants - UselessTestSearch.SharedMutants;
            int[] shared = Enumerable.Range(0, UselessTestSearch.EnoughMutants).ToArray();
            ownMutants = Enumerable.Range(shared.Length, ownCount).ToArray();
            plan = shared.Concat(ownMutants).ToArray();
            return SearchWithEqualTests(0.1, ("A", plan), ("Shared1", shared), ("Shared2", shared));
        }

        private static TestRecordData Tried(string name, int count)
        {
            return new TestRecordData { fullName = name, reached = 500, tried = count };
        }

        // Runs the next step, in which every test passes, and returns its mutant.
        private static int TakeStep(UselessTestSearch search, int[] plan)
        {
            SearchStep step = search.NextOrNull(plan, 0);
            int id = plan[step.Position];
            search.Record(id, step.Selection.Names, Array.Empty<string>());
            return id;
        }

        private static UselessTestSearch SearchWithEqualTests(double seconds, params (string Name, int[] Mutants)[] tests)
        {
            return Search(tests.ToDictionary(test => test.Name, test => seconds), tests);
        }

        private static UselessTestSearch Search(Dictionary<string, double> seconds, params (string Name, int[] Mutants)[] tests)
        {
            int mutantCount = Math.Max(MutantCount, tests.SelectMany(test => test.Mutants).DefaultIfEmpty(0).Max() + 1);
            ReachRecorder recorder = new ReachRecorder(mutantCount, true);
            foreach ((string name, int[] mutants) in tests)
            {
                bool[] reached = new bool[mutantCount];
                foreach (int id in mutants)
                {
                    reached[id] = true;
                }

                recorder.TestFinished(name, reached);
            }

            string[] names = tests.Select(test => test.Name).Append("Other").ToArray();
            recorder.TestFinished("Other", new bool[mutantCount]);
            MutantRecordData[] mutantRecords = Enumerable.Range(0, mutantCount)
                .Select(id => new MutantRecordData { id = id, relativePath = id < 2 ? "A.cs" : "B.cs", mutatorName = id < 2 ? "Block" : "Equality" })
                .ToArray();
            return new UselessTestSearch(
                recorder.Finish(names, Array.Empty<string>(), true, new bool[mutantCount]), names.ToDictionary(name => name, name => seconds.TryGetValue(name, out double own) ? own : 1), mutantRecords);
        }
    }
}
