namespace UniMutation.Worker.Protocol
{
    /// <summary>
    /// One generated mutant: where it is in the original source, what it changes, and whether it will run.
    /// </summary>
    internal sealed class MutantRecord
    {
        /// <summary>Mutant id, from 0. The switch activates the mutant with this id.</summary>
        public int Id { get; set; }

        /// <summary>Absolute path of the source file.</summary>
        public string FilePath { get; set; } = "";

        /// <summary>Path relative to the project root, with '/' separators.</summary>
        public string RelativePath { get; set; } = "";

        /// <summary>Stryker mutator name, for example "Equality".</summary>
        public string MutatorName { get; set; } = "";

        /// <summary>Stryker's display name of the mutation.</summary>
        public string Description { get; set; } = "";

        public string OriginalText { get; set; } = "";

        public string Replacement { get; set; } = "";

        /// <summary>1-based line of the original expression's start.</summary>
        public int StartLine { get; set; }

        /// <summary>1-based column of the original expression's start.</summary>
        public int StartColumn { get; set; }

        /// <summary>1-based line of the original expression's end.</summary>
        public int EndLine { get; set; }

        /// <summary>1-based column just past the original expression's end.</summary>
        public int EndColumn { get; set; }

        /// <summary>"Pending", "CompileError" or "Ignored".</summary>
        public string Status { get; set; } = "";

        /// <summary>Why the mutant is not Pending; empty when it is.</summary>
        public string StatusReason { get; set; } = "";

        /// <summary>One of the values of <see cref="MutantKind"/>.</summary>
        public string Kind { get; set; } = "";
    }
}
