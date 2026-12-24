using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor.Compilation;

namespace UniMutation.Editor.Preparation
{
    /// <summary>
    /// The options of the response file (csc.rsp) that Unity compiles an assembly with and that decide whether its sources
    /// compile outside Unity: the language version, unsafe code and source generators. Unity hands the file to the compiler
    /// after its own options, so these win over the asmdef's or add to them.
    /// </summary>
    internal sealed class ResponseFileOptions
    {
        private const string ResponseFileName = "csc.rsp";
        // Unity still reads the response file of Assets by the name it had before.
        private const string ObsoleteResponseFileName = "mcs.rsp";

        private ResponseFileOptions(
            string languageVersion, bool allowUnsafeCode, IReadOnlyList<string> analyzers, IReadOnlyList<string> additionalFiles)
        {
            LanguageVersion = languageVersion;
            AllowUnsafeCode = allowUnsafeCode;
            Analyzers = analyzers;
            AdditionalFiles = additionalFiles;
        }

        /// <summary>The language version the file sets, or "" when it sets none.</summary>
        public string LanguageVersion { get; }

        /// <summary>Whether the file allows unsafe code.</summary>
        public bool AllowUnsafeCode { get; }

        /// <summary>Absolute paths of the analyzers and source generators that the file adds.</summary>
        public IReadOnlyList<string> Analyzers { get; }

        /// <summary>Absolute paths of the files that the file lets the analyzers read.</summary>
        public IReadOnlyList<string> AdditionalFiles { get; }

        /// <summary>
        /// Reads the response file that Unity uses for the assembly whose asmdef is in <paramref name="asmdefDirectory"/>.
        /// </summary>
        /// <param name="projectRoot">Absolute path of the project.</param>
        /// <param name="asmdefDirectory">Absolute path of the folder holding the asmdef.</param>
        public static ResponseFileOptions Read(string projectRoot, string asmdefDirectory)
        {
            string path = FindPath(projectRoot, asmdefDirectory);
            if (path.Length == 0)
            {
                return new ResponseFileOptions("", false, Array.Empty<string>(), Array.Empty<string>());
            }

            // Unity's own parser, so that the file is split and quoted as Unity does. References are left out, so no
            // folders are needed to resolve them.
            ResponseFileData data = CompilationPipeline.ParseResponseFile(path, projectRoot, Array.Empty<string>());
            return new ResponseFileOptions(
                // The compiler takes the last language version it is given.
                Values(data.OtherArguments, "langversion").LastOrDefault() ?? "",
                data.Unsafe,
                Paths(projectRoot, Values(data.OtherArguments, "analyzer", "a")),
                Paths(projectRoot, Values(data.OtherArguments, "additionalfile")));
        }

        // Unity takes the csc.rsp beside the asmdef, and only without one the response file of Assets; it never merges them.
        private static string FindPath(string projectRoot, string asmdefDirectory)
        {
            string[] candidates =
            {
                Path.Combine(asmdefDirectory, ResponseFileName),
                Path.Combine(projectRoot, "Assets", ResponseFileName),
                Path.Combine(projectRoot, "Assets", ObsoleteResponseFileName),
            };
            foreach (string candidate in candidates)
            {
                if (File.Exists(candidate))
                {
                    return candidate;
                }
            }

            return "";
        }

        // Unity runs the compiler in the project folder. One option can name several files.
        private static IReadOnlyList<string> Paths(string projectRoot, IEnumerable<string> values)
        {
            return values
                .SelectMany(value => value.Split(';', ','))
                .Select(path => path.Trim().Trim('"'))
                .Where(path => path.Length > 0)
                .Select(path => Path.GetFullPath(Path.Combine(projectRoot, path)))
                .ToList();
        }

        // Unity's parser writes the options with /, and the compiler takes them with - too and in any case.
        private static IEnumerable<string> Values(IEnumerable<string> arguments, params string[] names)
        {
            foreach (string argument in arguments)
            {
                string option = argument.Trim();
                int colon = option.IndexOf(':');
                if (colon < 1 || (option[0] != '-' && option[0] != '/'))
                {
                    continue;
                }

                if (names.Contains(option.Substring(1, colon - 1), StringComparer.OrdinalIgnoreCase))
                {
                    yield return option.Substring(colon + 1).Trim('"');
                }
            }
        }
    }
}
