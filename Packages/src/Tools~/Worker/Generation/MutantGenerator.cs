using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Stryker.Abstractions;
using Stryker.Core.Mutants;
using UniMutation.Worker.Changes;
using UniMutation.Worker.Protocol;

namespace UniMutation.Worker.Generation
{
    /// <summary>
    /// Entry point of mutant generation: from one assembly's sources to the mutants and the rewritten sources that
    /// compile with the switch, with guards in place. A request with a revision gets mutants only in the sources changed
    /// since it, and one with an expression to exclude gets none in the sources that match. It only reads files; writing them is the caller's job.
    /// </summary>
    internal static class MutantGenerator
    {
        private const int ReportedErrorCount = 20;

        /// <exception cref="InvalidRequestException">The request names missing files, has bad settings or a revision git cannot
        /// compare with, excludes sources with an expression that none matches, or a switch file is left over.</exception>
        /// <exception cref="ArgumentException">A mutator type is not supported.</exception>
        /// <exception cref="OriginalDoesNotCompileException">The sources do not compile before mutation.</exception>
        /// <exception cref="UnattributableCompileErrorsException">The mutated code has errors no mutant explains.</exception>
        /// <exception cref="InternalGenerationException">The generated text does not compile, which is a bug.</exception>
        public static GenerationResult Generate(PrepareRequest request)
        {
            LanguageVersion languageVersion = Validate(request);
            CsharpMutantOrchestrator orchestrator = StrykerEngine.CreateOrchestrator(request.MutatorTypes);
            CSharpParseOptions parseOptions = new CSharpParseOptions(
                languageVersion, DocumentationMode.Parse, SourceCodeKind.Regular, request.Defines);

            // Ordinal order makes the mutant ids the same on every run, whatever order the editor lists the files in.
            List<string> sourcePaths = request.SourceFiles.OrderBy(path => path, StringComparer.Ordinal).ToList();
            Dictionary<string, string> originalSha256 = new Dictionary<string, string>(StringComparer.Ordinal);
            Dictionary<string, string> originalText = new Dictionary<string, string>(StringComparer.Ordinal);
            List<SyntaxTree> trees = new List<SyntaxTree>();
            foreach (string path in sourcePaths)
            {
                byte[] bytes = File.ReadAllBytes(path);
                originalSha256[path] = ContentHash.Sha256Hex(bytes);
                originalText[path] = SourceText.Decode(bytes);
                trees.Add(CSharpSyntaxTree.ParseText(originalText[path], parseOptions, path, Encoding.UTF8));
            }

            string switchPath = Path.Combine(request.AsmdefDirectory, SwitchSource.FileName);
            if (File.Exists(switchPath))
            {
                throw new InvalidRequestException("The switch file of an earlier run is still there: " + switchPath);
            }

            SyntaxTree switchTree = CSharpSyntaxTree.ParseText(SwitchSource.Text, parseOptions, switchPath, Encoding.UTF8);
            CSharpCompilation original = CSharpCompilation.Create(
                request.AssemblyName,
                trees.Append(switchTree),
                request.References.Distinct(StringComparer.Ordinal).Select(path => MetadataReference.CreateFromFile(path)),
                new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, allowUnsafe: request.AllowUnsafeCode));
            List<Diagnostic> originalErrors = Errors(original.GetDiagnostics());
            if (originalErrors.Count > 0)
            {
                throw new OriginalDoesNotCompileException(Describe("The target sources do not compile:", originalErrors));
            }

            // The sources that are not mutated still take part in the compilation, because the others use them.
            IReadOnlyList<string> changed = request.Since.Length == 0
                ? Array.Empty<string>()
                : ChangedSources.Since(request.Since, request.AsmdefDirectory, sourcePaths);
            IReadOnlySet<string> mutated = (request.Since.Length == 0 ? sourcePaths : changed)
                .Except(Excluded(request, sourcePaths), StringComparer.Ordinal)
                .ToHashSet(StringComparer.Ordinal);
            CompilationContent content = new CompilationContent(original);
            foreach (SyntaxTree tree in trees.Where(tree => mutated.Contains(tree.FilePath)))
            {
                content.ReplaceSyntaxTree(tree, orchestrator.Mutate(tree, original.GetSemanticModel(tree)));
            }

            IReadOnlySet<int> rolledBack = RollbackLoop.Run(content).ToHashSet();
            List<MutantRecord> records = orchestrator.Mutants
                .OrderBy(mutant => mutant.Id)
                .Select(mutant => MutantRecords.ToRecord(mutant, rolledBack, request.ProjectRoot))
                .ToList();

            // Only mutants that are actually switched in the source get guards; the others never run.
            IReadOnlySet<int> pending = records
                .Where(record => record.Status == MutantRecords.Pending)
                .Select(record => record.Id)
                .ToHashSet();
            foreach (SyntaxTree tree in content.SyntaxTrees.Where(tree => tree.FilePath != switchPath).ToList())
            {
                content.ReplaceSyntaxTree(tree, TokenSeparator.SeparateMutations(GuardInjector.Inject(tree, pending)));
            }

            // Unity compiles the text, not the in-memory trees, so the check parses the text again. A tree whose text
            // reads back differently (tokens that merge, trivia the parser reads another way) is a bug: it either does
            // not compile or silently runs other code than the recorded mutants.
            Dictionary<string, string> newText = new Dictionary<string, string>(StringComparer.Ordinal);
            List<SyntaxTree> reparsed = new List<SyntaxTree>();
            foreach (SyntaxTree tree in content.SyntaxTrees.Where(tree => tree.FilePath != switchPath))
            {
                // A file with mutants is written with its conditional compilation resolved, since its copied code can
                // hold directives that no longer pair as text; a file without mutants stays as it is.
                string fullText = tree.GetRoot().ToFullString();
                newText[tree.FilePath] = fullText == originalText[tree.FilePath] ? fullText : DirectiveResolver.Write(tree.GetRoot());
                SyntaxTree readBack = CSharpSyntaxTree.ParseText(newText[tree.FilePath], parseOptions, tree.FilePath, Encoding.UTF8);
                if (!ReadBack.ReadsBackAs(tree.GetRoot(), readBack.GetRoot()))
                {
                    throw new InternalGenerationException("The generated text of '" + tree.FilePath + "' does not read back as the mutated code.");
                }

                reparsed.Add(readBack);
            }

            CSharpCompilation generated = original.RemoveAllSyntaxTrees().AddSyntaxTrees(reparsed.Append(switchTree));
            List<Diagnostic> generatedErrors = Errors(generated.Emit(Stream.Null).Diagnostics);
            if (generatedErrors.Count > 0)
            {
                throw new InternalGenerationException(Describe("The generated text does not compile:", generatedErrors));
            }

            List<ModifiedFile> modifiedFiles = sourcePaths
                .Where(path => newText[path] != originalText[path])
                .Select(path => new ModifiedFile(path, originalSha256[path], newText[path]))
                .ToList();
            return new GenerationResult(
                records,
                modifiedFiles,
                switchPath,
                SwitchSource.Text,
                changed.Select(path => ProjectPath.Relative(request.ProjectRoot, path)).ToList());
        }

        private static IReadOnlyList<string> Excluded(PrepareRequest request, IReadOnlyList<string> sourcePaths)
        {
            if (request.Exclude.Length == 0)
            {
                return Array.Empty<string>();
            }

            Regex expression = new Regex(request.Exclude, RegexOptions.CultureInvariant);
            List<string> excluded = sourcePaths.Where(path => expression.IsMatch(ProjectPath.Relative(request.ProjectRoot, path))).ToList();
            // Most likely a typo, and the files it was meant for would be mutated without a word.
            if (excluded.Count == 0)
            {
                throw new InvalidRequestException("--exclude " + request.Exclude + ": no source file of " + request.AssemblyName + " matches");
            }

            return excluded;
        }

        private static LanguageVersion Validate(PrepareRequest request)
        {
            if (request.AssemblyName.Length == 0)
            {
                throw new InvalidRequestException("The assembly name is empty.");
            }

            if (!Directory.Exists(request.ProjectRoot))
            {
                throw new InvalidRequestException("The project root does not exist: '" + request.ProjectRoot + "'.");
            }

            if (!Directory.Exists(request.AsmdefDirectory))
            {
                throw new InvalidRequestException("The asmdef folder does not exist: '" + request.AsmdefDirectory + "'.");
            }

            if (request.SourceFiles.Length == 0)
            {
                throw new InvalidRequestException("No source files to mutate.");
            }

            string? missing = request.SourceFiles.Concat(request.References).FirstOrDefault(path => !File.Exists(path));
            if (missing != null)
            {
                throw new InvalidRequestException("The file does not exist: '" + missing + "'.");
            }

            string? duplicate = request.SourceFiles
                .GroupBy(path => Path.GetFullPath(path), StringComparer.Ordinal)
                .FirstOrDefault(group => group.Count() > 1)?.Key;
            if (duplicate != null)
            {
                throw new InvalidRequestException("The source file is listed more than once: '" + duplicate + "'.");
            }

            if (!LanguageVersionFacts.TryParse(request.LanguageVersion, out LanguageVersion languageVersion))
            {
                throw new InvalidRequestException("Unknown C# language version: '" + request.LanguageVersion + "'.");
            }

            return languageVersion;
        }

        private static List<Diagnostic> Errors(IEnumerable<Diagnostic> diagnostics)
        {
            return diagnostics.Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).ToList();
        }

        private static string Describe(string heading, IReadOnlyCollection<Diagnostic> errors)
        {
            return heading + "\n" + string.Join("\n", errors.Take(ReportedErrorCount).Select(error => error.ToString()));
        }
    }
}
