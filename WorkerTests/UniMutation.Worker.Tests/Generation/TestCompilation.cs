using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Emit;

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
            return Compile(sources).GetDiagnostics().Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).ToList();
        }

        /// <summary>
        /// Compiles the given sources as C# 9 and loads them. Each call loads an assembly with static fields of its own.
        /// </summary>
        public static Assembly Load(params string[] sources)
        {
            using MemoryStream stream = new MemoryStream();
            EmitResult result = Compile(sources).Emit(stream);
            if (!result.Success)
            {
                throw new InvalidOperationException(string.Join("\n", result.Diagnostics));
            }

            return Assembly.Load(stream.ToArray());
        }

        private static CSharpCompilation Compile(string[] sources)
        {
            CSharpParseOptions parseOptions = new CSharpParseOptions(LanguageVersion.CSharp9);
            return CSharpCompilation.Create(
                "TestAssembly",
                sources.Select(source => CSharpSyntaxTree.ParseText(source, parseOptions)),
                ReferencePaths().Select(path => MetadataReference.CreateFromFile(path)),
                new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        }
    }
}
