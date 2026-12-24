using System;

namespace UniMutation.Worker.Protocol
{
    /// <summary>
    /// One assembly to mutate: its sources with the settings Unity compiles them with.
    /// </summary>
    internal sealed class PrepareTarget
    {
        /// <summary>Assembly name of the target asmdef.</summary>
        public string AssemblyName { get; set; } = "";

        /// <summary>Absolute path of the folder holding the target asmdef; the switch file is created here.</summary>
        public string AsmdefDirectory { get; set; } = "";

        /// <summary>Absolute paths of the target sources.</summary>
        public string[] SourceFiles { get; set; } = Array.Empty<string>();

        public string[] Defines { get; set; } = Array.Empty<string>();

        /// <summary>Absolute paths of the referenced DLLs.</summary>
        public string[] References { get; set; } = Array.Empty<string>();

        /// <summary>C# language version, for example "9.0".</summary>
        public string LanguageVersion { get; set; } = "";

        public bool AllowUnsafeCode { get; set; }

        /// <summary>
        /// Absolute paths of the DLLs that Unity hands to the compiler as analyzers: source generators, analyzers that only
        /// report, and the libraries they need.
        /// </summary>
        public string[] Analyzers { get; set; } = Array.Empty<string>();

        /// <summary>Absolute paths of the files that the analyzers can read.</summary>
        public string[] AdditionalFiles { get; set; } = Array.Empty<string>();
    }
}
