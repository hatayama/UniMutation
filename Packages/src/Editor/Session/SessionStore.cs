using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UniMutation.Editor.Protocol;
using UnityEngine;

namespace UniMutation.Editor.Session
{
    /// <summary>
    /// Reads and writes the state of a session in the session's folder.
    /// </summary>
    internal static class SessionStore
    {
        /// <summary>
        /// Saves <paramref name="state"/>. An Editor killed while saving leaves the previous state intact rather than a half written
        /// one. The mutants and the changes are not written, because the worker's response has them.
        /// </summary>
        public static void Save(SessionPaths paths, SessionState state)
        {
            if (state.results.Count > state.recorded)
            {
                // Before the state that counts them. The other way round, an Editor killed in between would leave a state without them.
                List<MutantResultData> added = state.results.GetRange(state.recorded, state.results.Count - state.recorded);
                File.AppendAllLines(paths.ResultsPath, added.Select(result => JsonUtility.ToJson(result)));
                state.recorded = state.results.Count;
            }

            // Not pretty printed, because the state is saved after every step.
            Replace(paths.StatePath, new[] { JsonUtility.ToJson(state) });
        }

        /// <summary>
        /// Reads the state that was saved last, or returns null when there is none.
        /// </summary>
        /// <exception cref="InvalidDataException">The state was written with another schema version, or results are missing.</exception>
        public static SessionState LoadOrNull(SessionPaths paths)
        {
            if (!File.Exists(paths.StatePath))
            {
                return null;
            }

            SessionState state = JsonUtility.FromJson<SessionState>(File.ReadAllText(paths.StatePath));
            if (state.schemaVersion != SessionState.CurrentSchemaVersion)
            {
                throw new InvalidDataException(
                    paths.StatePath + " has schema version " + state.schemaVersion + "; this UniMutation reads " + SessionState.CurrentSchemaVersion + ".");
            }

            PrepareResponseData response = JsonUtility.FromJson<PrepareResponseData>(File.ReadAllText(paths.PrepareResponsePath));
            state.catalog = response.mutants.ToList();
            state.changes = response.changes;
            state.results = LoadResults(paths.ResultsPath, state.recorded);
            return state;
        }

        private static List<MutantResultData> LoadResults(string path, int recorded)
        {
            string[] lines = File.Exists(path) ? File.ReadAllLines(path) : Array.Empty<string>();
            if (lines.Length < recorded)
            {
                throw new InvalidDataException(path + " has " + lines.Length + " of " + recorded + " results.");
            }

            if (lines.Length > recorded)
            {
                // An Editor was killed before it had saved the state with these, and the last one can be cut off. The next results are
                // added at the end of the file, so they must not stay there.
                lines = lines.Take(recorded).ToArray();
                Replace(path, lines);
            }

            return lines.Select(line => JsonUtility.FromJson<MutantResultData>(line)).ToList();
        }

        private static void Replace(string path, string[] lines)
        {
            string temporaryPath = path + ".tmp";
            File.WriteAllLines(temporaryPath, lines);
            if (!File.Exists(path))
            {
                File.Move(temporaryPath, path);
                return;
            }

            // Replace swaps the files in one rename; deleting first would leave no file if the Editor died in between.
            File.Replace(temporaryPath, path, null);
        }
    }
}
