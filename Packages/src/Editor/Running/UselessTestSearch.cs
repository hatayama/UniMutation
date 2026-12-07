using System.Collections.Generic;
using System.Linq;

namespace UniMutation.Editor.Running
{
    /// <summary>
    /// Chooses the mutants of a run that only looks for tests that never fail. A test that has failed once is not useless and
    /// is not run again, so each step takes the mutant that can clear the most of the tests that are left. A test is only
    /// left at the end when it has met every mutant it reaches.
    /// </summary>
    internal sealed class UselessTestSearch
    {
        private readonly TestReach reach;
        private readonly HashSet<int> bodyRemovals;
        private readonly HashSet<string> left;
        private readonly int[] leftByMutant;

        /// <param name="reach">Which tests reach each mutant.</param>
        /// <param name="bodyRemovals">Ids of the mutants that remove the body of a method or a block.</param>
        public UselessTestSearch(TestReach reach, IEnumerable<int> bodyRemovals)
        {
            this.reach = reach;
            this.bodyRemovals = new HashSet<int>(bodyRemovals);
            left = new HashSet<string>(reach.Names);
            leftByMutant = new int[reach.MutantCount];
            foreach (string name in left)
            {
                AddToCounts(name, 1);
            }
        }

        /// <summary>
        /// Stops using the tests named <paramref name="names"/>.
        /// </summary>
        public void Clear(IEnumerable<string> names)
        {
            foreach (string name in names.Where(name => left.Remove(name)))
            {
                AddToCounts(name, -1);
            }
        }

        /// <summary>
        /// The position in <paramref name="plan"/>, from <paramref name="start"/> on, of the mutant to run next, or -1 when
        /// the tests that are left reach none of them.
        /// </summary>
        public int FindNext(IReadOnlyList<int> plan, int start)
        {
            int best = -1;
            for (int position = start; position < plan.Count; position++)
            {
                if (leftByMutant[plan[position]] > 0 && (best < 0 || IsBetter(plan[position], plan[best])))
                {
                    best = position;
                }
            }

            return best;
        }

        /// <summary>
        /// The tests that are left and reach <paramref name="mutantId"/>.
        /// </summary>
        public TestSelection SelectFor(int mutantId)
        {
            return reach.SelectAmong(left, mutantId);
        }

        // A removed body fails more of the tests that reach it than any other change, so those go first: on a real project
        // that halved the mutants it took. The lower id only makes the order the same every time.
        private bool IsBetter(int candidate, int current)
        {
            bool removesBody = bodyRemovals.Contains(candidate);
            if (removesBody != bodyRemovals.Contains(current))
            {
                return removesBody;
            }

            return leftByMutant[candidate] != leftByMutant[current]
                ? leftByMutant[candidate] > leftByMutant[current]
                : candidate < current;
        }

        private void AddToCounts(string name, int change)
        {
            foreach (int id in reach.MutantsOf(name))
            {
                leftByMutant[id] += change;
            }
        }
    }
}
