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
        private readonly bool hasAllTests;

        /// <param name="mutantCount">One more than the highest mutant id.</param>
        /// <param name="reachedByName">By full name of every test, the ids of the mutants it reached.</param>
        /// <param name="countByName">By full name, how many tests of the run have it. Only these tests are selected.</param>
        /// <param name="hasAllTests">Whether <paramref name="countByName"/> has every test of the session.</param>
        public TestReach(
            int mutantCount,
            IReadOnlyDictionary<string, BitArray> reachedByName,
            IReadOnlyDictionary<string, int> countByName,
            bool hasAllTests)
        {
            MutantCount = mutantCount;
            this.reachedByName = reachedByName;
            this.countByName = countByName;
            this.hasAllTests = hasAllTests;
        }

        /// <summary>One more than the highest mutant id.</summary>
        public int MutantCount { get; }

        /// <summary>The full name of every test that can be selected, once each.</summary>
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
            return hasAllTests && selected.Length > 0 && selected.Length == countByName.Count
                ? TestSelection.All(count)
                : TestSelection.Named(selected, count);
        }

        /// <summary>
        /// The full names of the tests in <paramref name="selection"/>, also when it is all of them.
        /// </summary>
        public IReadOnlyCollection<string> NamesOf(TestSelection selection)
        {
            return selection.Names.Length > 0 ? selection.Names : Names.ToArray();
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
