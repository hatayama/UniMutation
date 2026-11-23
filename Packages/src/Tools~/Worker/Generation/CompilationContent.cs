using System.Collections.Generic;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Stryker.Core.Compiling;

namespace UniMutation.Worker.Generation
{
    /// <summary>
    /// The compilation the mutated trees live in, which Stryker's rollback edits tree by tree.
    /// </summary>
    internal sealed class CompilationContent : ICompilationContent
    {
        public CompilationContent(CSharpCompilation compilation)
        {
            Compilation = compilation;
        }

        public CSharpCompilation Compilation { get; private set; }

        public IEnumerable<SyntaxTree> SyntaxTrees => Compilation.SyntaxTrees;

        public void ReplaceSyntaxTree(SyntaxTree original, SyntaxTree updated)
        {
            Compilation = Compilation.ReplaceSyntaxTree(original, updated);
        }
    }
}
