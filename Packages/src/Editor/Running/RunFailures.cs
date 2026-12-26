using System;
using System.Collections.Generic;
using System.Linq;

namespace UniMutation.Editor.Running
{
    /// <summary>
    /// Collects the failed tests of a run, and tells the ones that ran from the ones that a failed setup stopped. The test
    /// framework reports both as failed, but a test that did not run has not checked anything: if it counted, one mutant in a
    /// common setup would make every test look useful.
    /// </summary>
    internal sealed class RunFailures
    {
        private const string FailedInParent = "(Parent)";

        // One error fails the test that runs at that moment, or all the tests of a fixture in its one-time setup. When it fails more tests
        // than this one by one, it is the mutant that logs it.
        private const int MostTestsOfOthers = 3;

        // A setup of the test itself leaves no other trace in the result than how the message begins. When the test fails
        // first and its teardown after it, the message begins with the failure of the test.
        private static readonly string[] SetUpMessages = { "SetUp : ", "BeforeTest : " };

        private readonly FailureSource source;
        private readonly List<string> failed = new List<string>();
        private readonly List<string> failedByCheck = new List<string>();
        private readonly List<string> stopped = new List<string>();
        private int logged;
        private int loggedOneByOne;

        public RunFailures(FailureSource source)
        {
            this.source = source;
        }

        /// <summary>Full names of the tests that ran and failed.</summary>
        public string[] Failed => failed.ToArray();

        /// <summary>Those of <see cref="Failed"/> that found something wrong themselves, each once.</summary>
        public string[] FailedByCheck => failedByCheck.Distinct().ToArray();

        /// <summary>Full names of the tests that failed without running, each once.</summary>
        public string[] Stopped => stopped.Except(failed).ToArray();

        /// <summary>Number of all the failed tests.</summary>
        public int Count => failed.Count + stopped.Count;

        /// <summary>
        /// Whether something that another mutant left behind can have caused all the failures by logging an error.
        /// </summary>
        public bool CanBeOfAnotherMutant => logged > 0 && logged == Count && loggedOneByOne <= MostTestsOfOthers;

        /// <summary>
        /// Adds a failed test with the result state, the message and the stack trace that the test framework gives. The last two can
        /// be null.
        /// </summary>
        public void Add(string fullName, string resultState, string message, string stackTrace)
        {
            bool isInParent = resultState.EndsWith(FailedInParent, StringComparison.Ordinal);
            bool didNotRun = isInParent
                || (message != null && SetUpMessages.Any(start => message.StartsWith(start, StringComparison.Ordinal)));
            (didNotRun ? stopped : failed).Add(fullName);
            if (FailureSource.IsLoggedError(message))
            {
                logged += 1;
                loggedOneByOne += isInParent ? 0 : 1;
            }

            if (!didNotRun && source.IsCheck(resultState, message, stackTrace))
            {
                failedByCheck.Add(fullName);
            }
        }

        public void Clear()
        {
            failed.Clear();
            failedByCheck.Clear();
            stopped.Clear();
            logged = 0;
            loggedOneByOne = 0;
        }
    }
}
