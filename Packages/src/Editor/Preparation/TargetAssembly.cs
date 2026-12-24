using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Compilation;
using UnityEditor.PackageManager;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;

namespace UniMutation.Editor.Preparation
{
    /// <summary>
    /// The assembly to mutate, with everything the worker needs to compile it the way Unity does.
    /// </summary>
    internal sealed class TargetAssembly
    {
        // Unity leaves the language version empty when the asmdef does not set one; 9.0 is what it then compiles with.
        private const string DefaultLanguageVersion = "9.0";

        private TargetAssembly(
            string assemblyName, string asmdefDirectory, IReadOnlyList<string> sourceFiles, IReadOnlyList<string> defines,
            IReadOnlyList<string> references, string languageVersion, bool allowUnsafeCode, IReadOnlyList<string> analyzers,
            IReadOnlyList<string> additionalFiles)
        {
            AssemblyName = assemblyName;
            AsmdefDirectory = asmdefDirectory;
            SourceFiles = sourceFiles;
            Defines = defines;
            References = references;
            LanguageVersion = languageVersion;
            AllowUnsafeCode = allowUnsafeCode;
            Analyzers = analyzers;
            AdditionalFiles = additionalFiles;
        }

        public string AssemblyName { get; }

        /// <summary>Absolute path of the folder holding the target's asmdef.</summary>
        public string AsmdefDirectory { get; }

        /// <summary>Absolute paths of the target's sources.</summary>
        public IReadOnlyList<string> SourceFiles { get; }

        public IReadOnlyList<string> Defines { get; }

        /// <summary>Absolute paths of the assemblies the target is compiled against.</summary>
        public IReadOnlyList<string> References { get; }

        public string LanguageVersion { get; }

        public bool AllowUnsafeCode { get; }

        /// <summary>
        /// Absolute paths of the DLLs that Unity hands to the compiler as analyzers, the source generators among them.
        /// </summary>
        public IReadOnlyList<string> Analyzers { get; }

        /// <summary>Absolute paths of the files that the analyzers can read.</summary>
        public IReadOnlyList<string> AdditionalFiles { get; }

        /// <summary>
        /// Finds <paramref name="assemblyName"/> among the Editor's assemblies and checks that it can be mutated and
        /// that every test assembly exists.
        /// </summary>
        /// <exception cref="PrepareFailedException">The target is missing, has no asmdef or sits in a read-only package,
        /// or a test assembly is missing.</exception>
        public static TargetAssembly Resolve(string assemblyName, IReadOnlyList<string> testAssemblies, string projectRoot)
        {
            Assembly[] assemblies = CompilationPipeline.GetAssemblies(AssembliesType.Editor);
            Assembly[] matches = assemblies.Where(assembly => assembly.name == assemblyName).ToArray();
            if (matches.Length != 1)
            {
                throw new PrepareFailedException("target assembly not found: " + assemblyName);
            }

            string asmdefPath = CompilationPipeline.GetAssemblyDefinitionFilePathFromAssemblyName(assemblyName);
            if (string.IsNullOrEmpty(asmdefPath))
            {
                // Assembly-CSharp and other assemblies without an asmdef have no folder to put the mutant switch in.
                throw new PrepareFailedException("target assembly has no asmdef: " + assemblyName);
            }

            PackageInfo package = PackageInfo.FindForAssetPath(asmdefPath);
            if (package != null && package.source != PackageSource.Embedded && package.source != PackageSource.Local)
            {
                // Registry and git packages live in a cache that Unity restores, so mutants written there would not stay.
                throw new PrepareFailedException("target is in a read-only package: " + assemblyName + " (" + package.name + ")");
            }

            string missingTests = string.Join(", ", testAssemblies.Where(name => assemblies.All(assembly => assembly.name != name)));
            if (missingTests.Length > 0)
            {
                throw new PrepareFailedException("test assembly not found: " + missingTests);
            }

            Assembly target = matches[0];
            // Both lists are needed: compiledAssemblyReferences has the precompiled DLLs, allReferences the other
            // assemblies'; together they compile the target without errors outside Unity.
            List<string> references = target.compiledAssemblyReferences
                .Concat(target.allReferences)
                .Where(File.Exists)
                .Select(Path.GetFullPath)
                .Distinct()
                .ToList();
            // Unity also compiles with the symbols of the assembly's response file (csc.rsp) and of the additional
            // compiler arguments, but leaves them out of the assembly's defines. The mutated files hold only the code
            // these symbols keep, so a missing one would put other code in front of the tests. Unity splits the response
            // file's "-define:A;B;" without trimming, and the empty symbol it leaves would stop the worker's compile.
            List<string> defines = target.defines
                .Concat(CompilationPipeline.GetResponseFileDefinesFromAssemblyName(assemblyName) ?? new string[0])
                .Concat(CompilerArgumentDefines.Parse(target.compilerOptions.AdditionalCompilerArguments ?? new string[0]))
                .Select(define => define.Trim())
                .Where(define => define.Length > 0)
                .Distinct()
                .ToList();
            string asmdefDirectory = Path.GetDirectoryName(Path.GetFullPath(Path.Combine(projectRoot, asmdefPath)));
            // The compiler options leave out the response file, which projects use to raise the language version.
            ResponseFileOptions responseFile = ResponseFileOptions.Read(projectRoot, asmdefDirectory);
            string languageVersion = responseFile.LanguageVersion.Length > 0
                ? responseFile.LanguageVersion
                : target.compilerOptions.LanguageVersion;
            return new TargetAssembly(
                assemblyName,
                asmdefDirectory,
                target.sourceFiles.Select(file => Path.GetFullPath(Path.Combine(projectRoot, file))).ToList(),
                defines,
                references,
                string.IsNullOrEmpty(languageVersion) ? DefaultLanguageVersion : languageVersion,
                target.compilerOptions.AllowUnsafeCode || responseFile.AllowUnsafeCode,
                PhysicalPaths(projectRoot, target.compilerOptions.RoslynAnalyzerDllPaths).Concat(responseFile.Analyzers).Distinct().ToList(),
                PhysicalPaths(projectRoot, target.compilerOptions.RoslynAdditionalFilePaths).Concat(responseFile.AdditionalFiles).Distinct().ToList());
        }

        // A package's files have paths under Packages/, which is not where a package from a registry or git is.
        private static IEnumerable<string> PhysicalPaths(string projectRoot, string[] paths)
        {
            return (paths ?? new string[0]).Select(path => Path.GetFullPath(Path.Combine(projectRoot, FileUtil.GetPhysicalPath(path))));
        }
    }
}
