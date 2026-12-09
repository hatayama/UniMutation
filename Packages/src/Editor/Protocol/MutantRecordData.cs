using System;

namespace UniMutation.Editor.Protocol
{
    /// <summary>
    /// One mutant as the worker lists it: where it is, what it changes and whether it can run. The field names are the
    /// worker's protocol names.
    /// </summary>
    [Serializable]
    internal sealed class MutantRecordData
    {
        public int id;

        /// <summary>Absolute path of the source file.</summary>
        public string filePath = "";

        /// <summary>Path of the source file from the project root, with '/'.</summary>
        public string relativePath = "";

        public string mutatorName = "";

        public string description = "";

        public string originalText = "";

        public string replacement = "";

        /// <summary>1-based line and column of the mutated text in the original file; the end is exclusive.</summary>
        public int startLine;

        public int startColumn;

        public int endLine;

        public int endColumn;

        /// <summary>"Pending" for a mutant to run, or the reason it does not run ("CompileError", "Ignored").</summary>
        public string status = "";

        public string statusReason = "";

        /// <summary>
        /// What kind of code the mutant changes: "Precondition" for the condition of an assert or of an if that only throws,
        /// "WholeBody" for the emptied body of a method, and "Other". The report lists apart the tests that failed only with
        /// the first two, since those break every caller.
        /// </summary>
        public string kind = "";
    }
}
