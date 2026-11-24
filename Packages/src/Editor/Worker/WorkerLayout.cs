using System;
using System.IO;
using System.Linq;
using UnityEngine;

namespace UniMutation.Editor.Worker
{
    /// <summary>
    /// Where an Editor keeps the C# compiler and the .NET runtime the worker is built with and runs on. Their
    /// folders differ between Unity versions.
    /// </summary>
    internal sealed class WorkerLayout
    {
        private const string FrameworkName = "Microsoft.NETCore.App";

        private WorkerLayout(string compilerDirectory, string host, string sharedFrameworkDirectory)
        {
            CompilerDirectory = compilerDirectory;
            CscDll = Path.Combine(compilerDirectory, "csc.dll");
            RuntimeConfigPath = Path.Combine(compilerDirectory, "csc.runtimeconfig.json");
            Host = host;
            SharedFrameworkDirectory = sharedFrameworkDirectory;
        }

        /// <summary>The folder of csc.dll, which also holds the Roslyn assemblies the worker loads.</summary>
        public string CompilerDirectory { get; }

        public string CscDll { get; }

        /// <summary>csc's runtime config, which the worker reuses since it targets the same runtime.</summary>
        public string RuntimeConfigPath { get; }

        /// <summary>The dotnet host that runs csc and the worker.</summary>
        public string Host { get; }

        /// <summary>The runtime's own assemblies, which the worker is compiled against.</summary>
        public string SharedFrameworkDirectory { get; }

        /// <summary>
        /// Finds the compiler and a runtime it can run on under <paramref name="contentsPath"/>, the Editor's
        /// application contents folder.
        /// </summary>
        /// <exception cref="WorkerLocateException">There is no csc, its runtime config is unreadable, or no runtime of
        /// the major version csc needs is found.</exception>
        public static WorkerLayout Locate(string contentsPath)
        {
            foreach (string root in new[] { contentsPath, Path.Combine(contentsPath, "Resources", "Scripting") })
            {
                string compilerDirectory = FindCompiler(root);
                if (compilerDirectory == null)
                {
                    continue;
                }

                int major = RequiredMajor(Path.Combine(compilerDirectory, "csc.runtimeconfig.json"));
                // Unity's own runtime comes first; newer Editors ship one too old for their SDK's csc, and then only
                // the SDK's host has the right version.
                WorkerLayout layout = WithRuntime(compilerDirectory, Path.Combine(root, "NetCoreRuntime"), major)
                                      ?? WithRuntime(compilerDirectory, Path.Combine(root, "DotNetSdk"), major);
                if (layout == null)
                {
                    throw new WorkerLocateException(
                        "no host with a " + FrameworkName + " " + major + ".x runtime next to " + compilerDirectory);
                }

                return layout;
            }

            throw new WorkerLocateException("no csc.dll under " + contentsPath);
        }

        private static string FindCompiler(string root)
        {
            string roslyn = Path.Combine(root, "DotNetSdkRoslyn");
            if (File.Exists(Path.Combine(roslyn, "csc.dll")))
            {
                return roslyn;
            }

            string sdkRoot = Path.Combine(root, "DotNetSdk", "sdk");
            if (!Directory.Exists(sdkRoot))
            {
                return null;
            }

            return Directory.GetDirectories(sdkRoot)
                .Select(sdk => (Directory: Path.Combine(sdk, "Roslyn", "bincore"), Version: VersionOf(sdk)))
                .Where(sdk => sdk.Version != null && File.Exists(Path.Combine(sdk.Directory, "csc.dll")))
                .OrderByDescending(sdk => sdk.Version)
                .Select(sdk => sdk.Directory)
                .FirstOrDefault();
        }

        private static int RequiredMajor(string runtimeConfigPath)
        {
            if (!File.Exists(runtimeConfigPath))
            {
                throw new WorkerLocateException("bad runtimeconfig: " + runtimeConfigPath + " does not exist");
            }

            RuntimeConfig config;
            try
            {
                config = JsonUtility.FromJson<RuntimeConfig>(File.ReadAllText(runtimeConfigPath));
            }
            catch (ArgumentException exception)
            {
                throw new WorkerLocateException("bad runtimeconfig: " + runtimeConfigPath + " is not JSON (" + exception.Message + ")");
            }

            string version = config?.runtimeOptions?.framework?.version;
            if (string.IsNullOrEmpty(version) && config?.runtimeOptions?.frameworks?.Length > 0)
            {
                version = config.runtimeOptions.frameworks[0].version;
            }

            if (!Version.TryParse(version ?? "", out Version required))
            {
                throw new WorkerLocateException("bad runtimeconfig: " + runtimeConfigPath + " names no framework version");
            }

            return required.Major;
        }

        private static WorkerLayout WithRuntime(string compilerDirectory, string runtimeRoot, int major)
        {
            // The host is dotnet.exe on Windows and dotnet elsewhere.
            string host = new[] { "dotnet", "dotnet.exe" }
                .Select(name => Path.Combine(runtimeRoot, name))
                .FirstOrDefault(File.Exists);
            string frameworks = Path.Combine(runtimeRoot, "shared", FrameworkName);
            if (host == null || !Directory.Exists(frameworks))
            {
                return null;
            }

            string shared = Directory.GetDirectories(frameworks)
                .Select(directory => (Directory: directory, Version: VersionOf(directory)))
                .Where(framework => framework.Version != null && framework.Version.Major == major)
                .OrderByDescending(framework => framework.Version)
                .Select(framework => framework.Directory)
                .FirstOrDefault();
            return shared == null ? null : new WorkerLayout(compilerDirectory, host, shared);
        }

        // Folder names are versions such as 8.0.21; they are compared as numbers, so 8.0.21 is above 8.0.3.
        private static Version VersionOf(string directory)
        {
            return Version.TryParse(Path.GetFileName(directory), out Version version) ? version : null;
        }

        [Serializable]
        private sealed class RuntimeConfig
        {
            public RuntimeOptions runtimeOptions;
        }

        [Serializable]
        private sealed class RuntimeOptions
        {
            public Framework framework;
            public Framework[] frameworks;
        }

        [Serializable]
        private sealed class Framework
        {
            public string version;
        }
    }
}
