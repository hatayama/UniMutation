using System.Collections;
using System.Collections.Generic;

namespace UniMutation.Editor.Running
{
    /// <summary>
    /// Collects which mutants the code reached during each test and between the tests.
    /// </summary>
    internal sealed class ReachRecorder
    {
        private readonly BitArray outsideTests;
        private readonly Dictionary<string, BitArray> reachedByName = new Dictionary<string, BitArray>();

        /// <param name="mutantCount">One more than the highest mutant id.</param>
        public ReachRecorder(int mutantCount)
        {
            outsideTests = new BitArray(mutantCount);
        }

        /// <summary>
        /// Adds the mutants reached while no test ran. <paramref name="reached"/> is indexed by mutant id.
        /// </summary>
        public void AddOutsideTests(bool[] reached)
        {
            outsideTests.Or(new BitArray(reached));
        }

        /// <summary>
        /// Adds the mutants reached while the test named <paramref name="fullName"/> ran, including its setup and teardown.
        /// </summary>
        public void AddTest(string fullName, bool[] reached)
        {
            BitArray mutants = new BitArray(reached);
            // Tests can share a name, and the framework runs tests by name, so they are kept as one.
            reachedByName[fullName] = reachedByName.TryGetValue(fullName, out BitArray earlier) ? earlier.Or(mutants) : mutants;
        }

        /// <summary>
        /// Ends the recording. <paramref name="testNames"/> has the full name of every test in the results of the run.
        /// </summary>
        public TestReach Finish(IEnumerable<string> testNames)
        {
            // Counted from the results, because the framework can report one test several times while it runs.
            Dictionary<string, int> countByName = new Dictionary<string, int>();
            foreach (string name in testNames)
            {
                countByName[name] = countByName.TryGetValue(name, out int count) ? count + 1 : 1;
            }

            return new TestReach(outsideTests, reachedByName, countByName);
        }
    }
}
