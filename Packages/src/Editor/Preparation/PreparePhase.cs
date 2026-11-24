using System.IO;
using System.Linq;
using UniMutation.Editor.Cli;
using UniMutation.Editor.Protocol;
using UniMutation.Editor.Session;
using UniMutation.Editor.Worker;
using UnityEditor;
using UnityEngine;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;

namespace UniMutation.Editor.Preparation
{
    /// <summary>
    /// Prepares a run: builds the worker, describes the target to it and has it generate the mutants.
    /// </summary>
    internal static class PreparePhase
    {
        private const string DryRunRequestFileName = "dry-run-request.json";
        private const string DryRunResponseFileName = "dry-run.json";

        private static readonly string[] MutatorTypes = { "Arithmetic", "Equality", "Logical", "Boolean" };

        /// <summary>
        /// Lists the mutants of the target without changing the project: writes the request, the worker's response
        /// and its mutant table into the output folder. Nothing is written to the session folder.
        /// </summary>
        /// <exception cref="PrepareFailedException">The target or tests are wrong, or the worker failed.</exception>
        public static void RunDryRun(CommandLineOptions options, SessionPaths paths)
        {
            string output = options.RequireOutput();
            WorkerClient worker = EnsureWorker(paths);
            PrepareRequestData request = BuildRequest(options, paths, true);
            Directory.CreateDirectory(output);
            string requestPath = Path.Combine(output, DryRunRequestFileName);
            File.WriteAllText(requestPath, JsonUtility.ToJson(request, true));
            int exitCode = worker.Prepare(requestPath, Path.Combine(output, DryRunResponseFileName));
            if (exitCode != 0)
            {
                throw new PrepareFailedException("worker prepare exited " + exitCode);
            }
        }

        private static PrepareRequestData BuildRequest(CommandLineOptions options, SessionPaths paths, bool dryRun)
        {
            TargetAssembly target = TargetAssembly.Resolve(options.RequireTarget(), options.RequireTests(), paths.ProjectRoot);
            return new PrepareRequestData
            {
                projectRoot = paths.ProjectRoot,
                assemblyName = target.AssemblyName,
                asmdefDirectory = target.AsmdefDirectory,
                sourceFiles = target.SourceFiles.ToArray(),
                defines = target.Defines.ToArray(),
                references = target.References.ToArray(),
                languageVersion = target.LanguageVersion,
                allowUnsafeCode = target.AllowUnsafeCode,
                mutatorTypes = MutatorTypes,
                dryRun = dryRun,
                sessionDirectory = paths.SessionDirectory,
            };
        }

        // Builds into the worker cache only; the session folder is left alone so a dry run does not create one.
        private static WorkerClient EnsureWorker(SessionPaths paths)
        {
            WorkerLayout layout = WorkerLayout.Locate(EditorApplication.applicationContentsPath);
            string sourceDirectory = Path.Combine(
                PackageInfo.FindForAssembly(typeof(UniMutationCommand).Assembly).resolvedPath, "Tools~", "Worker");
            string dll = WorkerBuilder.EnsureBuilt(layout, sourceDirectory, paths.WorkerCacheRoot, Application.unityVersion);
            return new WorkerClient(layout.Host, dll);
        }
    }
}
