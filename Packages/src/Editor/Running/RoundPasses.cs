using System;
using System.Collections.Generic;
using System.Linq;

namespace UniMutation.Editor.Running
{
    /// <summary>
    /// Finds the tests of a round that did not come to the code of their mutant, because it runs only once in each Editor and has run
    /// before. Such a test ran with the original code, so its result says nothing about the mutant.
    /// </summary>
    internal sealed class RoundPasses
    {
        private readonly bool[] passed;
        private readonly HashSet<string> withMutant = new HashSet<string>();
        private readonly Dictionary<string, HashSet<int>> missedByTest = new Dictionary<string, HashSet<int>>();

        /// <param name="passed">Where the running code marks the mutants it passes, by id.</param>
        public RoundPasses(bool[] passed)
        {
            this.passed = passed;
        }

        /// <summary>
        /// Tells that a mutant is about to be switched on.
        /// </summary>
        public void StartOver()
        {
            Array.Clear(passed, 0, passed.Length);
        }

        /// <summary>
        /// Tells that the mutant of a test has been on for as long as it will be. The cases of a test can share its name, and it is enough
        /// that one of them came to the mutant.
        /// </summary>
        /// <param name="testName">Full name of the test.</param>
        /// <param name="mutantId">Its mutant.</param>
        /// <param name="reached">The mutants that the same code reached without mutants.</param>
        public void Take(string testName, int mutantId, IEnumerable<int> reached)
        {
            if (passed[mutantId])
            {
                withMutant.Add(testName);
                missedByTest.Remove(testName);
            }

            if (withMutant.Contains(testName))
            {
                return;
            }

            IEnumerable<int> missed = reached.Where(id => !passed[id]);
            if (missedByTest.TryGetValue(testName, out HashSet<int> missedBefore))
            {
                missedBefore.IntersectWith(missed);
                return;
            }

            missedByTest.Add(testName, new HashSet<int>(missed));
        }

        /// <summary>
        /// Whether the test came to the code of its mutant, as far as is known.
        /// </summary>
        public bool HasMutantRun(string testName)
        {
            return !missedByTest.ContainsKey(testName);
        }

        /// <summary>
        /// The mutants that the test reached without mutants and did not come to now, when it did not come to its own.
        /// </summary>
        public IReadOnlyCollection<int> MissedBy(string testName)
        {
            return missedByTest[testName];
        }
    }
}
