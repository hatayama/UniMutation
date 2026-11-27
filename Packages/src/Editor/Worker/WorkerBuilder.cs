using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace UniMutation.Editor.Worker
{
    /// <summary>
    /// Builds the worker from its sources with the Editor's own csc, once per set of sources, Unity version and
    /// compiler, and keeps the result in a cache folder.
    /// </summary>
    internal static class WorkerBuilder
    {
        /// <summary>The report viewer, relative to the worker's source folder; it is embedded in the worker.</summary>
        public const string ViewerFileName = "mutation-test-elements.js";

        /// <summary>The viewer's third-party notices, next to the viewer; they are embedded in the worker as well.</summary>
        public const string NoticesFileName = "THIRD-PARTY-NOTICES.txt";

        private const string ViewerResourceName = "UniMutation.Worker.Viewer.js";
        private const string NoticesResourceName = "UniMutation.Worker.ThirdPartyNotices.txt";
        private const string DllName = "UniMutation.Worker.dll";
        private const int CompileTimeoutSeconds = 300;

        /// <summary>
        /// Returns the absolute path of the worker built from <paramref name="sourceDirectory"/>, building it into
        /// <paramref name="cacheRoot"/> first unless that build is already there.
        /// </summary>
        /// <exception cref="WorkerBuildException">The viewer or its notices are missing, or csc failed; csc's output is in the message.</exception>
        /// <exception cref="WorkerTimeoutException">csc did not finish in time.</exception>
        public static string EnsureBuilt(WorkerLayout layout, string sourceDirectory, string cacheRoot, string unityVersion)
        {
            string outDirectory = Path.Combine(cacheRoot, CacheKey(sourceDirectory, unityVersion, layout.CompilerDirectory));
            string dll = Path.Combine(outDirectory, DllName);
            if (File.Exists(dll))
            {
                return dll;
            }

            // A build goes to its own folder and is moved into place only when complete, so a build that dies half
            // way is never taken for a cached one.
            string buildDirectory = outDirectory + ".tmp-" + Process.GetCurrentProcess().Id;
            if (Directory.Exists(buildDirectory))
            {
                Directory.Delete(buildDirectory, true);
            }

            Directory.CreateDirectory(buildDirectory);
            try
            {
                Compile(layout, sourceDirectory, buildDirectory);
                File.Copy(layout.RuntimeConfigPath, Path.Combine(buildDirectory, "UniMutation.Worker.runtimeconfig.json"));
                File.WriteAllText(Path.Combine(buildDirectory, "roslyn-dir.txt"), layout.CompilerDirectory);
                if (Directory.Exists(outDirectory))
                {
                    // Another Editor finished the same build first; its result is the same.
                    Directory.Delete(buildDirectory, true);
                    return dll;
                }

                Directory.Move(buildDirectory, outDirectory);
                return dll;
            }
            catch
            {
                if (Directory.Exists(buildDirectory))
                {
                    Directory.Delete(buildDirectory, true);
                }

                throw;
            }
        }

        /// <summary>
        /// The cache folder name for a build: the first 16 hex digits of a SHA-256 over the Unity version, the
        /// compiler folder and every source file, the viewer and its notices, each with its relative path.
        /// </summary>
        /// <exception cref="WorkerBuildException">The source folder has no report viewer or no notices for it.</exception>
        public static string CacheKey(string sourceDirectory, string unityVersion, string compilerDirectory)
        {
            RequiredFile(sourceDirectory, ViewerFileName);
            RequiredFile(sourceDirectory, NoticesFileName);
            using SHA256 sha = SHA256.Create();
            using MemoryStream input = new MemoryStream();
            Append(input, Encoding.UTF8.GetBytes(unityVersion + "\n" + compilerDirectory + "\n"));
            foreach (string relativePath in KeyFiles(sourceDirectory))
            {
                Append(input, Encoding.UTF8.GetBytes(relativePath + "\n"));
                Append(input, File.ReadAllBytes(Path.Combine(sourceDirectory, relativePath)));
            }

            byte[] hash = sha.ComputeHash(input.ToArray());
            return string.Concat(hash.Take(8).Select(value => value.ToString("x2")));
        }

        private static void Compile(WorkerLayout layout, string sourceDirectory, string buildDirectory)
        {
            List<string> lines = new List<string>
            {
                "-nologo", "-nostdlib+", "-target:exe", "-langversion:10", "-nullable:enable", "-optimize+",
                "-out:\"" + Path.Combine(buildDirectory, DllName) + "\"",
            };
            lines.AddRange(ManagedReferences(layout.SharedFrameworkDirectory).Select(path => "-r:\"" + path + "\""));
            lines.Add("-r:\"" + Path.Combine(layout.CompilerDirectory, "Microsoft.CodeAnalysis.dll") + "\"");
            lines.Add("-r:\"" + Path.Combine(layout.CompilerDirectory, "Microsoft.CodeAnalysis.CSharp.dll") + "\"");
            lines.Add("-resource:\"" + RequiredFile(sourceDirectory, ViewerFileName) + "\"," + ViewerResourceName);
            lines.Add("-resource:\"" + RequiredFile(sourceDirectory, NoticesFileName) + "\"," + NoticesResourceName);
            lines.AddRange(SourceFiles(sourceDirectory).Select(path => "\"" + Path.Combine(sourceDirectory, path) + "\""));
            string responseFile = Path.Combine(buildDirectory, "build.rsp");
            File.WriteAllLines(responseFile, lines);

            // -noconfig only takes effect on the command line; inside a response file csc ignores it (CS2023) and
            // would load its default references.
            WorkerProcessResult result = WorkerProcess.Run(
                layout.Host, new[] { layout.CscDll, "-noconfig", "@" + responseFile }, CompileTimeoutSeconds);
            if (result.ExitCode != 0)
            {
                throw new WorkerBuildException(
                    "csc exited with " + result.ExitCode + ":\n" + result.StandardOutput + result.StandardError);
            }
        }

        /// <summary>
        /// The assemblies in the shared framework folder that the worker is compiled against, in ordinal order.
        /// </summary>
        internal static IReadOnlyList<string> ManagedReferences(string sharedFrameworkDirectory)
        {
            // The Windows runtime folder also holds native DLLs, which csc rejects as references (CS0009).
            return Directory.GetFiles(sharedFrameworkDirectory, "*.dll")
                .Where(IsManagedAssembly)
                .OrderBy(path => path, StringComparer.Ordinal)
                .ToList();
        }

        // A managed assembly is a PE image with a CLI header. The header is read here instead of loading the file with
        // AssemblyName.GetAssemblyName: the Editor's Mono rejects some valid assemblies, such as the ReadyToRun images of
        // the .NET 6 shared framework in Unity 6000.3, and logs an error for every file it rejects.
        private static bool IsManagedAssembly(string path)
        {
            const int CliHeaderDirectory = 14;
            using FileStream stream = File.OpenRead(path);
            using BinaryReader reader = new BinaryReader(stream);
            if (stream.Length < 0x40 || reader.ReadUInt16() != 0x5A4D)
            {
                return false;
            }

            stream.Position = 0x3C;
            long peHeader = reader.ReadUInt32();
            long optionalHeader = peHeader + 24;
            if (optionalHeader + 2 > stream.Length)
            {
                return false;
            }

            stream.Position = peHeader;
            if (reader.ReadUInt32() != 0x00004550)
            {
                return false;
            }

            stream.Position = optionalHeader;
            ushort magic = reader.ReadUInt16();
            // PE32 and PE32+ differ in where the data directories start.
            int directoryCountOffset = magic == 0x10B ? 92 : magic == 0x20B ? 108 : -1;
            if (directoryCountOffset < 0 || optionalHeader + directoryCountOffset + 4 + (CliHeaderDirectory + 1) * 8 > stream.Length)
            {
                return false;
            }

            stream.Position = optionalHeader + directoryCountOffset;
            if (reader.ReadUInt32() <= CliHeaderDirectory)
            {
                return false;
            }

            stream.Position = optionalHeader + directoryCountOffset + 4 + CliHeaderDirectory * 8;
            uint address = reader.ReadUInt32();
            uint size = reader.ReadUInt32();
            return address != 0 && size != 0;
        }

        private static IEnumerable<string> KeyFiles(string sourceDirectory)
        {
            return SourceFiles(sourceDirectory)
                .Append(Relative(sourceDirectory, RequiredFile(sourceDirectory, ViewerFileName)))
                .Append(Relative(sourceDirectory, RequiredFile(sourceDirectory, NoticesFileName)))
                .OrderBy(path => path, StringComparer.Ordinal);
        }

        // Relative paths with '/' in ordinal order, so the key is the same on every machine and file system.
        private static IEnumerable<string> SourceFiles(string sourceDirectory)
        {
            return Directory.GetFiles(sourceDirectory, "*.cs", SearchOption.AllDirectories)
                .Select(path => Relative(sourceDirectory, path))
                .OrderBy(path => path, StringComparer.Ordinal);
        }

        // The viewer and its notices live in Reporting/Viewer/ and go into the worker as resources.
        private static string RequiredFile(string sourceDirectory, string fileName)
        {
            string path = Path.Combine(sourceDirectory, "Reporting", "Viewer", fileName);
            if (!File.Exists(path))
            {
                throw new WorkerBuildException("The worker sources have no " + fileName + " at " + path);
            }

            return path;
        }

        private static string Relative(string root, string path)
        {
            return path.Substring(root.Length).TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                .Replace(Path.DirectorySeparatorChar, '/');
        }

        private static void Append(MemoryStream stream, byte[] bytes)
        {
            stream.Write(bytes, 0, bytes.Length);
        }
    }
}
