using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor.Compilation;

namespace UniMutation.Editor.Preparation
{
    /// <summary>
    /// The options of the response file (csc.rsp) that Unity compiles an assembly with and that decide whether its sources
    /// compile outside Unity: the language version and unsafe code. Unity hands the file to the compiler after its own
    /// options, so these win over the asmdef's.
    /// </summary>
    internal sealed class ResponseFileOptions
    {
        private const string ResponseFileName = "csc.rsp";
        // Unity still reads the response file of Assets by the name it had before.
        private const string ObsoleteResponseFileName = "mcs.rsp";
        private const string LanguageVersionOption = "langversion:";

        private ResponseFileOptions(string languageVersion, bool allowUnsafeCode)
        {
            LanguageVersion = languageVersion;
            AllowUnsafeCode = allowUnsafeCode;
        }

        /// <summary>The language version the file sets, or "" when it sets none.</summary>
        public string LanguageVersion { get; }

        /// <summary>Whether the file allows unsafe code.</summary>
        public bool AllowUnsafeCode { get; }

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
                return new ResponseFileOptions("", false);
            }

            // Unity's own parser, so that the file is split and quoted as Unity does. References are left out, so no
            // folders are needed to resolve them.
            ResponseFileData data = CompilationPipeline.ParseResponseFile(path, projectRoot, Array.Empty<string>());
            return new ResponseFileOptions(LastLanguageVersion(data.OtherArguments), data.Unsafe);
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

        // The compiler takes the last language version it is given. Unity's parser writes the options with /, and the
        // compiler takes them with - too and in any case.
        private static string LastLanguageVersion(IEnumerable<string> arguments)
        {
            string version = "";
            foreach (string argument in arguments)
            {
                string option = argument.Trim();
                if (option.Length <= LanguageVersionOption.Length || (option[0] != '-' && option[0] != '/'))
                {
                    continue;
                }

                if (string.Compare(option, 1, LanguageVersionOption, 0, LanguageVersionOption.Length, StringComparison.OrdinalIgnoreCase) == 0)
                {
                    version = option.Substring(1 + LanguageVersionOption.Length).Trim('"');
                }
            }

            return version;
        }
    }
}
