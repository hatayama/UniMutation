using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace UniMutation.E2E.Tests
{
    /// <summary>
    /// The outcomes of a run and the sample's expected ones, as rows that can be compared: where the mutant is, what it
    /// changes, and how it ended, in ordinal order. The id and the original text are left out, so the sample's comments
    /// can change without breaking the tests.
    /// </summary>
    internal static class OutcomeRows
    {
        /// <summary>
        /// The rows of a run's outcomes.tsv.
        /// </summary>
        public static List<string> Actual(string outcomesPath)
        {
            int[] columns = { 1, 2, 3, 4, 6, 7, 8 };
            return Rows(outcomesPath)
                .Select(line => line.Split('\t'))
                .Select(fields => string.Join("\t", columns.Select(column => column < fields.Length ? fields[column] : "")))
                .OrderBy(line => line, StringComparer.Ordinal)
                .ToList();
        }

        /// <summary>
        /// The rows of one of the sample's expected tables, which holds only the compared columns.
        /// </summary>
        public static List<string> Expected(string project, string expectedTable)
        {
            return Rows(Path.Combine(SampleFiles.Sample(project), expectedTable))
                .OrderBy(line => line, StringComparer.Ordinal)
                .ToList();
        }

        /// <summary>
        /// The expected <paramref name="rows"/> for a run in which only those that <paramref name="runs"/> chooses were to run.
        /// </summary>
        public static List<string> WhenOnly(IEnumerable<string> rows, Func<string, bool> runs)
        {
            return rows
                .Select(row => runs(row) ? row : Ignored(row))
                .OrderBy(row => row, StringComparer.Ordinal)
                .ToList();
        }

        // The last two columns are whether the mutant can run and how it ended. One that cannot run anyway stays as it is.
        private static string Ignored(string row)
        {
            string[] fields = row.Split('\t');
            return fields[^2] == "Pending" ? string.Join("\t", fields.SkipLast(2).Concat(new[] { "Ignored", "" })) : row;
        }

        /// <summary>
        /// The rows of the two comparisons in SampleMath.IsAdult, whose test can be made slow.
        /// </summary>
        public static List<string> OfIsAdult(IEnumerable<string> rows)
        {
            return rows
                .Where(row => row.StartsWith("Assets/UniMutationSample/Target/SampleMath.cs\t", StringComparison.Ordinal)
                    && row.Contains("\tage ", StringComparison.Ordinal))
                .ToList();
        }

        /// <summary>
        /// The rows of the two setups in the fixture SampleSetupTests, the first ones in SampleSetup, which can be made slow.
        /// </summary>
        public static List<string> OfSetups(IEnumerable<string> rows)
        {
            return rows
                .Where(row => row.StartsWith("Assets/UniMutationSample/Target/SampleSetup.cs\t1", StringComparison.Ordinal))
                .Take(2)
                .ToList();
        }

        private static IEnumerable<string> Rows(string path)
        {
            return File.ReadAllLines(path).Skip(1).Where(line => line.Length > 0);
        }
    }
}
