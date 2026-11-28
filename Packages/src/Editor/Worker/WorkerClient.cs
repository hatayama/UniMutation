using System;
using System.IO;
using System.Linq;
using UnityEngine;

namespace UniMutation.Editor.Worker
{
    /// <summary>
    /// The Editor's way to run the worker's commands. Each returns the worker's exit code; what the worker writes to
    /// its error output goes to the Console.
    /// </summary>
    internal sealed class WorkerClient
    {
        // Generating and compiling every mutant of a large assembly is the slowest command.
        private const int TimeoutSeconds = 600;
        private const string LogPrefix = "[UniMutation] worker: ";

        /// <exception cref="ArgumentException">A path is not absolute.</exception>
        public WorkerClient(string host, string dll)
        {
            if (!Path.IsPathRooted(host) || !Path.IsPathRooted(dll))
            {
                throw new ArgumentException("The host and the worker must be absolute paths: '" + host + "', '" + dll + "'.");
            }

            Host = host;
            Dll = dll;
        }

        /// <summary>The dotnet host that runs the worker.</summary>
        public string Host { get; }

        /// <summary>The worker assembly.</summary>
        public string Dll { get; }

        /// <summary>
        /// Reads the client from a command file: the host on its first line and the worker on its second.
        /// </summary>
        /// <exception cref="InvalidDataException">The file does not have both lines.</exception>
        public static WorkerClient FromCommandFile(string path)
        {
            string[] lines = File.ReadAllLines(path);
            if (lines.Length < 2 || lines[0].Length == 0 || lines[1].Length == 0)
            {
                throw new InvalidDataException(path + " needs the host on its first line and the worker on its second.");
            }

            return new WorkerClient(lines[0], lines[1]);
        }

        /// <summary>
        /// Writes the command file that <see cref="FromCommandFile"/> reads, and that the shell entry point uses to
        /// restore the project without the Editor.
        /// </summary>
        public void WriteCommandFile(string path)
        {
            File.WriteAllText(path, Host + "\n" + Dll + "\n");
        }

        public WorkerProcessResult Prepare(string requestPath, string responsePath)
        {
            return Run("prepare", requestPath, responsePath);
        }

        public int Restore(string manifestPath)
        {
            return Run("restore", manifestPath).ExitCode;
        }

        public int Report(string reportInputPath, string manifestPath, string outputDirectory)
        {
            return Run("report", reportInputPath, manifestPath, outputDirectory).ExitCode;
        }

        private WorkerProcessResult Run(params string[] arguments)
        {
            WorkerProcessResult result = WorkerProcess.Run(Host, new[] { Dll }.Concat(arguments).ToList(), TimeoutSeconds);
            if (result.StandardOutput.Length > 0)
            {
                Debug.Log(LogPrefix + result.StandardOutput.TrimEnd());
            }

            if (result.StandardError.Length > 0)
            {
                string message = LogPrefix + result.StandardError.TrimEnd();
                if (result.ExitCode == 0)
                {
                    Debug.Log(message);
                }
                else
                {
                    Debug.LogError(message);
                }
            }

            return result;
        }
    }
}
