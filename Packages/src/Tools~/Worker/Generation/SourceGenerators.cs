using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using RoslynText = Microsoft.CodeAnalysis.Text.SourceText;

namespace UniMutation.Worker.Generation
{
    /// <summary>
    /// The source generators that Unity runs while it compiles a target. The target's sources may use the code they make, so
    /// they do not compile without it.
    /// </summary>
    internal sealed class SourceGenerators
    {
        // The compiler reports a generator that stopped with an exception only as a warning with one of these ids.
        private static readonly string[] FailureIds = { "CS8784", "CS8785" };

        private readonly ImmutableArray<ISourceGenerator> generators;
        private readonly ImmutableArray<AdditionalText> additionalTexts;
        private readonly CSharpParseOptions parseOptions;
        private readonly IReadOnlyList<string> loadProblems;

        private SourceGenerators(
            ImmutableArray<ISourceGenerator> generators, ImmutableArray<AdditionalText> additionalTexts,
            CSharpParseOptions parseOptions, IReadOnlyList<string> loadProblems)
        {
            this.generators = generators;
            this.additionalTexts = additionalTexts;
            this.parseOptions = parseOptions;
            this.loadProblems = loadProblems;
        }

        /// <summary>
        /// Loads the generators among <paramref name="analyzers"/>. One that cannot be loaded is left out and told by the
        /// problems of every run, since the sources may well compile without it.
        /// </summary>
        /// <param name="analyzers">Absolute paths of the DLLs that Unity hands to the compiler as analyzers.</param>
        /// <param name="additionalFiles">Absolute paths of the files that the generators can read.</param>
        /// <param name="parseOptions">The options the target's sources are parsed with.</param>
        public static SourceGenerators Load(
            IReadOnlyList<string> analyzers, IReadOnlyList<string> additionalFiles, CSharpParseOptions parseOptions)
        {
            AnalyzerLoader loader = new AnalyzerLoader(analyzers);
            List<string> problems = new List<string>();
            List<ISourceGenerator> generators = new List<ISourceGenerator>();
            foreach (string path in analyzers.Distinct(StringComparer.Ordinal))
            {
                AnalyzerFileReference reference = new AnalyzerFileReference(path, loader);
                reference.AnalyzerLoadFailed += (sender, failure) =>
                {
                    // A library that an analyzer needs is in the list too, and it has none itself.
                    if (failure.ErrorCode != AnalyzerLoadFailureEventArgs.FailureErrorCode.NoAnalyzers)
                    {
                        problems.Add(Path.GetFileName(path) + ": " + failure.Message);
                    }
                };
                generators.AddRange(reference.GetGenerators(LanguageNames.CSharp));
            }

            return new SourceGenerators(
                generators.ToImmutableArray(),
                additionalFiles.Distinct(StringComparer.Ordinal).Select(path => (AdditionalText)new FileText(path)).ToImmutableArray(),
                parseOptions,
                problems);
        }

        /// <summary>
        /// Runs the generators on <paramref name="compilation"/>, which must hold no generated code yet.
        /// </summary>
        public SourceGeneratorRun Run(CSharpCompilation compilation)
        {
            if (generators.IsEmpty)
            {
                return new SourceGeneratorRun(compilation, loadProblems);
            }

            CSharpGeneratorDriver
                .Create(generators, additionalTexts, parseOptions)
                .RunGeneratorsAndUpdateCompilation(compilation, out Compilation updated, out ImmutableArray<Diagnostic> diagnostics);
            IEnumerable<string> failures = diagnostics
                .Where(diagnostic => FailureIds.Contains(diagnostic.Id))
                .Select(diagnostic => diagnostic.GetMessage());
            return new SourceGeneratorRun((CSharpCompilation)updated, loadProblems.Concat(failures).ToList());
        }

        private sealed class FileText : AdditionalText
        {
            public FileText(string path)
            {
                Path = path;
            }

            public override string Path { get; }

            public override RoslynText? GetText(CancellationToken cancellationToken = default)
            {
                return File.Exists(Path) ? RoslynText.From(File.ReadAllText(Path), Encoding.UTF8) : null;
            }
        }
    }
}
