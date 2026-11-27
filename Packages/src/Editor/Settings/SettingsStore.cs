using System;
using System.IO;
using UnityEngine;

namespace UniMutation.Editor.Settings
{
    /// <summary>
    /// Keeps the window's settings in ProjectSettings/UniMutationSettings.json.
    /// </summary>
    internal static class SettingsStore
    {
        public static string PathFor(string projectRoot)
        {
            return Path.Combine(projectRoot, "ProjectSettings", "UniMutationSettings.json");
        }

        /// <summary>
        /// The saved settings, or the defaults when nothing was saved. A field the file does not have keeps its default.
        /// </summary>
        /// <exception cref="SettingsLoadException">The file is there but is not settings JSON.</exception>
        public static UniMutationSettings Load(string projectRoot)
        {
            string path = PathFor(projectRoot);
            if (!File.Exists(path))
            {
                return new UniMutationSettings();
            }

            string json = File.ReadAllText(path);
            // JsonUtility takes empty text for "nothing to read" instead of an error, which would pass a broken file
            // off as the defaults and let the next save write over it.
            if (string.IsNullOrWhiteSpace(json))
            {
                throw new SettingsLoadException(path + " is empty.", null);
            }

            UniMutationSettings settings = new UniMutationSettings();
            try
            {
                JsonUtility.FromJsonOverwrite(json, settings);
            }
            catch (ArgumentException exception)
            {
                throw new SettingsLoadException(path + " is not UniMutation settings JSON: " + exception.Message, exception);
            }

            return settings;
        }

        public static void Save(string projectRoot, UniMutationSettings settings)
        {
            File.WriteAllText(PathFor(projectRoot), JsonUtility.ToJson(settings, true));
        }
    }
}
