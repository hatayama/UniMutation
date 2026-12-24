using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Shouldly;
using UniMutation.Worker.Generation;
using UniMutation.Worker.Protocol;

namespace UniMutation.Worker.Tests.Generation
{
    /// <summary>
    /// Targets whose sources use code that a source generator of the project makes.
    /// </summary>
    [TestClass]
    public class MutantGeneratorSourceGeneratorsTests
    {
        // Makes Gen.Made, and a class for each additional file, named after the file and holding the number in it.
        private const string GeneratorSource = @"
using System.IO;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

[Generator]
public sealed class TestGenerator : ISourceGenerator
{
    public void Initialize(GeneratorInitializationContext context) { }

    public void Execute(GeneratorExecutionContext context)
    {
        Add(context, ""Made"", Number());
        foreach (AdditionalText file in context.AdditionalFiles)
        {
            Add(context, Path.GetFileNameWithoutExtension(file.Path), file.GetText().ToString().Trim());
        }
    }

    private static string Number() { return NUMBER; }

    private static void Add(GeneratorExecutionContext context, string name, string number)
    {
        context.AddSource(name + "".g.cs"", SourceText.From(
            ""namespace Gen { public static class "" + name + "" { public static int Value(int a) { return a + "" + number + ""; } } }"", Encoding.UTF8));
    }
}";

        private string projectRoot = "";
        private string targetDirectory = "";
        private string analyzerDirectory = "";

        [TestInitialize]
        public void SetUp()
        {
            projectRoot = Path.Combine(Path.GetTempPath(), "unimutation-tests-" + Guid.NewGuid().ToString("N"));
            targetDirectory = Path.Combine(projectRoot, "Assets", "Target");
            analyzerDirectory = projectRoot + "-analyzers";
            Directory.CreateDirectory(targetDirectory);
            Directory.CreateDirectory(analyzerDirectory);
        }

        [TestCleanup]
        public void TearDown()
        {
            Directory.Delete(projectRoot, true);
            // Windows keeps the DLLs that this process loaded from being deleted; the system clears its temporary folder.
            if (!OperatingSystem.IsWindows())
            {
                Directory.Delete(analyzerDirectory, true);
            }
        }

        /// <summary>
        /// A source that uses generated code compiles and is mutated. The generated code itself is neither mutated nor
        /// written, because Unity makes it again from the mutated sources.
        /// </summary>
        [TestMethod]
        public void Generate_SourceUsesGeneratedCode_MutatesOnlyTheSource()
        {
            string source = WriteSource("class A { int M(int a) { return Gen.Made.Value(a) * 2; } }");
            string generator = EmitGenerator("1", Array.Empty<string>());

            GenerationResult result = MutantGenerator.Generate(Request(source, new[] { generator }, Array.Empty<string>()));

            result.Mutants.Select(mutant => mutant.RelativePath).Distinct().ShouldBe(new[] { "Assets/Target/A.cs" });
            result.Mutants.ShouldAllBe(mutant => mutant.Status == "Pending");
            result.ModifiedFiles.Select(file => file.Path).ShouldBe(new[] { source });
        }

        /// <summary>
        /// A generator gets the additional files that Unity passes to the compiler.
        /// </summary>
        [TestMethod]
        public void Generate_GeneratorReadsAnAdditionalFile_GetsIt()
        {
            string source = WriteSource("class A { int M(int a) { return Gen.Limit.Value(a) * 2; } }");
            string additional = Path.Combine(projectRoot, "Limit.txt");
            File.WriteAllText(additional, "3\n");

            GenerationResult result = MutantGenerator.Generate(
                Request(source, new[] { EmitGenerator("1", Array.Empty<string>()) }, new[] { additional }));

            result.Mutants.ShouldNotBeEmpty();
        }

        /// <summary>
        /// A generator can use a library that Unity passes along with it as one more analyzer.
        /// </summary>
        [TestMethod]
        public void Generate_GeneratorNeedsALibraryOfTheList_LoadsIt()
        {
            string source = WriteSource("class A { int M(int a) { return Gen.Made.Value(a) * 2; } }");
            string library = Emit("GeneratorLibrary", "public static class Numbers { public static string One() { return \"1\"; } }", Array.Empty<string>());
            string generator = EmitGenerator("Numbers.One()", new[] { library });

            GenerationResult result = MutantGenerator.Generate(Request(source, new[] { generator, library }, Array.Empty<string>()));

            result.Mutants.ShouldNotBeEmpty();
        }

        /// <summary>
        /// When the sources do not compile, the message names the analyzers that could not be loaded, since the code that
        /// is missing may be theirs.
        /// </summary>
        [TestMethod]
        public void Generate_GeneratorCannotBeLoaded_TheMessageNamesIt()
        {
            string source = WriteSource("class A { int M(int a) { return Gen.Made.Value(a) * 2; } }");
            string broken = Path.Combine(analyzerDirectory, "Broken.dll");
            File.WriteAllText(broken, "not an assembly");

            OriginalDoesNotCompileException exception = Should.Throw<OriginalDoesNotCompileException>(
                () => MutantGenerator.Generate(Request(source, new[] { broken }, Array.Empty<string>())));

            exception.Message.ShouldContain("Broken.dll");
        }

        /// <summary>
        /// When the sources do not compile, the message tells that a generator stopped with an exception, which the compiler
        /// reports only as a warning.
        /// </summary>
        [TestMethod]
        public void Generate_GeneratorThrows_TheMessageTellsWhy()
        {
            string source = WriteSource("class A { int M(int a) { return Gen.Made.Value(a) * 2; } }");
            string generator = EmitGenerator("throw new System.InvalidOperationException(\"no number\")", Array.Empty<string>());

            OriginalDoesNotCompileException exception = Should.Throw<OriginalDoesNotCompileException>(
                () => MutantGenerator.Generate(Request(source, new[] { generator }, Array.Empty<string>())));

            exception.Message.ShouldContain("no number");
        }

        /// <summary>
        /// An analyzer that cannot be loaded does not matter when the sources compile without it.
        /// </summary>
        [TestMethod]
        public void Generate_UnloadableAnalyzerNobodyNeeds_IsLeftOut()
        {
            string source = WriteSource("class A { int M(int a) { return a * 2; } }");
            string broken = Path.Combine(analyzerDirectory, "Broken.dll");
            File.WriteAllText(broken, "not an assembly");

            MutantGenerator.Generate(Request(source, new[] { broken }, Array.Empty<string>())).Mutants.ShouldNotBeEmpty();
        }

        private string WriteSource(string text)
        {
            string path = Path.Combine(targetDirectory, "A.cs");
            File.WriteAllText(path, text);
            return path;
        }

        private string EmitGenerator(string number, string[] libraries)
        {
            // "return throw ..." is no expression, so a number that throws takes the place of the whole statement.
            string source = number.StartsWith("throw ", StringComparison.Ordinal)
                ? GeneratorSource.Replace("return NUMBER;", number + ";")
                : GeneratorSource.Replace("NUMBER", number.All(char.IsDigit) ? "\"" + number + "\"" : number);
            return Emit("TestGenerator", source, libraries);
        }

        // Every assembly gets a name of its own, because a process loads only one of each name.
        private string Emit(string name, string source, string[] libraries)
        {
            string assemblyName = name + Guid.NewGuid().ToString("N");
            string path = Path.Combine(analyzerDirectory, assemblyName + ".dll");
            IEnumerable<string> references = TestCompilation.ReferencePaths()
                .Append(typeof(ISourceGenerator).Assembly.Location)
                .Concat(libraries);
            CSharpCompilation compilation = CSharpCompilation.Create(
                assemblyName,
                new[] { CSharpSyntaxTree.ParseText(source) },
                references.Select(reference => MetadataReference.CreateFromFile(reference)),
                new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
            compilation.Emit(path).Diagnostics.Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).ShouldBeEmpty();
            return path;
        }

        private PrepareRequest Request(string source, string[] analyzers, string[] additionalFiles)
        {
            return new PrepareRequest
            {
                ProjectRoot = projectRoot,
                Targets = new[]
                {
                    new PrepareTarget
                    {
                        AssemblyName = "Target",
                        AsmdefDirectory = targetDirectory,
                        SourceFiles = new[] { source },
                        References = TestCompilation.ReferencePaths().ToArray(),
                        LanguageVersion = "9.0",
                        Analyzers = analyzers,
                        AdditionalFiles = additionalFiles,
                    },
                },
                MutatorTypes = new[] { "Arithmetic" },
                DryRun = true,
                SessionDirectory = Path.Combine(projectRoot, "Library", "UniMutation", "session"),
            };
        }
    }
}
