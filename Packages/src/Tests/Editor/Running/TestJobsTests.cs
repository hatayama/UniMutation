using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using NUnit.Framework.Interfaces;
using UniMutation.Editor.Running;

namespace UniMutation.Editor.Tests.Running
{
    public class TestJobsTests
    {
        /// <summary>
        /// The installed test framework still keeps the tests of a job where they are looked for: this test is among those of the job that
        /// runs it. Without them no mutation run can start.
        /// </summary>
        [Test]
        public void Tests_HasThisTest()
        {
            TestJobs jobs = TestJobs.Resolve();

            Assert.That(jobs.IsIdle(), Is.False);
            Assert.That(NamesIn(jobs.Tests()), Does.Contain(TestContext.CurrentContext.Test.FullName));
        }

        private static IEnumerable<string> NamesIn(ITest test)
        {
            return test.IsSuite ? test.Tests.SelectMany(NamesIn) : new[] { test.FullName };
        }
    }
}
