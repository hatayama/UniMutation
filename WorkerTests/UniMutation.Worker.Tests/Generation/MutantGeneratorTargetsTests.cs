using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Emit;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Shouldly;
using UniMutation.Worker.Generation;
using UniMutation.Worker.Protocol;

namespace UniMutation.Worker.Tests.Generation
{
    /// <summary>
    /// Requests with two targets: Core, and Game, which references Core and sees its internals.
    /// </summary>
    [TestClass]
    public sealed class MutantGeneratorTargetsTests
    {
        private const string CoreText = @"
[assembly: System.Runtime.CompilerServices.InternalsVisibleTo(""Game"")]
static class Core { internal static int Twice(int a) { return a * 2; } }";

        private const string GameText = "static class Game { public static int Next(int a) { return Core.Twice(a) + 1; } }";

        private string root = "";

        [TestInitialize]
        public void SetUp()
        {
            root = Path.Combine(Path.GetTempPath(), "unimutation-targets-" + Guid.NewGuid().ToString("N"));
        }

        [TestCleanup]
        public void TearDown()
        {
            Directory.Delete(root, true);
        }

        /// <summary>
        /// The mutants of all the targets share one sequence of ids, in the order of the targets, because a run switches them
        /// by id alone.
        /// </summary>
        [TestMethod]
        public void Generate_TwoTargets_NumbersTheMutantsOnce()
        {
            GenerationResult result = MutantGenerator.Generate(Request(CoreText, GameText));

            result.Mutants.Select(mutant => mutant.Id).ShouldBe(new[] { 0, 1 });
            result.Mutants.Select(mutant => mutant.RelativePath).ShouldBe(new[] { "Assets/Core/Core.cs", "Assets/Game/Game.cs" });
            result.Switches.Select(added => added.AssemblyName).ShouldBe(new[] { "Core", "Game" });
            result.Switches.Select(added => Path.GetDirectoryName(added.Path)).ShouldBe(new[] { Folder("Core"), Folder("Game") });
        }

        /// <summary>
        /// The mutated Game compiles against the mutated Core, as Unity compiles them. Game also sees Core's switch, and with
        /// switches of the same name the compiler would warn at every mutant.
        /// </summary>
        [TestMethod]
        public void Generate_TargetThatSeesTheInternalsOfAnother_CompilesWithoutWarnings()
        {
            GenerationResult result = MutantGenerator.Generate(Request(CoreText, GameText));

            MetadataReference core = Compile(result, "Core", TestCompilation.ReferencePaths().Select(path => MetadataReference.CreateFromFile(path)));
            Compile(result, "Game", TestCompilation.ReferencePaths().Select(path => MetadataReference.CreateFromFile(path)).Append(core));
        }

        /// <summary>
        /// A target without a mutant to run is left as it is, and the others are still mutated. Its property initializer would be
        /// rewritten together with mutants.
        /// </summary>
        [TestMethod]
        public void Generate_TargetWithoutMutants_IsLeftAlone()
        {
            GenerationResult result = MutantGenerator.Generate(Request(CoreText, "class Game { int Start { get; } = 1; }"));

            Path.GetFileName(result.ModifiedFiles.ShouldHaveSingleItem().Path).ShouldBe("Core.cs");
            result.Switches.ShouldHaveSingleItem().AssemblyName.ShouldBe("Core");
        }

        /// <summary>
        /// An expression to exclude has to match a source of any target, not of each.
        /// </summary>
        [TestMethod]
        public void Generate_ExcludeMatchesOneTarget_LeavesOnlyThatOut()
        {
            PrepareRequest request = Request(CoreText, GameText);
            request.Exclude = "/Core/";

            MutantGenerator.Generate(request).Mutants.ShouldHaveSingleItem().RelativePath.ShouldBe("Assets/Game/Game.cs");

            request.Exclude = "/Shop/";
            Should.Throw<InvalidRequestException>(() => MutantGenerator.Generate(request)).Message
                .ShouldBe("--exclude /Shop/: no source file of Core, Game matches");
        }

        /// <summary>
        /// A target listed twice is rejected, since its files would be mutated twice. So is a request without any.
        /// </summary>
        [TestMethod]
        public void Generate_RepeatedOrNoTarget_Throws()
        {
            PrepareRequest request = Request(CoreText, GameText);
            request.Targets = new[] { request.Targets[0], request.Targets[1], request.Targets[0] };
            Should.Throw<InvalidRequestException>(() => MutantGenerator.Generate(request)).Message.ShouldContain("'Core'");

            request.Targets = Array.Empty<PrepareTarget>();
            Should.Throw<InvalidRequestException>(() => MutantGenerator.Generate(request));
        }

        private static MetadataReference Compile(GenerationResult result, string assemblyName, IEnumerable<MetadataReference> references)
        {
            CSharpParseOptions options = new CSharpParseOptions(LanguageVersion.CSharp9);
            GeneratedSwitch added = result.Switches.Single(candidate => candidate.AssemblyName == assemblyName);
            string folder = Path.GetDirectoryName(added.Path)!;
            IEnumerable<string> texts = result.ModifiedFiles.Where(file => Path.GetDirectoryName(file.Path) == folder)
                .Select(file => file.NewText).Append(added.Text);
            CSharpCompilation compilation = CSharpCompilation.Create(
                assemblyName,
                texts.Select(text => CSharpSyntaxTree.ParseText(text, options)),
                references,
                // Unity turns CS0649 off too. The runner sets the field by reflection.
                new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary).WithSpecificDiagnosticOptions(
                    new Dictionary<string, ReportDiagnostic> { ["CS0649"] = ReportDiagnostic.Suppress }));
            using MemoryStream stream = new MemoryStream();
            EmitResult emitted = compilation.Emit(stream);
            emitted.Diagnostics.Where(diagnostic => diagnostic.Severity >= DiagnosticSeverity.Warning).ShouldBeEmpty();
            return MetadataReference.CreateFromImage(stream.ToArray());
        }

        private PrepareRequest Request(string coreText, string gameText)
        {
            string core = Write("Core", coreText);
            string game = Write("Game", gameText);
            string[] references = TestCompilation.ReferencePaths().ToArray();
            string coreAssembly = Path.Combine(root, "Core.dll");
            CSharpCompilation.Create(
                "Core",
                new[] { CSharpSyntaxTree.ParseText(coreText) },
                references.Select(path => MetadataReference.CreateFromFile(path)),
                new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary)).Emit(coreAssembly).Success.ShouldBeTrue();
            return new PrepareRequest
            {
                ProjectRoot = root,
                Targets = new[] { Target("Core", core, references), Target("Game", game, references.Append(coreAssembly).ToArray()) },
                MutatorTypes = new[] { "Arithmetic" },
                DryRun = true,
                SessionDirectory = Path.Combine(root, "Library", "UniMutation", "session"),
            };
        }

        private PrepareTarget Target(string name, string source, string[] references)
        {
            return new PrepareTarget
            {
                AssemblyName = name,
                AsmdefDirectory = Folder(name),
                SourceFiles = new[] { source },
                References = references,
                LanguageVersion = "9.0",
            };
        }

        private string Folder(string name)
        {
            return Path.Combine(root, "Assets", name);
        }

        private string Write(string name, string text)
        {
            Directory.CreateDirectory(Folder(name));
            string path = Path.Combine(Folder(name), name + ".cs");
            File.WriteAllText(path, text);
            return path;
        }
    }
}
