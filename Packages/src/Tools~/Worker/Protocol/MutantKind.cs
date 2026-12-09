namespace UniMutation.Worker.Protocol
{
    /// <summary>
    /// What kind of code a mutant changes. The mutants of a precondition or of a whole body break every caller of the code,
    /// so a test that failed only with them may check nothing of its own.
    /// </summary>
    internal static class MutantKind
    {
        /// <summary>The condition of an assert statement, or of an if that only throws.</summary>
        public const string Precondition = "Precondition";

        /// <summary>A block that is the whole body of a method, constructor, accessor or local function, emptied.</summary>
        public const string WholeBody = "WholeBody";

        /// <summary>Any other code.</summary>
        public const string Other = "Other";
    }
}
