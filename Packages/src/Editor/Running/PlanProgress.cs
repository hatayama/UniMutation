using System.IO;
using UniMutation.Editor.Protocol;
using UniMutation.Editor.Session;

namespace UniMutation.Editor.Running
{
    /// <summary>
    /// Keeps in the saved state how far a run that takes the mutants one after another has come. <see cref="SearchProgress"/> does
    /// it for a search for useless tests.
    /// </summary>
    internal static class PlanProgress
    {
        /// <summary>
        /// Adds the result of the next mutant in the plan, and moves on to the one after it.
        /// </summary>
        /// <exception cref="InvalidDataException">The result is of another mutant.</exception>
        public static void Add(SessionState state, MutantResultData result)
        {
            RequireNext(state, result.id);
            state.results.Add(result);
            state.nextIndex += 1;
            state.recorded += 1;
        }

        /// <summary>
        /// Makes sure that <paramref name="mutantId"/> is the next one in the plan. Anything else means that the saved state is broken, and
        /// a result would be put on the wrong mutant.
        /// </summary>
        /// <exception cref="InvalidDataException">It is another one.</exception>
        public static void RequireNext(SessionState state, int mutantId)
        {
            if (state.nextIndex >= state.plan.Count || state.plan[state.nextIndex] != mutantId)
            {
                throw new InvalidDataException(
                    "The running mutant " + mutantId + " is not the next one in the plan (position " + state.nextIndex + ").");
            }
        }
    }
}
