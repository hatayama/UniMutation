using System;
using System.Collections.Generic;
using NUnit.Framework;
using UniMutation.Editor.Running;

namespace UniMutation.Editor.Tests.Running
{
    public class UselessTestSearchTests
    {
        private const int MutantCount = 4;

        private static readonly int[] Plan = { 0, 1, 2, 3 };

        /// <summary>
        /// The mutant that the most tests reach comes first, since it can clear the most of them at once, and it runs with
        /// those tests.
        /// </summary>
        [Test]
        public void FindNext_TakesTheMutantOfTheMostTests()
        {
            UselessTestSearch search = Search(Array.Empty<int>(), ("A", new[] { 0, 2 }), ("B", new[] { 2 }), ("C", new[] { 1 }));

            Assert.That(search.FindNext(Plan, 0), Is.EqualTo(2));
            Assert.That(search.SelectFor(2).Names, Is.EqualTo(new[] { "A", "B" }));
        }

        /// <summary>
        /// A mutant that removes a body comes before one that more tests reach, because it fails more of the tests it meets.
        /// </summary>
        [Test]
        public void FindNext_TakesRemovedBodiesFirst()
        {
            UselessTestSearch search = Search(new[] { 3 }, ("A", new[] { 0, 3 }), ("B", new[] { 0 }));

            Assert.That(search.FindNext(Plan, 0), Is.EqualTo(3));
        }

        /// <summary>
        /// A test that has failed no longer counts: its mutants are only worth the tests that are left, and it does not run
        /// again.
        /// </summary>
        [Test]
        public void Clear_LeavesTheFailedTestsOut()
        {
            UselessTestSearch search = Search(Array.Empty<int>(), ("A", new[] { 1 }), ("B", new[] { 1, 2 }), ("C", new[] { 2 }), ("D", new[] { 2, 1 }));

            search.Clear(new[] { "A", "D" });

            Assert.That(search.FindNext(Plan, 0), Is.EqualTo(2));
            Assert.That(search.SelectFor(1).Names, Is.EqualTo(new[] { "B" }));
        }

        /// <summary>
        /// Clearing a test twice, or one that this launch does not know, changes nothing else.
        /// </summary>
        [Test]
        public void Clear_TwiceOrUnknown_IsIgnored()
        {
            UselessTestSearch search = Search(Array.Empty<int>(), ("A", new[] { 1 }), ("B", new[] { 1 }));

            search.Clear(new[] { "A", "Unknown" });
            search.Clear(new[] { "A" });

            Assert.That(search.FindNext(Plan, 0), Is.EqualTo(1));
            Assert.That(search.SelectFor(1).Names, Is.EqualTo(new[] { "B" }));
        }

        /// <summary>
        /// The search goes on while a test is left that reaches a mutant that has not run, so a test only ends up useless
        /// after it has met all of its mutants. What has run is before the start.
        /// </summary>
        [Test]
        public void FindNext_EndsWhenTheTestsLeftHaveMetTheirMutants()
        {
            UselessTestSearch search = Search(Array.Empty<int>(), ("A", new[] { 0 }), ("B", new[] { 0, 1 }), ("C", Array.Empty<int>()));
            search.Clear(new[] { "A" });

            Assert.That(search.FindNext(Plan, 1), Is.EqualTo(1));
            Assert.That(search.FindNext(Plan, 2), Is.EqualTo(-1));
            Assert.That(search.FindNext(Plan, 4), Is.EqualTo(-1));
        }

        private static UselessTestSearch Search(int[] bodyRemovals, params (string Name, int[] Mutants)[] tests)
        {
            ReachRecorder recorder = new ReachRecorder(MutantCount);
            List<string> names = new List<string>();
            foreach ((string name, int[] mutants) in tests)
            {
                bool[] reached = new bool[MutantCount];
                foreach (int id in mutants)
                {
                    reached[id] = true;
                }

                recorder.TestFinished(name, reached);
                names.Add(name);
            }

            return new UselessTestSearch(recorder.Finish(names, Array.Empty<string>(), new bool[MutantCount]), bodyRemovals);
        }
    }
}
