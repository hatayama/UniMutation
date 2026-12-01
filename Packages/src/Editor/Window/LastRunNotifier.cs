using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using EditorSessionState = UnityEditor.SessionState;

namespace UniMutation.Editor.Window
{
    /// <summary>
    /// Shows how the run ended when the launcher opens the project again after a run started from the window: the
    /// window opens, and the HTML report too when the run finished.
    /// </summary>
    [InitializeOnLoad]
    internal static class LastRunNotifier
    {
        // The argument the launcher adds when it opens the project again after the run.
        private const string ShowLastRunArgument = "-uniMutationShowLastRun";

        // Unity's per-launch storage outlives the domain reloads that run this class's static constructor again.
        private const string ShownKey = "UniMutation.LastRunShown";

        static LastRunNotifier()
        {
            if (Application.isBatchMode)
            {
                return;
            }

            EditorApplication.delayCall += ShowIfAsked;
        }

        private static void ShowIfAsked()
        {
            if (!Environment.GetCommandLineArgs().Contains(ShowLastRunArgument))
            {
                return;
            }

            if (EditorSessionState.GetBool(ShownKey, false))
            {
                return;
            }

            EditorSessionState.SetBool(ShownKey, true);
            UniMutationWindow.Open();
            LastRunData lastRun = LastRunStore.LoadOrNull(Path.GetDirectoryName(Application.dataPath));
            if (lastRun == null || lastRun.exitCode != 0)
            {
                return;
            }

            string html = Path.Combine(lastRun.outputDirectory, "mutation-report.html");
            if (File.Exists(html))
            {
                EditorUtility.OpenWithDefaultApp(html);
            }
        }
    }
}
