using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using UniMutation.Worker.Generation;
using UniMutation.Worker.Protocol;
using UniMutation.Worker.Reporting;
using UniMutation.Worker.Workspace;

namespace UniMutation.Worker
{
    /// <summary>
    /// The worker's command line: parses the arguments, runs one command and turns its outcome into an exit code.
    /// </summary>
    internal static class WorkerCommands
    {
        public const string Version = "0.10.0";

        private const string UsageText =
            "usage:\n" +
            "  UniMutation.Worker prepare <requestPath> <responsePath>\n" +
            "  UniMutation.Worker restore <manifestPath>\n" +
            "  UniMutation.Worker report <reportInputPath> <manifestPath> <outputDir>\n" +
            "  UniMutation.Worker --version";

        /// <summary>
        /// Runs the command in <paramref name="args"/> and returns one of <see cref="WorkerExitCodes"/>. Results go to
        /// <paramref name="output"/> and files; failures are described on <paramref name="error"/>.
        /// </summary>
        public static int Execute(string[] args, TextWriter output, TextWriter error)
        {
            if (args.Length == 1 && args[0] == "--version")
            {
                output.WriteLine(Version);
                return WorkerExitCodes.Success;
            }

            if (args.Length == 3 && args[0] == "prepare")
            {
                return Guarded(() => Prepare(args[1], args[2], error), error);
            }

            if (args.Length == 2 && args[0] == "restore")
            {
                return Guarded(() => Restore(args[1], output, error), error);
            }

            if (args.Length == 4 && args[0] == "report")
            {
                return Guarded(() => Report(args[1], args[2], args[3], error), error);
            }

            error.WriteLine(UsageText);
            return WorkerExitCodes.Usage;
        }

        // The editor reads the exit code, so nothing may escape as an unhandled exception and crash the process.
        private static int Guarded(Func<int> command, TextWriter error)
        {
            try
            {
                return command();
            }
            catch (Exception exception)
            {
                error.WriteLine(exception.ToString());
                return WorkerExitCodes.InvalidInput;
            }
        }

        private static int Prepare(string requestPath, string responsePath, TextWriter error)
        {
            PrepareRequest request = ProtocolJson.Read<PrepareRequest>(requestPath);
            try
            {
                // Checked before generating: a pending session's sources hold its mutants, and its switch file is
                // still there, so generating would fail for the wrong reason.
                if (!request.DryRun)
                {
                    if (request.EditorProcessId <= 0)
                    {
                        throw new InvalidRequestException("The request does not name the process of the Editor that waits for it.");
                    }

                    SessionWorkspace.EnsureRestored(request.SessionDirectory);
                }

                GenerationResult result = MutantGenerator.Generate(request);
                PrepareResponse response = new PrepareResponse
                {
                    Mutants = result.Mutants.ToArray(),
                    ModifiedFiles = result.ModifiedFiles.Select(file => file.Path).ToArray(),
                    CreatedFiles = result.Switches.Select(added => added.Path).ToArray(),
                    Switches = result.Switches
                        .Select(added => new SwitchRecord { AssemblyName = added.AssemblyName, TypeName = added.TypeName })
                        .ToArray(),
                    ChangedFiles = result.ChangedFiles.ToArray(),
                    ChangedOutsideTargets = result.ChangedOutsideTargets.ToArray(),
                    Missed = result.Missed,
                };
                if (request.DryRun)
                {
                    WriteResponse(responsePath, response);
                    return WorkerExitCodes.Success;
                }

                if (!result.Mutants.Any(mutant => mutant.Status == MutantRecords.Pending))
                {
                    WriteResponse(responsePath, response);
                    error.WriteLine("No mutant would run: every mutant was rolled back or ignored.");
                    return WorkerExitCodes.NoMutants;
                }

                // The Editor can crash while the mutants are made. By then the run has ended or a new Editor prepares it again, so
                // nobody would put back what this worker writes.
                if (!IsRunning(request.EditorProcessId))
                {
                    error.WriteLine("Nothing was changed, because the Editor that waited for the mutants is gone.");
                    return WorkerExitCodes.EditorGone;
                }

                SessionWorkspace.Apply(request.SessionDirectory, result);
                WriteResponse(responsePath, response);
                return WorkerExitCodes.Success;
            }
            catch (OriginalDoesNotCompileException exception)
            {
                error.WriteLine(exception.Message);
                return WorkerExitCodes.OriginalDoesNotCompile;
            }
            catch (ManifestExistsException exception)
            {
                error.WriteLine(exception.Message);
                return WorkerExitCodes.ManifestExists;
            }
            catch (Exception exception) when (exception is InvalidRequestException || exception is ArgumentException)
            {
                error.WriteLine(exception.Message);
                return WorkerExitCodes.InvalidInput;
            }
        }

        private static bool IsRunning(int processId)
        {
            try
            {
                using Process process = Process.GetProcessById(processId);
                return !process.HasExited;
            }
            catch (ArgumentException)
            {
                return false;
            }
        }

        private static void WriteResponse(string responsePath, PrepareResponse response)
        {
            ProtocolJson.Write(responsePath, response);
            OutcomesTsv.WriteCatalog(Path.ChangeExtension(responsePath, ".tsv"), response.Mutants);
        }

        // Runs before the restore, so the manifest tells where the rewritten sources' original text is.
        private static int Report(string inputPath, string manifestPath, string outputDir, TextWriter error)
        {
            ReportInput input = ProtocolJson.Read<ReportInput>(inputPath);
            try
            {
                ReportBuilder.Write(input, manifestPath, outputDir);
                return WorkerExitCodes.Success;
            }
            catch (Exception exception) when (exception is InvalidReportInputException
                                                || exception is InvalidManifestException
                                                || exception is InvalidRequestException)
            {
                error.WriteLine(exception.Message);
                return WorkerExitCodes.InvalidInput;
            }
        }

        private static int Restore(string manifestPath, TextWriter output, TextWriter error)
        {
            RestoreResult result;
            try
            {
                result = SessionWorkspace.Restore(manifestPath);
            }
            catch (Exception exception) when (exception is InvalidManifestException || exception is InvalidRequestException)
            {
                error.WriteLine(exception.Message);
                return WorkerExitCodes.InvalidInput;
            }

            switch (result.Outcome)
            {
                case RestoreOutcome.Restored:
                    output.WriteLine("restored");
                    return WorkerExitCodes.Success;
                case RestoreOutcome.NothingToRestore:
                    output.WriteLine("nothing to restore");
                    return WorkerExitCodes.Success;
                default:
                    // A file is left alone when it was edited after the mutants were written, or when its backup is
                    // missing or no longer holds the original bytes; restoring it by hand needs a person either way.
                    foreach (RestoreConflict conflict in result.Conflicts)
                    {
                        string backup = conflict.BackupPath.Length == 0 ? "none" : conflict.BackupPath;
                        error.WriteLine("Not restored: " + conflict.Path + " (backup: " + backup + ")");
                    }

                    return WorkerExitCodes.RestoreConflict;
            }
        }
    }
}
