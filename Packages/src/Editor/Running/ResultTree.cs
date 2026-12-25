using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UniMutation.Editor.Protocol;
using UnityEditor.TestTools.TestRunner.Api;

namespace UniMutation.Editor.Running
{
    /// <summary>
    /// Reads the results of a run, which the test framework reports as a tree of suites with the tests as its leaves.
    /// </summary>
    internal static class ResultTree
    {
        /// <summary>
        /// The results of all the tests below <paramref name="result"/>, or the result itself when it is that of a test.
        /// </summary>
        public static List<ITestResultAdaptor> TestsOf(ITestResultAdaptor result)
        {
            return result.Test.IsSuite ? result.Children.SelectMany(TestsOf).ToList() : new List<ITestResultAdaptor> { result };
        }

        /// <summary>
        /// Whether <paramref name="suite"/> stands above the fixtures. The suite of a fixture has the type of its tests, and the one of a
        /// test method with several cases has the method. A <c>[SetUpFixture]</c> has another type, and a namespace or an assembly has none.
        /// </summary>
        /// <param name="suite">The suite.</param>
        /// <param name="tests">The results of all the tests in it.</param>
        public static bool IsAboveFixtures(ITestAdaptor suite, IReadOnlyCollection<ITestResultAdaptor> tests)
        {
            return suite.Method == null && tests.All(test => test.Test.TypeInfo?.FullName != suite.TypeInfo?.FullName);
        }

        /// <summary>
        /// What the session and the report need to know about each of <paramref name="tests"/>.
        /// </summary>
        /// <param name="tests">The results of the tests.</param>
        /// <param name="targets">Names of the target assemblies.</param>
        public static List<TestRecordData> RecordsOf(IEnumerable<ITestResultAdaptor> tests, IReadOnlyCollection<string> targets)
        {
            TestCode code = new TestCode();
            AssetLoads loads = AssetLoads.ByUnity();
            TargetUsers users = TargetUsers.FromLoaded(targets);
            return tests.Select(test =>
            {
                IReadOnlyCollection<MethodBase> calls = CallsOf(test.Test, code);
                return new TestRecordData
                {
                    fullName = test.FullName,
                    fixture = test.Test.TypeInfo?.FullName ?? "(unknown)",
                    method = test.Test.Method?.Name ?? "",
                    loadsAsset = loads.AreAmong(calls),
                    mostCalled = users.MostCalledIn(
                        calls.GroupBy(call => call.Module.Assembly).Select(called => (called.Key.GetName().Name, called.Count()))),
                };
            }).ToList();
        }

        private static IReadOnlyCollection<MethodBase> CallsOf(ITestAdaptor test, TestCode code)
        {
            return test.Method == null || test.TypeInfo == null
                ? Array.Empty<MethodBase>()
                : code.CallsOf(test.Method.MethodInfo, test.TypeInfo.Type);
        }
    }
}
