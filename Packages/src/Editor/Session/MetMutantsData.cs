using System;

namespace UniMutation.Editor.Session
{
    /// <summary>
    /// The mutants that a test does not have to meet again in a search for useless tests.
    /// </summary>
    [Serializable]
    internal sealed class MetMutantsData
    {
        /// <summary>Position in <see cref="SessionState.tests"/>; the name would make the saved state many times as large.</summary>
        public int test;

        public int[] mutants = Array.Empty<int>();
    }
}
