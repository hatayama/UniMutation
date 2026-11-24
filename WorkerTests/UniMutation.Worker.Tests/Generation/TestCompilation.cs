using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace UniMutation.Worker.Tests.Generation
{
    /// <summary>
    /// Compiles test sources in memory against the assemblies of the running .NET, standing in for Unity's references.
    /// </summary>
    internal static class TestCompilation
    {
        public static IReadOnlyList<string> ReferencePaths()
        {
            string trusted = (string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!;
            return trusted.Split(Path.PathSeparator)
                .Where(path => Path.GetFileName(path).StartsWith("System.", StringComparison.Ordinal)
                    || Path.GetFileName(path) == "mscorlib.dll"
                    || Path.GetFileName(path) == "netstandard.dll")
                .OrderBy(path => path, StringComparer.Ordinal)
                .ToList();
        }

        /// <summary>
        /// Returns the compile errors of the given sources parsed as C# 9.
        /// </summary>
        public static IReadOnlyList<Diagnostic> Errors(params string[] sources)
        {
            CSharpParseOptions parseOptions = new CSharpParseOptions(LanguageVersion.CSharp9);
            CSharpCompilation compilation = CSharpCompilation.Create(
                "TestAssembly",
                sources.Select(source => CSharpSyntaxTree.ParseText(source, parseOptions)),
                ReferencePaths().Select(path => MetadataReference.CreateFromFile(path)),
                new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
            return compilation.GetDiagnostics().Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).ToList();
        }
    }
}
