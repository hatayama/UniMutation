using System.Collections;
using System.Collections.Generic;

namespace UniMutation.Editor.Running
{
    /// <summary>
    /// Which tests run the code of each mutant, as recorded while they ran against the original code. A test that never
    /// passes a mutant behaves the same with that mutant switched on, so it does not have to run against it.
    /// </summary>
    internal sealed class TestReach
    {
        private readonly BitArray outsideTests;
        private readonly IReadOnlyDictionary<string, BitArray> reachedByName;
        private readonly IReadOnlyDictionary<string, int> countByName;
        private readonly TestSelection allTests;

        /// <param name="outsideTests">By mutant id, whether code outside the tests reached it.</param>
        /// <param name="reachedByName">By full name of the tests, the mutants they reached.</param>
        /// <param name="countByName">By full name, how many tests of the run have it.</param>
        public TestReach(
            BitArray outsideTests, IReadOnlyDictionary<string, BitArray> reachedByName, IReadOnlyDictionary<string, int> countByName)
        {
            this.outsideTests = outsideTests;
            this.reachedByName = reachedByName;
            this.countByName = countByName;
            int total = 0;
            foreach (int count in countByName.Values)
            {
                total += count;
            }

            allTests = TestSelection.All(total);
        }

        /// <summary>
        /// The tests that can detect <paramref name="mutantId"/>; none when no test runs its code.
        /// </summary>
        public TestSelection SelectFor(int mutantId)
        {
            // What runs between the tests, such as a one-time setup, can decide the result of any of them.
            if (outsideTests[mutantId])
            {
                return allTests;
            }

            List<string> names = new List<string>();
            int count = 0;
            foreach (KeyValuePair<string, int> test in countByName)
            {
                if (reachedByName.TryGetValue(test.Key, out BitArray reached) && reached[mutantId])
                {
                    names.Add(test.Key);
                    count += test.Value;
                }
            }

            return TestSelection.Named(names.ToArray(), count);
        }
    }
}
