using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Loader;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace UniMutation.Worker.Generation
{
    /// <summary>
    /// Loads the analyzers of a project as the compiler does: those of one folder together and apart from those of other
    /// folders, so that two packages can bring different versions of one library.
    /// </summary>
    internal sealed class AnalyzerLoader : IAnalyzerAssemblyLoader
    {
        private readonly IReadOnlyList<string> paths;
        private readonly Dictionary<string, FolderContext> contexts = new Dictionary<string, FolderContext>(StringComparer.Ordinal);

        /// <param name="paths">Absolute paths of all the DLLs that the analyzers can use, the analyzers themselves included.</param>
        public AnalyzerLoader(IReadOnlyList<string> paths)
        {
            this.paths = paths;
        }

        // Every path is known from the start.
        public void AddDependencyLocation(string fullPath)
        {
        }

        public Assembly LoadFromPath(string fullPath)
        {
            string folder = Path.GetDirectoryName(fullPath) ?? "";
            if (!contexts.TryGetValue(folder, out FolderContext? context))
            {
                // The folder's own libraries come first; one that only another folder has is still found.
                context = new FolderContext(paths.OrderBy(path => Path.GetDirectoryName(path) == folder ? 0 : 1).ToList());
                contexts.Add(folder, context);
            }

            return context.LoadFromAssemblyPath(fullPath);
        }

        private sealed class FolderContext : AssemblyLoadContext
        {
            // An analyzer has to see the very types that this process passes to it, whatever version it was built with.
            private static readonly Assembly[] Compiler = { typeof(ISourceGenerator).Assembly, typeof(CSharpCompilation).Assembly };

            private readonly IReadOnlyList<string> paths;

            public FolderContext(IReadOnlyList<string> paths)
            {
                this.paths = paths;
            }

            protected override Assembly? Load(AssemblyName assemblyName)
            {
                Assembly? compiler = Compiler.FirstOrDefault(assembly => assembly.GetName().Name == assemblyName.Name);
                if (compiler != null)
                {
                    return compiler;
                }

                string? path = paths.FirstOrDefault(candidate => Path.GetFileNameWithoutExtension(candidate) == assemblyName.Name);
                // Without a match the runtime goes on to its own assemblies.
                return path != null && File.Exists(path) ? LoadFromAssemblyPath(path) : null;
            }
        }
    }
}
