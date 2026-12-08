using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace UniMutation.E2E.Tests
{
    /// <summary>
    /// Reads one section of a run's summary.md.
    /// </summary>
    internal static class SummarySection
    {
        /// <summary>
        /// The lines between <paramref name="heading"/> and the next heading, without the blank ones; none when the summary has
        /// no such section.
        /// </summary>
        public static List<string> Read(string path, string heading)
        {
            return File.ReadAllLines(path)
                .SkipWhile(line => line != heading)
                .Skip(1)
                .TakeWhile(line => !line.StartsWith("## ", StringComparison.Ordinal))
                .Where(line => line.Length > 0)
                .ToList();
        }
    }
}
