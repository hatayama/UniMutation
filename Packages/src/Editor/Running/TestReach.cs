using System.Collections;
using System.Collections.Generic;
using System.Linq;

namespace UniMutation.Editor.Running
{
    /// <summary>
    /// Which tests run the code of each mutant, as recorded while they ran against the original code. A test that never
    /// passes a mutant behaves the same with that mutant switched on, so it does not have to run against it.
    /// </summary>
    internal sealed class TestReach
    {
        private readonly IReadOnlyDictionary<string, BitArray> reachedByName;
        private readonly IReadOnlyDictionary<string, int> countByName;

        /// <param name="reachedByName">By full name of every test, the ids of the mutants it reached.</param>
        /// <param name="countByName">By full name, how many tests of the run have it.</param>
        public TestReach(IReadOnlyDictionary<string, BitArray> reachedByName, IReadOnlyDictionary<string, int> countByName)
        {
            this.reachedByName = reachedByName;
            this.countByName = countByName;
        }

        /// <summary>
        /// The tests that can detect <paramref name="mutantId"/>; none when no test runs its code.
        /// </summary>
        public TestSelection SelectFor(int mutantId)
        {
            string[] names = countByName.Keys.Where(name => reachedByName[name][mutantId]).ToArray();
            int count = names.Sum(name => countByName[name]);
            // All the tests need no names, which the framework would compare with every test.
            return names.Length > 0 && names.Length == countByName.Count ? TestSelection.All(count) : TestSelection.Named(names, count);
        }
    }
}
