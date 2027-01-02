using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Stryker.Abstractions;
using Stryker.Configuration;
using Stryker.Core.Mutants;
using UniMutation.Worker.Changes;
using UniMutation.Worker.Protocol;

namespace UniMutation.Worker.Generation
{
    /// <summary>
    /// Entry point of mutant generation: from the sources of the target assemblies to the mutants and the rewritten sources
    /// that compile with the switches, with guards in place. A request with a revision gets mutants only in the sources
    /// changed since it, of which only those in the changed members are to run, and one with an expression to exclude gets none
    /// in the sources that match. With an expression for code, the mutants of the statements that match are not to run. One with an earlier report gets all the mutants of the files where that run missed some, but
    /// only the missed ones are to run. It only reads files; writing them is the caller's job.
    /// </summary>
    internal static class MutantGenerator
    {
        private const int ReportedErrorCount = 20;

        // More files than this, or folders of them, are too many to look through in a report.
        private const int NamedFiles = 20;

        /// <exception cref="InvalidRequestException">The request names missing files, has bad settings or a revision git cannot
        /// compare with, excludes sources or code with an expression that none matches, names a folder without a report, or a switch file
        /// is left over.</exception>
        /// <exception cref="ArgumentException">A mutator type is not supported.</exception>
        /// <exception cref="OriginalDoesNotCompileException">The sources do not compile before mutation.</exception>
        /// <exception cref="UnattributableCompileErrorsException">The mutated code has errors no mutant explains.</exception>
        /// <exception cref="InternalGenerationException">The generated text does not compile, which is a bug.</exception>
        public static GenerationResult Generate(PrepareRequest request)
        {
            Validate(request);
            IReadOnlySet<string> excluded = Excluded(request);
            ExcludedCode? excludedCode = request.ExcludeCode.Length == 0 ? null : new ExcludedCode(request.ExcludeCode);
            MissedMutants? missed = request.OnlyMissed.Length == 0 ? null : MissedMutants.Read(request.OnlyMissed);
            // One provider for all the targets: a run switches mutants by id, whatever assembly they are in.
            BasicIdProvider ids = new BasicIdProvider();
            List<GenerationResult> results = request.Targets
                .Select((target, index) => GenerateTarget(request, target, excluded, excludedCode, missed, new SwitchSource(index + 1), ids))
                .ToList();
            List<MutantRecord> mutants = results.SelectMany(result => result.Mutants).ToList();
            if (excludedCode != null && !mutants.Any(mutant => mutant.StatusReason == ExcludedCode.Reason))
            {
                RequireMatch(request, excludedCode);
            }

            return new GenerationResult(
                mutants,
                results.SelectMany(result => result.ModifiedFiles).ToList(),
                results.SelectMany(result => result.Switches).ToList(),
                request.Since.Length == 0 ? new ChangesRecord() : Changes(request, results.SelectMany(result => result.Changes.Files)),
                missed == null ? new MissedRecord() : missed.Account(mutants));
        }

        private static ChangesRecord Changes(PrepareRequest request, IEnumerable<ChangedFileRecord> files)
        {
            List<string> known = request.Targets.SelectMany(target => target.SourceFiles).Concat(request.TestFiles).ToList();
            string[] outside = ChangedSources.OutsideTargets(request.Since, request.Targets.Select(target => target.AsmdefDirectory).ToList(), known)
                .Select(path => ProjectPath.Relative(request.ProjectRoot, path))
                .ToArray();
            return new ChangesRecord
            {
                Files = files.ToArray(),
                OutsideTargets = outside,
                OutsideFolders = outside.Length > NamedFiles ? FolderCounts.Of(outside, NamedFiles) : Array.Empty<FolderRecord>(),
            };
        }

        // The other targets take part as the assemblies they were compiled to. Mutating one changes no declaration, so this
        // one also compiles against its mutated code.
        private static GenerationResult GenerateTarget(
            PrepareRequest request, PrepareTarget target, IReadOnlySet<string> excluded, ExcludedCode? excludedCode, MissedMutants? missed,
            SwitchSource switchSource, IProvideId ids)
        {
            CsharpMutantOrchestrator orchestrator = StrykerEngine.CreateOrchestrator(request.MutatorTypes, switchSource, ids);
            CSharpParseOptions parseOptions = ParseOptions(target);

            // Ordinal order makes the mutant ids the same on every run, whatever order the editor lists the files in.
            List<string> sourcePaths = target.SourceFiles.OrderBy(path => path, StringComparer.Ordinal).ToList();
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

            string switchPath = Path.Combine(target.AsmdefDirectory, SwitchSource.FileName);
            if (File.Exists(switchPath))
            {
                throw new InvalidRequestException("The switch file of an earlier run is still there: " + switchPath);
            }

            SyntaxTree switchTree = CSharpSyntaxTree.ParseText(switchSource.Text, parseOptions, switchPath, Encoding.UTF8);
            CSharpCompilation withoutGenerated = CSharpCompilation.Create(
                target.AssemblyName,
                trees.Append(switchTree),
                target.References.Distinct(StringComparer.Ordinal).Select(path => MetadataReference.CreateFromFile(path)),
                new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, allowUnsafe: target.AllowUnsafeCode));
            SourceGenerators generators = SourceGenerators.Load(target.Analyzers, target.AdditionalFiles, parseOptions);
            SourceGeneratorRun originalRun = generators.Run(withoutGenerated);
            CSharpCompilation original = originalRun.Compilation;
            List<Diagnostic> originalErrors = Errors(original.GetDiagnostics());
            if (originalErrors.Count > 0)
            {
                throw new OriginalDoesNotCompileException(Describe(
                    "The sources of " + target.AssemblyName + " do not compile:", originalErrors, originalRun.Problems));
            }

            // The sources that are not mutated still take part in the compilation, because the others use them.
            IReadOnlyList<ChangedSource> changed = request.Since.Length == 0
                ? Array.Empty<ChangedSource>()
                : ChangedSources.Since(request.Since, target.AsmdefDirectory, sourcePaths);
            IReadOnlySet<string>? missedFiles = missed?.Files();
            IReadOnlySet<string> mutated = (request.Since.Length == 0 ? sourcePaths : changed.Select(source => source.Path))
                .Where(path => !excluded.Contains(path))
                .Where(path => missedFiles == null || missedFiles.Contains(ProjectPath.Relative(request.ProjectRoot, path)))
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
            if (missed != null)
            {
                MutantRecords.Ignore(records, missed.IdsAmong(records), MissedMutants.NotMissedReason);
            }

            if (request.Since.Length > 0)
            {
                ChangedMembers members = new ChangedMembers(changed, parseOptions);
                IReadOnlySet<int> inChanged = orchestrator.Mutants
                    .Where(mutant => members.Contains(mutant.Mutation.OriginalNode))
                    .Select(mutant => mutant.Id)
                    .ToHashSet();
                MutantRecords.Ignore(records, inChanged, MutantRecords.NotChangedReason);
            }

            if (excludedCode != null)
            {
                IReadOnlySet<int> kept = orchestrator.Mutants
                    .Where(mutant => !excludedCode.Holds(mutant.Mutation.OriginalNode))
                    .Select(mutant => mutant.Id)
                    .ToHashSet();
                MutantRecords.Ignore(records, kept, ExcludedCode.Reason);
            }

            ChangesRecord changes = new ChangesRecord
            {
                Files = changed
                    .Select(source => new ChangedFileRecord
                    {
                        RelativePath = ProjectPath.Relative(request.ProjectRoot, source.Path),
                        Lines = source.ChangedLines.ToArray(),
                    })
                    .ToArray(),
            };
            // Only mutants that are actually switched in the source get guards; the others never run.
            IReadOnlySet<int> pending = records
                .Where(record => record.Status == MutantRecords.Pending)
                .Select(record => record.Id)
                .ToHashSet();
            if (pending.Count == 0)
            {
                return new GenerationResult(
                    records, Array.Empty<ModifiedFile>(), Array.Empty<GeneratedSwitch>(), changes, new MissedRecord());
            }

            // Neither the switch nor the generated code holds mutants, and Unity makes the generated code again.
            IReadOnlySet<string> sources = sourcePaths.ToHashSet(StringComparer.Ordinal);
            foreach (SyntaxTree tree in content.SyntaxTrees.Where(tree => sources.Contains(tree.FilePath)).ToList())
            {
                content.ReplaceSyntaxTree(tree, TokenSeparator.SeparateMutations(GuardInjector.Inject(tree, pending, switchSource)));
            }

            // Unity compiles the text, not the in-memory trees, so the check parses the text again. A tree whose text
            // reads back differently (tokens that merge, trivia the parser reads another way) is a bug: it either does
            // not compile or silently runs other code than the recorded mutants.
            Dictionary<string, string> newText = new Dictionary<string, string>(StringComparer.Ordinal);
            List<SyntaxTree> reparsed = new List<SyntaxTree>();
            foreach (SyntaxTree tree in content.SyntaxTrees.Where(tree => sources.Contains(tree.FilePath)))
            {
                // A file with mutants is written with its conditional compilation resolved, since its copied code can
                // hold directives that no longer pair as text; a file without mutants stays as it is.
                string fullText = tree.GetRoot().ToFullString();
                newText[tree.FilePath] = fullText == originalText[tree.FilePath] ? fullText : DirectiveResolver.WriteWithoutWarnings(tree.GetRoot());
                SyntaxTree readBack = CSharpSyntaxTree.ParseText(newText[tree.FilePath], parseOptions, tree.FilePath, Encoding.UTF8);
                if (!ReadBack.ReadsBackAs(tree.GetRoot(), readBack.GetRoot()))
                {
                    throw new InternalGenerationException("The generated text of '" + tree.FilePath + "' does not read back as the mutated code.");
                }

                reparsed.Add(readBack);
            }

            // Unity runs the generators on the mutated sources, so the check does too.
            SourceGeneratorRun mutatedRun = generators.Run(
                withoutGenerated.RemoveAllSyntaxTrees().AddSyntaxTrees(reparsed.Append(switchTree)));
            List<Diagnostic> generatedErrors = Errors(mutatedRun.Compilation.Emit(Stream.Null).Diagnostics);
            if (generatedErrors.Count > 0)
            {
                throw new InternalGenerationException(Describe("The generated text does not compile:", generatedErrors, mutatedRun.Problems));
            }

            List<ModifiedFile> modifiedFiles = sourcePaths
                .Where(path => newText[path] != originalText[path])
                .Select(path => new ModifiedFile(path, originalSha256[path], newText[path]))
                .ToList();
            return new GenerationResult(
                records,
                modifiedFiles,
                new[] { new GeneratedSwitch(target.AssemblyName, switchSource.TypeName, switchPath, switchSource.Text) },
                changes,
                new MissedRecord());
        }

        private static CSharpParseOptions ParseOptions(PrepareTarget target)
        {
            return new CSharpParseOptions(ValidateTarget(target), DocumentationMode.Parse, SourceCodeKind.Regular, target.Defines);
        }

        // Most likely a typo, and the code it was meant for would be mutated without a word. Code that matches but has no mutant to
        // run, such as when nothing in it changed since the revision, is no reason to stop.
        private static void RequireMatch(PrepareRequest request, ExcludedCode excludedCode)
        {
            bool matches = request.Targets.Any(target => target.SourceFiles.Any(path => excludedCode.MatchesAnyIn(
                CSharpSyntaxTree.ParseText(SourceText.Decode(File.ReadAllBytes(path)), ParseOptions(target)).GetRoot())));
            if (!matches)
            {
                throw new InvalidRequestException("--exclude-code " + request.ExcludeCode + ": no code of " + Names(request) + " matches");
            }
        }

        private static string Names(PrepareRequest request)
        {
            return string.Join(", ", request.Targets.Select(target => target.AssemblyName));
        }

        private static IReadOnlySet<string> Excluded(PrepareRequest request)
        {
            if (request.Exclude.Length == 0)
            {
                return new HashSet<string>();
            }

            Regex expression = new Regex(request.Exclude, RegexOptions.CultureInvariant);
            HashSet<string> excluded = request.Targets
                .SelectMany(target => target.SourceFiles)
                .Where(path => expression.IsMatch(ProjectPath.Relative(request.ProjectRoot, path)))
                .ToHashSet(StringComparer.Ordinal);
            // Most likely a typo, and the files it was meant for would be mutated without a word.
            if (excluded.Count == 0)
            {
                throw new InvalidRequestException("--exclude " + request.Exclude + ": no source file of " + Names(request) + " matches");
            }

            return excluded;
        }

        private static void Validate(PrepareRequest request)
        {
            if (!Directory.Exists(request.ProjectRoot))
            {
                throw new InvalidRequestException("The project root does not exist: '" + request.ProjectRoot + "'.");
            }

            if (request.Targets.Length == 0)
            {
                throw new InvalidRequestException("No target to mutate.");
            }

            // Its files would be mutated twice, and the second time would overwrite the first.
            string? duplicate = request.Targets
                .GroupBy(target => target.AssemblyName, StringComparer.Ordinal)
                .FirstOrDefault(group => group.Count() > 1)?.Key;
            if (duplicate != null)
            {
                throw new InvalidRequestException("The target is listed more than once: '" + duplicate + "'.");
            }
        }

        private static LanguageVersion ValidateTarget(PrepareTarget target)
        {
            if (target.AssemblyName.Length == 0)
            {
                throw new InvalidRequestException("The assembly name is empty.");
            }

            if (!Directory.Exists(target.AsmdefDirectory))
            {
                throw new InvalidRequestException("The asmdef folder does not exist: '" + target.AsmdefDirectory + "'.");
            }

            if (target.SourceFiles.Length == 0)
            {
                throw new InvalidRequestException("No source files to mutate in " + target.AssemblyName + ".");
            }

            string? missing = target.SourceFiles.Concat(target.References).FirstOrDefault(path => !File.Exists(path));
            if (missing != null)
            {
                throw new InvalidRequestException("The file does not exist: '" + missing + "'.");
            }

            string? duplicate = target.SourceFiles
                .GroupBy(path => Path.GetFullPath(path), StringComparer.Ordinal)
                .FirstOrDefault(group => group.Count() > 1)?.Key;
            if (duplicate != null)
            {
                throw new InvalidRequestException("The source file is listed more than once: '" + duplicate + "'.");
            }

            if (!LanguageVersionFacts.TryParse(target.LanguageVersion, out LanguageVersion languageVersion))
            {
                throw new InvalidRequestException("Unknown C# language version: '" + target.LanguageVersion + "'.");
            }

            return languageVersion;
        }

        private static List<Diagnostic> Errors(IEnumerable<Diagnostic> diagnostics)
        {
            return diagnostics.Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).ToList();
        }

        private static string Describe(string heading, IReadOnlyCollection<Diagnostic> errors, IReadOnlyCollection<string> generatorProblems)
        {
            string description = heading + "\n" + string.Join("\n", errors.Take(ReportedErrorCount).Select(error => error.ToString()));
            return generatorProblems.Count == 0
                ? description
                : description + "\nCode may be missing because of these source generators:\n" + string.Join("\n", generatorProblems);
        }
    }
}
