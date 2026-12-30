using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UniMutation.Worker.Protocol;
using UniMutation.Worker.Reporting;

namespace UniMutation.Worker.Generation
{
    /// <summary>
    /// The mutants of an earlier report that no test detected, to be found again among the mutants of the code as it is now.
    /// The code may have changed since, so ids and lines say little: a mutant is known by its file and by what it changes.
    /// </summary>
    internal sealed class MissedMutants
    {
        /// <summary>The status reason of a mutant that does not run because the earlier run did not miss it.</summary>
        public const string NotMissedReason = "not missed in the earlier report";

        private readonly IReadOnlyList<ReportedMutant> earlier;

        private MissedMutants(IReadOnlyList<ReportedMutant> earlier)
        {
            this.earlier = earlier;
        }

        /// <summary>
        /// Reads the report in <paramref name="reportFolder"/>.
        /// </summary>
        /// <exception cref="InvalidRequestException">The folder holds no table of a report, or that of a run that left mutants
        /// out.</exception>
        public static MissedMutants Read(string reportFolder)
        {
            string path = Path.Combine(reportFolder, ReportBuilder.OutcomesFileName);
            IReadOnlyList<ReportedMutant>? earlier = File.Exists(path) ? OutcomesTsv.ParseOrNull(File.ReadAllText(path)) : null;
            if (earlier == null)
            {
                throw new InvalidRequestException(
                    "--only-missed " + reportFolder + ": there is no " + ReportBuilder.OutcomesFileName + " of a UniMutation report");
            }

            int notRun = earlier.Count(mutant => mutant.Reported.Status == OutcomeMapping.Pending);
            if (notRun > 0)
            {
                throw new InvalidRequestException(
                    "--only-missed " + reportFolder + ": " + notRun + " of its mutants did not run, as in a run with --find-useless-tests, " +
                    "so it does not tell which ones the tests miss");
            }

            return new MissedMutants(earlier);
        }

        /// <summary>
        /// The files that hold a missed mutant, relative to the project with '/'.
        /// </summary>
        public IReadOnlySet<string> Files()
        {
            return earlier.Where(IsMissed).Select(mutant => mutant.Mutant.RelativePath).ToHashSet(StringComparer.Ordinal);
        }

        /// <summary>
        /// The ids of those <paramref name="mutants"/> that the earlier run missed. <paramref name="mutants"/> holds all the
        /// mutants of every file that it has any of.
        /// </summary>
        public IReadOnlySet<int> IdsAmong(IReadOnlyList<MutantRecord> mutants)
        {
            return Find(mutants).SelectMany(entry => entry.Now).Select(mutant => mutant.Id).ToHashSet();
        }

        /// <summary>
        /// Tells for all the missed mutants what became of them among <paramref name="mutants"/>, the mutants of the whole run.
        /// </summary>
        public MissedRecord Account(IReadOnlyList<MutantRecord> mutants)
        {
            List<(MutantRecord Missed, IReadOnlyList<MutantRecord> Now)> found = Find(mutants).ToList();
            return new MissedRecord
            {
                Earlier = found.Count,
                CannotRun = found.Count(entry => entry.Now.Count > 0 && entry.Now.All(mutant => mutant.Status != MutantRecords.Pending)),
                NotFound = found.Where(entry => entry.Now.Count == 0).Select(entry => entry.Missed).ToArray(),
            };
        }

        // The same change can be made in several places of a file. As long as the file has as many of them as before, they are
        // taken in their order. Otherwise nothing tells which one was missed, so all of them stand for it: one too many costs a
        // moment, and one too few would leave out a mutant without a word.
        private IEnumerable<(MutantRecord Missed, IReadOnlyList<MutantRecord> Now)> Find(IReadOnlyList<MutantRecord> mutants)
        {
            ILookup<(string, string, string, string), MutantRecord> now = InOrder(mutants).ToLookup(Change);
            foreach (IGrouping<(string, string, string, string), ReportedMutant> before in earlier
                         .OrderBy(mutant => mutant.Mutant.StartLine)
                         .ThenBy(mutant => mutant.Mutant.StartColumn)
                         .ThenBy(mutant => mutant.Mutant.Id)
                         .GroupBy(mutant => Change(mutant.Mutant)))
            {
                List<MutantRecord> same = now[before.Key].ToList();
                bool inOrder = same.Count == before.Count();
                foreach ((ReportedMutant mutant, int index) in before.Select((mutant, index) => (mutant, index)).Where(entry => IsMissed(entry.mutant)))
                {
                    yield return (mutant.Mutant, inOrder ? new[] { same[index] } : same);
                }
            }
        }

        private static IEnumerable<MutantRecord> InOrder(IEnumerable<MutantRecord> mutants)
        {
            return mutants.OrderBy(mutant => mutant.StartLine).ThenBy(mutant => mutant.StartColumn).ThenBy(mutant => mutant.Id);
        }

        private static (string, string, string, string) Change(MutantRecord mutant)
        {
            return (mutant.RelativePath, mutant.MutatorName, mutant.OriginalText, mutant.Replacement);
        }

        private static bool IsMissed(ReportedMutant mutant)
        {
            return mutant.Reported.Status == OutcomeMapping.Survived || mutant.Reported.Status == OutcomeMapping.NoCoverage;
        }
    }
}
