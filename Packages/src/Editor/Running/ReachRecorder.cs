using System.Collections;
using System.Collections.Generic;

namespace UniMutation.Editor.Running
{
    /// <summary>
    /// Records which mutants each test reaches while the tests run. It is told when a suite or a test starts and finishes,
    /// each time with the mutants reached since the time before, indexed by mutant id.
    /// </summary>
    internal sealed class ReachRecorder
    {
        private readonly int mutantCount;
        private readonly bool countsSharedSuites;
        private readonly BitArray outsideSuites;
        private readonly Stack<BitArray> openSuites = new Stack<BitArray>();
        private readonly Dictionary<string, BitArray> reachedByName = new Dictionary<string, BitArray>();
        private readonly Dictionary<string, BitArray> aroundByName = new Dictionary<string, BitArray>();
        private readonly Dictionary<string, string> fixtureByName = new Dictionary<string, string>();

        // What was reached while neither a test nor a setup ran.
        private readonly BitArray withoutTests;

        // What the handlers of the project have reached since the running test started.
        private readonly BitArray inHandlers;
        private bool testIsRunning;

        // The framework lets a frame pass after the start of a suite, before it runs the setup.
        private bool onlySuiteStarted;

        /// <param name="mutantCount">One more than the highest mutant id.</param>
        /// <param name="countsSharedSuites">Whether the tests reach what runs around several fixtures, such as a
        /// <c>[SetUpFixture]</c>.</param>
        public ReachRecorder(int mutantCount, bool countsSharedSuites)
        {
            this.mutantCount = mutantCount;
            this.countsSharedSuites = countsSharedSuites;
            outsideSuites = new BitArray(mutantCount);
            withoutTests = new BitArray(mutantCount);
            inHandlers = new BitArray(mutantCount);
        }

        /// <summary>
        /// Tells what the Editor runs again and again without any test. A test reaches it only when it calls the code itself, and not by
        /// waiting while it runs.
        /// </summary>
        public void RanWithoutTests(bool[] reached)
        {
            withoutTests.Or(new BitArray(reached));
        }

        public void SuiteStarted(bool[] reached)
        {
            AddBetweenTests(reached);
            openSuites.Push(new BitArray(mutantCount));
            onlySuiteStarted = true;
        }

        /// <param name="suiteName">Full name of the suite.</param>
        /// <param name="testNames">Full names of all the tests in the suite.</param>
        /// <param name="isShared">Whether the suite stands above the fixtures, so that its code runs around all of them.</param>
        /// <param name="reached">The mutants reached since the last call.</param>
        public void SuiteFinished(string suiteName, IEnumerable<string> testNames, bool isShared, bool[] reached)
        {
            AddBetweenTests(reached);
            onlySuiteStarted = false;
            BitArray mutants = openSuites.Pop();
            if (isShared && !countsSharedSuites)
            {
                return;
            }

            foreach (string name in testNames)
            {
                Add(reachedByName, name, mutants);
                Add(aroundByName, name, mutants);
                if (!isShared)
                {
                    // The outermost suite finishes last, so it is the one that stays.
                    fixtureByName[name] = suiteName;
                }
            }
        }

        public void TestStarted(bool[] reached)
        {
            AddBetweenTests(reached);
            onlySuiteStarted = false;
            testIsRunning = true;
            inHandlers.SetAll(false);
        }

        public void TestFinished(string fullName, bool[] reached)
        {
            testIsRunning = false;
            Add(reachedByName, fullName, new BitArray(reached).Or(WithoutWhatRunsAnyway(inHandlers)));
        }

        /// <summary>
        /// Tells that the handlers of the project had their turn. Many libraries go on there with an async method that waits, so a test can
        /// have caused what they ran. They also have their turn while no test does.
        /// </summary>
        /// <param name="reached">The mutants that they reached. No other call tells them.</param>
        public void HandlersRan(bool[] reached)
        {
            if (onlySuiteStarted)
            {
                RanWithoutTests(reached);
            }

            // What runs now and then would otherwise count for all the tests of a fixture as soon as it runs between two of them.
            if (testIsRunning)
            {
                inHandlers.Or(new BitArray(reached));
            }
        }

        /// <summary>
        /// Tells that the framework takes its next step.
        /// </summary>
        /// <param name="lastStep">The mutants that its last step reached since the last call.</param>
        /// <param name="sinceThen">Those that were reached after that step. The test or the setup that is running can have caused it,
        /// but so can an object that an earlier test has left in the scene.</param>
        /// <returns>The mutants that count as reached since the last call.</returns>
        public bool[] StepStarted(bool[] lastStep, bool[] sinceThen)
        {
            if (onlySuiteStarted)
            {
                RanWithoutTests(sinceThen);
                onlySuiteStarted = false;
            }

            bool[] marks = new bool[mutantCount];
            WithoutWhatRunsAnyway(new BitArray(sinceThen)).Or(new BitArray(lastStep)).CopyTo(marks, 0);
            return marks;
        }

        /// <summary>
        /// Ends the recording.
        /// </summary>
        /// <param name="testNames">The full name of every test in the results of the run.</param>
        /// <param name="failedNames">The full names of those that failed. The tests with these names are left out.</param>
        /// <param name="reached">The mutants reached since the last call.</param>
        public TestReach Finish(IEnumerable<string> testNames, IReadOnlyCollection<string> failedNames, bool[] reached)
        {
            AddBetweenTests(reached);
            // Counted from the results, because the framework can report one test several times while it runs.
            Dictionary<string, int> countByName = new Dictionary<string, int>();
            foreach (string name in testNames)
            {
                countByName[name] = countByName.TryGetValue(name, out int count) ? count + 1 : 1;
            }

            foreach (string name in failedNames)
            {
                countByName.Remove(name);
            }

            foreach (string name in countByName.Keys)
            {
                Add(reachedByName, name, countsSharedSuites ? outsideSuites : new BitArray(mutantCount));
            }

            return new TestReach(mutantCount, reachedByName, aroundByName, fixtureByName, countByName);
        }

        private BitArray WithoutWhatRunsAnyway(BitArray reached)
        {
            return new BitArray(withoutTests).Not().And(reached);
        }

        // What runs between the tests of a suite, such as the one-time setup of a fixture, can decide the result of any test
        // in it, so it counts for all of them.
        private void AddBetweenTests(bool[] reached)
        {
            BitArray current = openSuites.Count > 0 ? openSuites.Peek() : outsideSuites;
            current.Or(new BitArray(reached));
        }

        // Tests can share a name, and a run gets its tests by name, so they are kept as one.
        private void Add(Dictionary<string, BitArray> mutantsByName, string fullName, BitArray mutants)
        {
            if (!mutantsByName.TryGetValue(fullName, out BitArray all))
            {
                all = new BitArray(mutantCount);
                mutantsByName.Add(fullName, all);
            }

            all.Or(mutants);
        }
    }
}
