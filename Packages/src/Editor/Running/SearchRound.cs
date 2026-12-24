using System.Collections.Generic;

namespace UniMutation.Editor.Running
{
    /// <summary>
    /// One run of the test framework in a search for useless tests. Starting the framework takes far longer than most tests, so
    /// a run for each mutant would spend nearly all its time on that. In a round every test has a mutant of its own instead.
    /// </summary>
    internal sealed class SearchRound
    {
        /// <summary>Stands for no mutant, so that the original code runs.</summary>
        public const int NoMutant = -1;

        private readonly IReadOnlyDictionary<string, int> mutantOfTest;
        private readonly IReadOnlyDictionary<string, int> mutantOfFixture;

        private SearchRound(IReadOnlyDictionary<string, int> mutantOfTest, IReadOnlyDictionary<string, int> mutantOfFixture, bool hasMutants)
        {
            this.mutantOfTest = mutantOfTest;
            this.mutantOfFixture = mutantOfFixture;
            HasMutants = hasMutants;
        }

        /// <summary>
        /// Whether the mutants are on. A round without them shows whether the tests that failed pass again, which they do not when a
        /// mutant has left something behind in the Editor.
        /// </summary>
        public bool HasMutants { get; }

        /// <summary>Full names of the tests to run.</summary>
        public IEnumerable<string> Tests => mutantOfTest.Keys;

        /// <param name="mutantOfTest">By full name of each test, its mutant.</param>
        /// <param name="mutantOfFixture">By full name of a fixture's suite, the mutant that is on for the whole fixture, because its
        /// one-time setup or teardown runs it. The tests of the fixture have the same one.</param>
        public static SearchRound WithMutants(
            IReadOnlyDictionary<string, int> mutantOfTest, IReadOnlyDictionary<string, int> mutantOfFixture)
        {
            return new SearchRound(mutantOfTest, mutantOfFixture, true);
        }

        /// <param name="mutantToBlame">By full name of each test, the mutant to blame when it fails, or <see cref="NoMutant"/>.</param>
        public static SearchRound WithoutMutants(IReadOnlyDictionary<string, int> mutantToBlame)
        {
            return new SearchRound(mutantToBlame, new Dictionary<string, int>(), false);
        }

        /// <summary>Whether the test with this full name is in the round.</summary>
        public bool Has(string testName)
        {
            return mutantOfTest.ContainsKey(testName);
        }

        /// <summary>
        /// The mutant of a test in the round. It is on while the test runs, or, in a round without mutants, to blame when the test fails.
        /// </summary>
        public int MutantOf(string testName)
        {
            return mutantOfTest[testName];
        }

        /// <summary>The mutant that is on for the whole fixture whose suite has this full name, or <see cref="NoMutant"/>.</summary>
        public int MutantOfFixture(string suiteName)
        {
            return mutantOfFixture.TryGetValue(suiteName, out int id) ? id : NoMutant;
        }
    }
}
