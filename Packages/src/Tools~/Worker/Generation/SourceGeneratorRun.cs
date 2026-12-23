using System.Collections.Generic;
using Microsoft.CodeAnalysis.CSharp;

namespace UniMutation.Worker.Generation
{
    /// <summary>
    /// What the source generators of a target made of one state of its sources.
    /// </summary>
    internal sealed class SourceGeneratorRun
    {
        public SourceGeneratorRun(CSharpCompilation compilation, IReadOnlyList<string> problems)
        {
            Compilation = compilation;
            Problems = problems;
        }

        /// <summary>The compilation with the generated code added.</summary>
        public CSharpCompilation Compilation { get; }

        /// <summary>Why generators could not be loaded or stopped; the code they make is missing.</summary>
        public IReadOnlyList<string> Problems { get; }
    }
}
