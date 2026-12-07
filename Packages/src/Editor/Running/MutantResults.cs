using System;
using System.Collections.Generic;
using System.Linq;
using UniMutation.Editor.Protocol;

namespace UniMutation.Editor.Running
{
    /// <summary>
    /// Keeps one result per mutant, also for a mutant that a search for useless tests runs in several parts, each with other
    /// tests.
    /// </summary>
    internal static class MutantResults
    {
        /// <summary>
        /// Adds <paramref name="result"/> to <paramref name="results"/>, or joins it with the one its mutant already has.
        /// </summary>
        public static void Add(List<MutantResultData> results, MutantResultData result)
        {
            MutantResultData earlier = results.Find(other => other.id == result.id);
            if (earlier == null)
            {
                results.Add(result);
                return;
            }

            IReadOnlyCollection<string> detectedEarlier = DetectingTests.Of(earlier);
            string[] detecting = detectedEarlier.Union(DetectingTests.Of(result)).ToArray();
            // An outcome that names the tests that detected the mutant stays; one that names none tells less than the new one.
            if (detectedEarlier.Count == 0)
            {
                earlier.outcome = result.outcome;
                earlier.lastStartedTest = result.lastStartedTest;
                earlier.guardKind = result.guardKind;
                earlier.detail = result.detail;
            }

            earlier.failedTests = detecting;
            earlier.total = Math.Max(0, earlier.total) + Math.Max(0, result.total);
            earlier.passed = Math.Max(0, earlier.passed) + Math.Max(0, result.passed);
            earlier.durationMs += result.durationMs;
        }
    }
}
