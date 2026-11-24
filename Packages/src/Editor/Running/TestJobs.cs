using System;
using System.Collections;
using System.Reflection;
using UnityEditor.TestTools.TestRunner.Api;

namespace UniMutation.Editor.Running
{
    /// <summary>
    /// Tells whether the test framework still has a test job, finished or cancelled runs included, that has not been
    /// cleaned up. Starting a run before that overlaps two jobs.
    /// </summary>
    internal sealed class TestJobs
    {
        private const string HolderTypeName = "UnityEditor.TestTools.TestRunner.TestRun.TestJobDataHolder";

        private readonly PropertyInfo instance;
        private readonly FieldInfo testRuns;

        private TestJobs(PropertyInfo instance, FieldInfo testRuns)
        {
            this.instance = instance;
            this.testRuns = testRuns;
        }

        /// <summary>
        /// Finds the test framework's job list.
        /// </summary>
        /// <exception cref="InvalidOperationException">This test framework keeps its jobs in another shape.</exception>
        public static TestJobs Resolve()
        {
            // The framework reports RunFinished before its clean-up (undo, scene restore) has run on later frames, and
            // removes the job only after that. It has no public way to ask, so the internal job list is read. Guessing
            // "finished" when the shape differs would overlap jobs silently, so a missing member stops the run.
            Type holderType = typeof(TestRunnerApi).Assembly.GetType(HolderTypeName);
            if (holderType == null || holderType.BaseType == null)
            {
                throw new InvalidOperationException(HolderTypeName + " is not in the test framework.");
            }

            PropertyInfo instance = holderType.BaseType.GetProperty("instance", BindingFlags.Static | BindingFlags.Public);
            if (instance == null)
            {
                throw new InvalidOperationException(HolderTypeName + ".instance is not in the test framework.");
            }

            FieldInfo testRuns = holderType.GetField("TestRuns", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (testRuns == null || !typeof(IList).IsAssignableFrom(testRuns.FieldType))
            {
                throw new InvalidOperationException(HolderTypeName + ".TestRuns is not a list in the test framework.");
            }

            return new TestJobs(instance, testRuns);
        }

        public bool IsIdle()
        {
            IList runs = (IList)testRuns.GetValue(instance.GetValue(null));
            return runs.Count == 0;
        }
    }
}
