using System;
using System.Reflection;
using NUnit.Framework;
using UniMutation.Editor.Running;
using UnityEditor.TestTools.TestRunner.Api;

namespace UniMutation.Editor.Tests.Running
{
    public class FinishedTestRunsTests
    {
        /// <summary>
        /// The installed test framework still has the members that lead to its finished runs. Without them a mutation run
        /// works, but keeps every test run in memory and slows down, which no other test would notice.
        /// </summary>
        [Test]
        public void TestFramework_HasTheHandlersToTakeBack()
        {
            Type runner = typeof(TestRunnerApi).Assembly.GetType("UnityEditor.TestTools.TestRunner.EditModeRunner");

            Assert.That(FinishedTestRuns.ResolveOrNull(), Is.Not.Null);
            Assert.That(runner, Is.Not.Null);
            Assert.That(runner.GetMethod("OnBeforeAssemblyReload", BindingFlags.Instance | BindingFlags.NonPublic), Is.Not.Null);
        }
    }
}
