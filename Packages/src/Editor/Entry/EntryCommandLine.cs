using System.IO;
using UnityEngine;

namespace UniMutation.Editor.Entry
{
    /// <summary>
    /// The command lines that run UniMutation's entry script for the Editor's OS, for messages the user copies.
    /// </summary>
    internal static class EntryCommandLine
    {
        /// <summary>
        /// The Unity binary that the entry script's --unity takes, from the Editor's application path.
        /// </summary>
        public static string UnityBinary(RuntimePlatform platform, string applicationPath)
        {
            // On macOS the application path is the app bundle, and the binary is inside it.
            if (platform == RuntimePlatform.OSXEditor)
            {
                return applicationPath + "/Contents/MacOS/Unity";
            }

            return applicationPath;
        }

        /// <summary>
        /// The command line that runs the entry script in the package's Tools~ folder with the given command.
        /// </summary>
        public static string Format(RuntimePlatform platform, string toolsDirectory, string verb, string unityBinary, string projectRoot)
        {
            string arguments = " " + verb + " --unity \"" + unityBinary + "\" --project \"" + projectRoot + "\"";
            // Windows has no POSIX shell to run uni-mutation.sh.
            if (platform == RuntimePlatform.WindowsEditor)
            {
                return "powershell -NoProfile -ExecutionPolicy Bypass -File \"" + Path.Combine(toolsDirectory, "uni-mutation.ps1") + "\"" + arguments;
            }

            return "sh \"" + Path.Combine(toolsDirectory, "uni-mutation.sh") + "\"" + arguments;
        }
    }
}
