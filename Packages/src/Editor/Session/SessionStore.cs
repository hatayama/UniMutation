using System.IO;
using UnityEngine;

namespace UniMutation.Editor.Session
{
    /// <summary>
    /// Reads and writes the session state file.
    /// </summary>
    internal static class SessionStore
    {
        /// <summary>
        /// Writes <paramref name="state"/> through a temporary file and then replaces <paramref name="path"/>, so an
        /// Editor killed while saving leaves the previous state intact rather than a half written one.
        /// </summary>
        public static void Save(string path, SessionState state)
        {
            string temporaryPath = path + ".tmp";
            // Not pretty printed, because the state is saved after every step and can have many thousands of mutants.
            File.WriteAllText(temporaryPath, JsonUtility.ToJson(state));
            if (!File.Exists(path))
            {
                File.Move(temporaryPath, path);
                return;
            }

            // Replace swaps the files in one rename; deleting first would leave no state if the Editor died in between.
            File.Replace(temporaryPath, path, null);
        }

        /// <summary>
        /// Reads the state at <paramref name="path"/>, or returns null when there is none.
        /// </summary>
        /// <exception cref="InvalidDataException">The state was written with another schema version.</exception>
        public static SessionState LoadOrNull(string path)
        {
            if (!File.Exists(path))
            {
                return null;
            }

            SessionState state = JsonUtility.FromJson<SessionState>(File.ReadAllText(path));
            if (state.schemaVersion != SessionState.CurrentSchemaVersion)
            {
                throw new InvalidDataException(
                    path + " has schema version " + state.schemaVersion + "; this UniMutation reads " + SessionState.CurrentSchemaVersion + ".");
            }

            return state;
        }
    }
}
