using System;
using System.IO;
using UniMutation.Editor.Cli;
using UniMutation.Editor.Preparation;
using UniMutation.Editor.Session;
using UnityEditor;
using UnityEngine;

namespace UniMutation.Editor
{
    /// <summary>
    /// The only public entry point of UniMutation. The shell entry point runs it through -executeMethod in batchmode,
    /// and it ends the Editor with the runner's exit code.
    /// </summary>
    public static class UniMutationCommand
    {
        private const int Success = 0;
        private const int Fatal = 4;

        /// <summary>
        /// Runs UniMutation with the options on the Editor's command line, then exits the Editor: 0 when done, 4 on a
        /// fatal error.
        /// </summary>
        public static void Run()
        {
            try
            {
                CommandLineOptions options = CommandLineOptions.Parse(Environment.GetCommandLineArgs());
                SessionPaths paths = new SessionPaths(Path.GetDirectoryName(Application.dataPath));
                if (!options.DryRun)
                {
                    Debug.LogError("[UniMutation] only -uniMutationDryRun is implemented yet");
                    EditorApplication.Exit(Fatal);
                    return;
                }

                PreparePhase.RunDryRun(options, paths);
                EditorApplication.Exit(Success);
            }
            catch (Exception exception)
            {
                // The shell reads only the exit code, so every failure ends the Editor instead of leaving it open.
                Debug.LogException(exception);
                EditorApplication.Exit(Fatal);
            }
        }
    }
}
