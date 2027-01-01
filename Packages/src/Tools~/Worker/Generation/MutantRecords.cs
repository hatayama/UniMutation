using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Stryker.Abstractions;
using UniMutation.Worker.Protocol;

namespace UniMutation.Worker.Generation
{
    /// <summary>
    /// Turns Stryker's mutants into the records UniMutation reports, deciding which ones will run.
    /// </summary>
    internal static class MutantRecords
    {
        public const string Pending = "Pending";
        public const string CompileError = "CompileError";
        public const string Ignored = "Ignored";

        /// <summary>The status reason of a mutant rolled back because it does not compile.</summary>
        public const string RolledBackReason = "rolled back: does not compile";

        /// <summary>The status reason of a mutant ignored because its code runs once, during type initialization.</summary>
        public const string StaticReason = "static context: evaluated once";

        /// <summary>The status reason of a mutant that does not run because its code did not change since the request's revision.</summary>
        public const string NotChangedReason = "not changed since the revision";

        /// <summary>
        /// Builds the record for <paramref name="mutant"/>. Its position is taken from the original source, 1-based,
        /// with the end exclusive.
        /// </summary>
        /// <exception cref="InternalGenerationException">Stryker left the mutant in a state generation never produces.</exception>
        public static MutantRecord ToRecord(IReadOnlyMutant mutant, IReadOnlySet<int> rolledBackIds, string projectRoot)
        {
            SyntaxNode original = mutant.Mutation.OriginalNode;
            FileLinePositionSpan span = original.GetLocation().GetLineSpan();
            string filePath = original.SyntaxTree.FilePath;
            (string status, string reason) = Status(mutant, rolledBackIds);
            return new MutantRecord
            {
                Id = mutant.Id,
                FilePath = filePath,
                RelativePath = ProjectPath.Relative(projectRoot, filePath),
                MutatorName = mutant.Mutation.Type.ToString(),
                Description = mutant.Mutation.DisplayName ?? "",
                OriginalText = original.ToString(),
                Replacement = TokenSeparator.SeparateAll(mutant.Mutation.ReplacementNode).ToString(),
                StartLine = span.StartLinePosition.Line + 1,
                StartColumn = span.StartLinePosition.Character + 1,
                EndLine = span.EndLinePosition.Line + 1,
                EndColumn = span.EndLinePosition.Character + 1,
                Status = status,
                StatusReason = reason,
                Kind = CodeKind.Of(original, mutant.Mutation.Type),
            };
        }

        /// <summary>
        /// Has <paramref name="records"/> ignored for <paramref name="reason"/>, except <paramref name="kept"/>. One that does not
        /// compile, or is ignored for another such reason, keeps its own. One in a static context does not: that it could not be
        /// tested matters only for the code that the run is about.
        /// </summary>
        public static void Ignore(IEnumerable<MutantRecord> records, IReadOnlySet<int> kept, string reason)
        {
            foreach (MutantRecord record in records
                         .Where(record => record.Status == Pending || record.StatusReason == StaticReason)
                         .Where(record => !kept.Contains(record.Id)))
            {
                record.Status = Ignored;
                record.StatusReason = reason;
            }
        }

        // The order matters: a rolled back mutant may still be Pending in Stryker's eyes, and a static one may be
        // both Pending and IsStaticValue.
        private static (string Status, string Reason) Status(IReadOnlyMutant mutant, IReadOnlySet<int> rolledBackIds)
        {
            if (rolledBackIds.Contains(mutant.Id))
            {
                return (CompileError, RolledBackReason);
            }

            // Stryker marks mutants it could not place in the code this way; they are not in the source at all.
            if (mutant.ResultStatus == MutantStatus.CompileError)
            {
                return (CompileError, mutant.ResultStatusReason ?? "");
            }

            // A static initializer runs once per domain, so switching the mutant on later would change nothing.
            if (mutant.IsStaticValue)
            {
                return (Ignored, StaticReason);
            }

            if (mutant.ResultStatus == MutantStatus.Ignored)
            {
                return (Ignored, mutant.ResultStatusReason ?? "");
            }

            if (mutant.ResultStatus == MutantStatus.Pending)
            {
                return (Pending, "");
            }

            throw new InternalGenerationException(
                "Mutant " + mutant.Id + " has the status " + mutant.ResultStatus + ", which generation never produces.");
        }
    }
}
