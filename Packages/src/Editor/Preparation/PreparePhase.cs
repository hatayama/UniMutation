using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using UniMutation.Editor.Cli;
using UniMutation.Editor.Protocol;
using UniMutation.Editor.Session;
using UniMutation.Editor.Worker;
using UnityEditor;
using UnityEngine;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;
using SessionState = UniMutation.Editor.Session.SessionState;

namespace UniMutation.Editor.Preparation
{
    /// <summary>
    /// Prepares a run: builds the worker, describes the target to it and has it generate the mutants.
    /// </summary>
    internal static class PreparePhase
    {
        private const string DryRunRequestFileName = "dry-run-request.json";
        /// <summary>
        /// The file in the output folder that a dry run writes its mutant table to.
        /// </summary>
        public const string DryRunResponseFileName = "dry-run.json";

        private const string PendingStatus = "Pending";

        // The worker's exit code when the target has no mutant that can run.
        private const int NoMutantsExitCode = 6;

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
            WorkerProcessResult result = worker.Prepare(requestPath, Path.Combine(output, DryRunResponseFileName));
            if (result.ExitCode != 0)
            {
                throw new PrepareFailedException(WorkerFailure.Describe("prepare", result));
            }
        }

        /// <summary>
        /// Mutates the target for a run: the worker rewrites the sources and adds the switch, and the session state is
        /// saved with the mutants to run. The mutated code is compiled only when the Editor is launched again.
        /// Returns that state. When the run is limited, to the changes since a revision or to what an earlier run missed,
        /// and there is no mutant to run, its plan is empty, no source is changed and the state is not saved, since there is nothing to launch again for.
        /// </summary>
        /// <exception cref="PrepareFailedException">The target or tests are wrong, the worker failed, or the whole target
        /// has no mutant to run.</exception>
        public static SessionState RunApply(CommandLineOptions options, SessionPaths paths)
        {
            string output = options.RequireOutput();
            WorkerClient worker = EnsureWorker(paths);
            PrepareRequestData request = BuildRequest(options, paths, false);
            Directory.CreateDirectory(paths.SessionDirectory);
            // Written before the worker changes any file: the shell needs it to restore them if this Editor dies.
            worker.WriteCommandFile(paths.WorkerCommandPath);
            File.WriteAllText(paths.PrepareRequestPath, JsonUtility.ToJson(request, true));
            WorkerProcessResult result = worker.Prepare(paths.PrepareRequestPath, paths.PrepareResponsePath);
            bool noMutants = result.ExitCode == NoMutantsExitCode;
            bool isLimited = options.Since.Length > 0 || options.OnlyMissed.Length > 0;
            if (noMutants && !isLimited)
            {
                throw new PrepareFailedException("no mutants to run in " + string.Join(", ", options.RequireTargets()));
            }

            if (result.ExitCode != 0 && !noMutants)
            {
                throw new PrepareFailedException(WorkerFailure.Describe("prepare", result));
            }

            PrepareResponseData response = JsonUtility.FromJson<PrepareResponseData>(File.ReadAllText(paths.PrepareResponsePath));
            List<int> plan = response.mutants.Where(mutant => mutant.status == PendingStatus).Select(mutant => mutant.id).OrderBy(id => id).ToList();
            // The worker reports no mutants with its own exit code, so a plan or switches that disagree with it
            // mean the response was not read as the worker wrote it.
            if ((plan.Count == 0) != noMutants || (response.switches.Length == 0) != noMutants)
            {
                throw new PrepareFailedException("the worker's response at " + paths.PrepareResponsePath + " does not fit its exit code " + result.ExitCode);
            }

            SessionState state = new SessionState
            {
                phase = SessionState.Prepared,
                targetAssemblies = options.RequireTargets().ToArray(),
                testAssemblies = options.RequireTests().ToArray(),
                outputDirectory = output,
                guardSeconds = options.GuardSeconds,
                runSeconds = options.RunSeconds,
                logLimit = options.LogLimit,
                testFilters = options.TestFilters.ToArray(),
                findUselessTests = options.FindUselessTests,
                since = options.Since,
                changedFiles = response.changedFiles,
                changedOutsideTargets = response.changedOutsideTargets,
                onlyMissed = options.OnlyMissed,
                missed = response.missed,
                exclude = options.Exclude,
                excludeCode = options.ExcludeCode,
                switches = response.switches,
                plan = plan,
                catalog = response.mutants.ToList(),
            };
            if (!noMutants)
            {
                SessionStore.Save(paths, state);
            }

            return state;
        }

        private static PrepareRequestData BuildRequest(CommandLineOptions options, SessionPaths paths, bool dryRun)
        {
            return new PrepareRequestData
            {
                projectRoot = paths.ProjectRoot,
                targets = options.RequireTargets()
                    .Select(name => ToData(TargetAssembly.Resolve(name, options.RequireTests(), paths.ProjectRoot)))
                    .ToArray(),
                mutatorTypes = options.Mutators.ToArray(),
                since = options.Since,
                testFiles = options.Since.Length == 0 ? new string[0] : TestSources.InProject(options.RequireTests(), paths.ProjectRoot).ToArray(),
                onlyMissed = options.OnlyMissed,
                exclude = options.Exclude,
                excludeCode = options.ExcludeCode,
                dryRun = dryRun,
                sessionDirectory = paths.SessionDirectory,
                editorProcessId = Process.GetCurrentProcess().Id,
            };
        }

        private static PrepareTargetData ToData(TargetAssembly target)
        {
            return new PrepareTargetData
            {
                assemblyName = target.AssemblyName,
                asmdefDirectory = target.AsmdefDirectory,
                sourceFiles = target.SourceFiles.ToArray(),
                defines = target.Defines.ToArray(),
                references = target.References.ToArray(),
                languageVersion = target.LanguageVersion,
                allowUnsafeCode = target.AllowUnsafeCode,
                analyzers = target.Analyzers.ToArray(),
                additionalFiles = target.AdditionalFiles.ToArray(),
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
