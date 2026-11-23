using System;
using System.IO;
using System.Linq;
using UniMutation.Worker.Generation;
using UniMutation.Worker.Protocol;
using UniMutation.Worker.Reporting;

namespace UniMutation.Worker
{
    /// <summary>
    /// The worker's command line: parses the arguments, runs one command and turns its outcome into an exit code.
    /// </summary>
    internal static class WorkerCommands
    {
        public const string Version = "0.1.0";

        private const string UsageText =
            "usage:\n" +
            "  UniMutation.Worker prepare <requestPath> <responsePath>\n" +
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
            // Writing the mutants into the project comes with restoring them; until then only dry runs are safe.
            if (!request.DryRun)
            {
                error.WriteLine("Only dry runs are supported: set dryRun to true.");
                return WorkerExitCodes.InvalidInput;
            }

            GenerationResult result;
            try
            {
                result = MutantGenerator.Generate(request);
            }
            catch (OriginalDoesNotCompileException exception)
            {
                error.WriteLine(exception.Message);
                return WorkerExitCodes.OriginalDoesNotCompile;
            }
            catch (Exception exception) when (exception is InvalidRequestException || exception is ArgumentException)
            {
                error.WriteLine(exception.Message);
                return WorkerExitCodes.InvalidInput;
            }

            PrepareResponse response = new PrepareResponse
            {
                Mutants = result.Mutants.ToArray(),
                ModifiedFiles = result.ModifiedFiles.Select(file => file.Path).ToArray(),
                CreatedFiles = new[] { result.SwitchPath },
                SwitchTypeName = SwitchSource.TypeName,
            };
            ProtocolJson.Write(responsePath, response);
            OutcomesTsv.WriteCatalog(Path.ChangeExtension(responsePath, ".tsv"), response.Mutants);
            return WorkerExitCodes.Success;
        }
    }
}
