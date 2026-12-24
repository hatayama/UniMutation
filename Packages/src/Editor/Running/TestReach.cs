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
        private readonly IReadOnlyDictionary<string, BitArray> aroundByName;
        private readonly IReadOnlyDictionary<string, string> fixtureByName;
        private readonly IReadOnlyDictionary<string, int> countByName;
        private readonly bool hasAllTests;

        /// <param name="mutantCount">One more than the highest mutant id.</param>
        /// <param name="reachedByName">By full name of every test, the ids of the mutants it reached.</param>
        /// <param name="aroundByName">By full name, those of them that the setups and teardowns around the tests reached.</param>
        /// <param name="fixtureByName">By full name, the full name of the suite of the test's fixture.</param>
        /// <param name="countByName">By full name, how many tests of the run have it. Only these tests are selected.</param>
        /// <param name="hasAllTests">Whether <paramref name="countByName"/> has every test of the session.</param>
        public TestReach(
            int mutantCount,
            IReadOnlyDictionary<string, BitArray> reachedByName,
            IReadOnlyDictionary<string, BitArray> aroundByName,
            IReadOnlyDictionary<string, string> fixtureByName,
            IReadOnlyDictionary<string, int> countByName,
            bool hasAllTests)
        {
            MutantCount = mutantCount;
            this.reachedByName = reachedByName;
            this.aroundByName = aroundByName;
            this.fixtureByName = fixtureByName;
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
            string[] selected = Names.Where(name => reachedByName[name][mutantId]).ToArray();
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
        /// How many tests are named <paramref name="name"/>.
        /// </summary>
        public int CountOf(string name)
        {
            return countByName[name];
        }

        /// <summary>
        /// The ids of the mutants that the tests named <paramref name="name"/> reach; none when there is no such test.
        /// </summary>
        public IEnumerable<int> MutantsOf(string name)
        {
            return Ids(reachedByName, name);
        }

        /// <summary>
        /// Those of <see cref="MutantsOf"/> that a setup or a teardown around the tests reaches, so that they have to be switched on
        /// before it runs.
        /// </summary>
        public IEnumerable<int> MutantsAround(string name)
        {
            return Ids(aroundByName, name);
        }

        /// <summary>
        /// The full name of the outermost suite that holds only tests of the fixture of the tests named <paramref name="name"/>, or
        /// "" when there is none.
        /// </summary>
        public string FixtureOf(string name)
        {
            return fixtureByName.TryGetValue(name, out string fixture) ? fixture : "";
        }

        private IEnumerable<int> Ids(IReadOnlyDictionary<string, BitArray> mutantsByName, string name)
        {
            return mutantsByName.TryGetValue(name, out BitArray mutants)
                ? Enumerable.Range(0, MutantCount).Where(id => mutants[id])
                : Enumerable.Empty<int>();
        }
    }
}
