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

        /// <param name="mutantCount">One more than the highest mutant id.</param>
        /// <param name="reachedByName">By full name of every test, the ids of the mutants it reached.</param>
        /// <param name="countByName">By full name, how many tests of the run have it.</param>
        public TestReach(
            int mutantCount, IReadOnlyDictionary<string, BitArray> reachedByName, IReadOnlyDictionary<string, int> countByName)
        {
            MutantCount = mutantCount;
            this.reachedByName = reachedByName;
            this.countByName = countByName;
        }

        /// <summary>One more than the highest mutant id.</summary>
        public int MutantCount { get; }

        /// <summary>The full name of every test, once each.</summary>
        public IEnumerable<string> Names => countByName.Keys;

        /// <summary>
        /// The tests that can detect <paramref name="mutantId"/>; none when no test runs its code.
        /// </summary>
        public TestSelection SelectFor(int mutantId)
        {
            return SelectAmong(Names, mutantId);
        }

        /// <summary>
        /// The tests with the given names that can detect <paramref name="mutantId"/>.
        /// </summary>
        public TestSelection SelectAmong(IEnumerable<string> names, int mutantId)
        {
            string[] selected = names.Where(name => reachedByName[name][mutantId]).ToArray();
            int count = selected.Sum(name => countByName[name]);
            // All the tests need no names, which the framework would compare with every test.
            return selected.Length > 0 && selected.Length == countByName.Count
                ? TestSelection.All(count)
                : TestSelection.Named(selected, count);
        }

        /// <summary>
        /// The ids of the mutants that the tests named <paramref name="name"/> reach; none when there is no such test.
        /// </summary>
        public IEnumerable<int> MutantsOf(string name)
        {
            return reachedByName.TryGetValue(name, out BitArray reached)
                ? Enumerable.Range(0, MutantCount).Where(id => reached[id])
                : Enumerable.Empty<int>();
        }
    }
}
