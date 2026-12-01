using System.IO;
using UniMutation.Editor.Entry;
using UniMutation.Editor.Session;
using UnityEditor;
using UnityEngine;
using EditorSessionState = UnityEditor.SessionState;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;

namespace UniMutation.Editor.Startup
{
    /// <summary>
    /// Warns once per Editor launch when a mutation run that did not finish left mutated sources in the project.
    /// </summary>
    [InitializeOnLoad]
    internal static class LeftoverWarning
    {
        // Unity's per-launch storage outlives the domain reloads that run this class's static constructor again.
        private const string WarnedKey = "UniMutation.LeftoverWarning.Warned";

        static LeftoverWarning()
        {
            // The runner itself works in batchmode with the mutated sources in place.
            if (Application.isBatchMode)
            {
                return;
            }

            EditorApplication.delayCall += WarnIfMutated;
        }

        // It never restores by itself: a run stopped with --prepare-only is waiting to be resumed, and only the
        // launcher's restore checks that nobody changed the files since they were mutated.
        private static void WarnIfMutated()
        {
            if (EditorSessionState.GetBool(WarnedKey, false))
            {
                return;
            }

            string projectRoot = Path.GetDirectoryName(Application.dataPath);
            if (!File.Exists(new SessionPaths(projectRoot).ManifestPath))
            {
                return;
            }

            EditorSessionState.SetBool(WarnedKey, true);
            string tools = Path.Combine(PackageInfo.FindForAssembly(typeof(LeftoverWarning).Assembly).resolvedPath, "Tools~");
            RuntimePlatform platform = Application.platform;
            string unity = EntryCommandLine.UnityBinary(platform, EditorApplication.applicationPath);
            Debug.LogError(
                "[UniMutation] Mutated source files from an interrupted run remain. Close Unity and run: "
                + EntryCommandLine.Format(platform, tools, "restore", unity, projectRoot)
                + " (or continue the run with: " + EntryCommandLine.Format(platform, tools, "resume", unity, projectRoot) + ")");
        }
    }
}
