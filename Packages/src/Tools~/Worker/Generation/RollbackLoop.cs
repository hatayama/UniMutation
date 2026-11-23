using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Emit;
using Stryker.Core.Compiling;

namespace UniMutation.Worker.Generation
{
    /// <summary>
    /// Compiles the mutated code and rolls back the mutants that break compilation until it compiles, with the same
    /// attempt count and escalation of modes as Stryker.NET's compiling process.
    /// </summary>
    internal static class RollbackLoop
    {
        private const int MaxAttempt = 50;
        private const int ReportedErrorCount = 20;

        /// <summary>
        /// Returns the ids of the rolled back mutants. Afterwards <paramref name="content"/> compiles without errors.
        /// </summary>
        /// <exception cref="UnattributableCompileErrorsException">Errors remain that no mutant explains.</exception>
        public static IReadOnlyCollection<int> Run(CompilationContent content)
        {
            // The rollback process accumulates the rolled back ids, so one instance serves exactly one generation.
            CSharpRollbackProcess rollback = new CSharpRollbackProcess();
            EmitResult emit = content.Compilation.Emit(Stream.Null);
            if (emit.Success)
            {
                return new List<int>();
            }

            // Stryker stops on these too: an error without a location cannot be traced to a mutant.
            List<Diagnostic> withoutLocation = Errors(emit)
                .Where(diagnostic => diagnostic.Location == Location.None)
                .ToList();
            if (withoutLocation.Count > 0)
            {
                throw new UnattributableCompileErrorsException(Describe(withoutLocation));
            }

            ICSharpRollbackProcess.Mode mode = ICSharpRollbackProcess.Mode.Normal;
            IReadOnlyCollection<int> rolledBack = new List<int>();
            for (int count = 1; !emit.Success && count < MaxAttempt; count++)
            {
                mode = NextMode(count, mode);
                IEnumerable<int>? ids = rollback.RollbackMutationsInError(content, emit.Diagnostics, mode, false);
                if (ids == null)
                {
                    // Nothing left to roll back in a file with errors: the errors are not caused by mutants.
                    throw new UnattributableCompileErrorsException(Describe(Errors(emit)));
                }

                // The returned ids are cumulative, so they replace the previous ones.
                rolledBack = ids.Distinct().ToList();
                emit = content.Compilation.Emit(Stream.Null);
            }

            if (!emit.Success)
            {
                throw new UnattributableCompileErrorsException(Describe(Errors(emit)));
            }

            return rolledBack;
        }

        private static ICSharpRollbackProcess.Mode NextMode(int count, ICSharpRollbackProcess.Mode current)
        {
            if (count == MaxAttempt - 1)
            {
                return ICSharpRollbackProcess.Mode.LastChance;
            }

            if (count >= MaxAttempt - 3)
            {
                return ICSharpRollbackProcess.Mode.Aggressive;
            }

            return current;
        }

        private static List<Diagnostic> Errors(EmitResult emit)
        {
            return emit.Diagnostics.Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).ToList();
        }

        private static string Describe(IReadOnlyCollection<Diagnostic> errors)
        {
            return "The mutated code does not compile and no mutant explains these errors:\n" +
                string.Join("\n", errors.Take(ReportedErrorCount).Select(error => error.ToString()));
        }
    }
}
