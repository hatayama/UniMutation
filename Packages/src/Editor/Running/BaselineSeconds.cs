using System;
using System.Collections.Generic;
using System.Linq;

namespace UniMutation.Editor.Running
{
    /// <summary>
    /// Tells how long each test took without mutants, with an equal share of the time that the run spent outside the tests.
    /// </summary>
    internal static class BaselineSeconds
    {
        /// <param name="tests">The name and the duration in seconds of each test that ran. A name may come more than once.</param>
        /// <param name="runSeconds">How long the whole run took.</param>
        public static Dictionary<string, double> Measure(IReadOnlyCollection<(string Name, double Seconds)> tests, double runSeconds)
        {
            if (tests.Count == 0)
            {
                return new Dictionary<string, double>(StringComparer.Ordinal);
            }

            // The framework also takes time between the tests, with fast ones more than the tests themselves.
            double between = Math.Max(0, runSeconds - tests.Sum(test => test.Seconds)) / tests.Count;
            return tests.GroupBy(test => test.Name, StringComparer.Ordinal)
                .ToDictionary(group => group.Key, group => group.Sum(test => test.Seconds + between), StringComparer.Ordinal);
        }
    }
}
