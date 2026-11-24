using System;
using System.IO;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;

namespace UniMutation.Worker
{
    /// <summary>
    /// Entry point of the worker process. It runs on the .NET runtime of a Unity Editor and uses the Roslyn that the
    /// same Editor ships, whose folder is read from roslyn-dir.txt next to this assembly (written when it is built).
    /// </summary>
    internal static class Program
    {
        private const string RoslynDirectoryFile = "roslyn-dir.txt";

        private static int Main(string[] args)
        {
            string roslynDirectory = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, RoslynDirectoryFile)).Trim();
            // Registered before any Roslyn type is touched, because the Roslyn assemblies are not next to this one.
            AssemblyLoadContext.Default.Resolving += (context, name) =>
            {
                if (name.Name == null || !name.Name.StartsWith("Microsoft.CodeAnalysis", StringComparison.Ordinal))
                {
                    return null;
                }

                string path = Path.Combine(roslynDirectory, name.Name + ".dll");
                return File.Exists(path) ? context.LoadFromAssemblyPath(path) : null;
            };
            return Run(args);
        }

        // Kept out of Main so the JIT does not load Roslyn before the Resolving hook exists.
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static int Run(string[] args)
        {
            return WorkerCommands.Execute(args, Console.Out, Console.Error);
        }
    }
}
