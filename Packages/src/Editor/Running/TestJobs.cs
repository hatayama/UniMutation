using System;
using System.Collections;
using System.Reflection;
using NUnit.Framework.Interfaces;
using UnityEditor.TestTools.TestRunner.Api;

namespace UniMutation.Editor.Running
{
    /// <summary>
    /// The jobs of the test framework, one for each run: tells whether there is still one, and which tests it has.
    /// </summary>
    internal sealed class TestJobs
    {
        private const string HolderTypeName = "UnityEditor.TestTools.TestRunner.TestRun.TestJobDataHolder";
        private const string JobTypeName = "UnityEditor.TestTools.TestRunner.TestRun.TestJobData";
        private const BindingFlags AnyOfInstance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        private readonly PropertyInfo instance;
        private readonly FieldInfo testRuns;
        private readonly FieldInfo testTree;

        private TestJobs(PropertyInfo instance, FieldInfo testRuns, FieldInfo testTree)
        {
            this.instance = instance;
            this.testRuns = testRuns;
            this.testTree = testTree;
        }

        /// <summary>
        /// Finds the test framework's job list, and where a job keeps its tests.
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

            FieldInfo testRuns = holderType.GetField("TestRuns", AnyOfInstance);
            if (testRuns == null || !typeof(IList).IsAssignableFrom(testRuns.FieldType))
            {
                throw new InvalidOperationException(HolderTypeName + ".TestRuns is not a list in the test framework.");
            }

            FieldInfo testTree = typeof(TestRunnerApi).Assembly.GetType(JobTypeName)?.GetField("testTree", AnyOfInstance);
            if (testTree == null || testTree.FieldType != typeof(ITest))
            {
                throw new InvalidOperationException(JobTypeName + ".testTree is not a test in the test framework.");
            }

            return new TestJobs(instance, testRuns, testTree);
        }

        /// <summary>
        /// Whether every job has been cleaned up, those of finished and cancelled runs included. Starting a run before that overlaps
        /// two jobs.
        /// </summary>
        public bool IsIdle()
        {
            return Jobs().Count == 0;
        }

        /// <summary>
        /// The suite of the project with the tests that the framework has listed for the job that is running.
        /// </summary>
        public ITest Tests()
        {
            return (ITest)testTree.GetValue(Newest());
        }

        /// <summary>
        /// Gives the job that has just been started its tests, so that the framework does not list those of the project. The job takes its
        /// first step with the next update.
        /// </summary>
        public void SetTests(ITest root)
        {
            testTree.SetValue(Newest(), root);
        }

        private object Newest()
        {
            IList jobs = Jobs();
            return jobs[jobs.Count - 1];
        }

        private IList Jobs()
        {
            return (IList)testRuns.GetValue(instance.GetValue(null));
        }
    }
}
