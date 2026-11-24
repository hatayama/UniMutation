namespace UniMutation.Editor.Worker
{
    /// <summary>
    /// How a finished process ended and what it wrote.
    /// </summary>
    internal sealed class WorkerProcessResult
    {
        public WorkerProcessResult(int exitCode, string standardOutput, string standardError)
        {
            ExitCode = exitCode;
            StandardOutput = standardOutput;
            StandardError = standardError;
        }

        public int ExitCode { get; }

        public string StandardOutput { get; }

        public string StandardError { get; }
    }
}
