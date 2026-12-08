using System;

namespace UniMutation.Editor.Session
{
    /// <summary>
    /// The tests that a mutant has already run with, while it waits in the plan to run with others.
    /// </summary>
    [Serializable]
    internal sealed class MetTestsData
    {
        public int mutantId;

        /// <summary>Positions in <see cref="SessionState.tests"/>; the names would make the saved state many times as large.</summary>
        public int[] tests = Array.Empty<int>();
    }
}
