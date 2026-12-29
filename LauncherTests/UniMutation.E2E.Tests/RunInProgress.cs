using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace UniMutation.E2E.Tests
{
    /// <summary>
    /// What the files of a run tell about it while it goes on.
    /// </summary>
    internal static class RunInProgress
    {
        private static readonly Regex AttemptLine = new Regex(@"attempt \d+: pid (\d+),", RegexOptions.CultureInvariant);

        /// <summary>
        /// A number of the runner's state. While there is none to read, -1 for nextIndex, and int.MinValue for the others.
        /// </summary>
        public static int ReadState(string project, string name)
        {
            string state = Path.Combine(SampleFiles.Session(project), "state.json");
            try
            {
                using FileStream stream = new FileStream(state, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                using JsonDocument document = JsonDocument.Parse(stream);
                return document.RootElement.GetProperty(name).GetInt32();
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException
                || exception is JsonException || exception is KeyNotFoundException)
            {
                return name == "nextIndex" ? -1 : int.MinValue;
            }
        }

        /// <summary>
        /// Whether one of the tests runs at this moment.
        /// </summary>
        public static bool IsTestRunning(string project)
        {
            FileInfo currentTest = new FileInfo(Path.Combine(SampleFiles.Session(project), "current-test"));
            return currentTest.Exists && currentTest.Length > 0;
        }

        /// <summary>
        /// The Editor that the watchdog launched last.
        /// </summary>
        public static int LastEditorPid(string output)
        {
            List<int> editors = EditorPids(output);
            Assert.AreNotEqual(0, editors.Count, "no Editor launch in the watchdog's log in " + output);
            return editors[editors.Count - 1];
        }

        /// <summary>
        /// The Editors that the watchdog has launched, in order.
        /// </summary>
        public static List<int> EditorPids(string output)
        {
            string log = Path.Combine(output, "watchdog.log");
            if (!File.Exists(log))
            {
                return new List<int>();
            }

            // The watchdog appends to its log while this reads it; on Windows a plain read would lock it out.
            using FileStream stream = new FileStream(log, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using StreamReader reader = new StreamReader(stream);
            return AttemptLine.Matches(reader.ReadToEnd()).Select(match => int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture)).ToList();
        }
    }
}
