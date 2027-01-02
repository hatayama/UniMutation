using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Shouldly;
using UniMutation.Editor.Running;
using UniMutation.Launcher.Tests.TestSupport;

namespace UniMutation.Launcher.Tests
{
    /// <summary>
    /// What the launcher and the Unity side agree on, checked against the Unity side's sources, since the two run in
    /// different runtimes and each side's own tests would stay green when only one side changes.
    /// </summary>
    [TestClass]
    public class EditorContractTests
    {
        /// <summary>
        /// Every option the Editor window passes to the launcher is one the launcher accepts.
        /// </summary>
        [TestMethod]
        public void WindowArguments_AreOptionsTheLauncherAccepts()
        {
            List<string> options = Regex.Matches(UnitySource("Editor", "Entry", "LauncherArguments.cs"), "\"(--[a-z-]+)\"")
                .Select(match => match.Groups[1].Value)
                .Distinct()
                .ToList();
            options.ShouldNotBeEmpty();

            options.Where(option => !AcceptedByTheLauncher(option)).ShouldBeEmpty();
        }

        /// <summary>
        /// Every value option of the Editor has the launcher option of the same name (--guard-seconds for
        /// -uniMutationGuardSeconds), which the Editor names in its messages because the user typed it.
        /// </summary>
        [TestMethod]
        public void EditorValueOptions_HaveALauncherOptionOfTheSameName()
        {
            string source = UnitySource("Editor", "Cli", "CommandLineOptions.cs");
            Dictionary<string, string> constants = Regex.Matches(source, "const string (\\w+) = \"(-uniMutation[A-Za-z]+)\"")
                .ToDictionary(match => match.Groups[1].Value, match => match.Groups[2].Value);
            Match body = Regex.Match(source, @"bool IsValueOption\(string name\)\s*\{(?<body>[^}]*)\}");
            body.Success.ShouldBeTrue("no IsValueOption in CommandLineOptions.cs");
            List<string> valueOptions = Regex.Matches(body.Groups["body"].Value, @"name == (\w+)")
                .Select(match => constants[match.Groups[1].Value])
                .ToList();
            valueOptions.ShouldNotBeEmpty();

            valueOptions.Where(option => !AcceptedByTheLauncher(LauncherName(option))).ShouldBeEmpty();
        }

        /// <summary>
        /// Every -uniMutation argument the launcher passes to the Editor is one the Editor reads.
        /// </summary>
        [TestMethod]
        public void EditorArguments_AreOnesTheEditorReads()
        {
            HashSet<string> editor = EditorArguments(UnitySource("Editor", "Cli", "CommandLineOptions.cs"))
                .Concat(EditorArguments(UnitySource("Editor", "Window", "LastRunNotifier.cs")))
                .ToHashSet();
            string launcherSources = Path.Combine(RepoPaths.Root(), "Packages", "src", "Tools~", "Launcher");
            List<string> launcher = Directory.GetFiles(launcherSources, "*.cs", SearchOption.AllDirectories)
                .SelectMany(file => EditorArguments(File.ReadAllText(file)))
                .Distinct()
                .ToList();
            launcher.ShouldNotBeEmpty();

            launcher.Where(argument => !editor.Contains(argument)).ShouldBeEmpty();
        }

        /// <summary>
        /// The launcher writes the last-run record with exactly the fields the window reads, and with their types:
        /// JsonUtility leaves a field it does not find at its default without a word.
        /// </summary>
        [TestMethod]
        public void LastRunFile_HasTheFieldsTheWindowReads()
        {
            Match data = Regex.Match(UnitySource("Editor", "Window", "LastRunStore.cs"), @"class LastRunData\s*\{(?<body>[^}]*)\}");
            data.Success.ShouldBeTrue("no LastRunData in LastRunStore.cs");
            Dictionary<string, JsonValueKind> fields = Regex.Matches(data.Groups["body"].Value, @"public (int|string) (\w+)")
                .ToDictionary(match => match.Groups[2].Value, match => match.Groups[1].Value == "int" ? JsonValueKind.Number : JsonValueKind.String);
            using LauncherFixture fixture = new LauncherFixture();

            LastRunFile.Write(fixture.Project, 4, "<OUTPUT_DIR>", "<REASON>");

            using JsonDocument written = JsonDocument.Parse(File.ReadAllText(fixture.LastRun));
            Dictionary<string, JsonValueKind> properties = written.RootElement.EnumerateObject()
                .ToDictionary(property => property.Name, property => property.Value.ValueKind);
            properties.ShouldBe(fields, ignoreOrder: true);
        }

        /// <summary>
        /// The watchdog reads the seconds that the runner asks for with its heartbeat. Without them it would kill an Editor whose test
        /// is only slow.
        /// </summary>
        [TestMethod]
        public void Heartbeat_AsksForTheSecondsTheWatchdogReads()
        {
            using LauncherFixture fixture = new LauncherFixture();
            SessionFiles session = new SessionFiles(fixture.Project);
            Directory.CreateDirectory(session.SessionDirectory);

            new Heartbeat(session.HeartbeatPath, () => 0).StepStarts(74.2);

            session.ExtraSeconds().ShouldBe(75);
        }

        /// <summary>
        /// The window describes every exit code a run can end with: the launcher's, and the entry scripts' 3.
        /// </summary>
        [TestMethod]
        public void ExitCodes_AreTheOnesTheWindowDescribes()
        {
            List<int> codes = typeof(ExitCodes).GetFields(BindingFlags.Public | BindingFlags.Static)
                .Where(field => field.IsLiteral)
                .Select(field => (int)field.GetRawConstantValue()!)
                .ToList();
            // The entry scripts end with 3 when they could not build the launcher.
            codes.Add(3);

            List<int> described = Regex.Matches(UnitySource("Editor", "Window", "ExitCodeText.cs"), @"case (\d+):")
                .Select(match => int.Parse(match.Groups[1].Value))
                .ToList();

            described.ShouldBe(codes, ignoreOrder: true);
        }

        /// <summary>
        /// The launcher looks for the fatal line with the prefix the Editor writes it with.
        /// </summary>
        [TestMethod]
        public void FatalPrefix_IsTheOneTheEditorWrites()
        {
            Match prefix = Regex.Match(UnitySource("Editor", "Session", "FatalLog.cs"), "const string Prefix = \"(?<value>[^\"]*)\"");
            prefix.Success.ShouldBeTrue("no Prefix in FatalLog.cs");

            prefix.Groups["value"].Value.ShouldBe(EditorLog.FatalPrefix);
        }

        /// <summary>
        /// The launcher counts the dry run's mutants by a column the worker's table has.
        /// </summary>
        [TestMethod]
        public void DryRunStatusColumn_IsAColumnOfTheWorkersTable()
        {
            Match header = Regex.Match(UnitySource("Tools~", "Worker", "Reporting", "OutcomesTsv.cs"), @"Header\s*=\s*\{(?<names>[^}]*)\}");
            header.Success.ShouldBeTrue("no Header in OutcomesTsv.cs");

            Regex.Matches(header.Groups["names"].Value, "\"(\\w+)\"").Select(match => match.Groups[1].Value)
                .ShouldContain(DryRunTable.StatusColumn);
        }

        /// <summary>
        /// The launcher reads the changed files that are in no target from the file the Editor has the worker write, by the name the
        /// worker gives them.
        /// </summary>
        [TestMethod]
        public void DryRunResponse_HasTheNamesTheLauncherReads()
        {
            UnitySource("Editor", "Preparation", "PreparePhase.cs").ShouldContain("\"" + DryRunResponse.FileName + "\"");
            UnitySource("Tools~", "Worker", "Protocol", "PrepareResponse.cs").ShouldContain(" " + PropertyName(DryRunResponse.ChangesProperty) + " {");
            string changes = UnitySource("Tools~", "Worker", "Protocol", "ChangesRecord.cs");
            changes.ShouldContain("string[] " + PropertyName(DryRunResponse.OutsideProperty) + " {");
            changes.ShouldContain("FolderRecord[] " + PropertyName(DryRunResponse.FoldersProperty) + " {");
            string folder = changes.Substring(changes.IndexOf("class FolderRecord", StringComparison.Ordinal));
            folder.ShouldContain("string " + PropertyName(DryRunResponse.FolderPathProperty) + " {");
            folder.ShouldContain("int " + PropertyName(DryRunResponse.FolderFilesProperty) + " {");
        }

        /// <summary>
        /// The Editor passes on what changed from the worker that prepares a run to the one that writes its reports. A name it does
        /// not know would be lost there without a word.
        /// </summary>
        [TestMethod]
        public void Changes_HaveTheSameNamesInTheEditorAndTheWorker()
        {
            List<string> worker = Regex.Matches(UnitySource("Tools~", "Worker", "Protocol", "ChangesRecord.cs"), @"class (\w+)Record|public \S+ (\w+) \{ get;")
                .Select(match => match.Groups[1].Success ? match.Groups[1].Value : JsonNamingPolicy.CamelCase.ConvertName(match.Groups[2].Value))
                .ToList();
            List<string> editor = Regex.Matches(UnitySource("Editor", "Protocol", "ChangesData.cs"), @"class (\w+)Data|public \S+ (\w+)( =|;)")
                .Select(match => match.Groups[1].Value + match.Groups[2].Value)
                .ToList();

            worker.ShouldContain("outsideFolders");
            editor.ShouldBe(worker);
        }

        // The worker writes its properties with a small first letter.
        private static string PropertyName(string jsonName)
        {
            return char.ToUpperInvariant(jsonName[0]) + jsonName.Substring(1);
        }

        private static string UnitySource(params string[] parts)
        {
            return File.ReadAllText(Path.Combine(new[] { RepoPaths.Root(), "Packages", "src" }.Concat(parts).ToArray()));
        }

        private static IEnumerable<string> EditorArguments(string source)
        {
            return Regex.Matches(source, "\"(-uniMutation[A-Za-z]+)\"").Select(match => match.Groups[1].Value);
        }

        // -uniMutationGuardSeconds becomes --guard-seconds.
        private static string LauncherName(string editorOption)
        {
            string suffix = editorOption.Substring("-uniMutation".Length);
            return "--" + Regex.Replace(suffix, "(?<!^)([A-Z])", "-$1").ToLowerInvariant();
        }

        // A flag parses alone and a value option with a value; an unknown option parses with neither.
        private static bool AcceptedByTheLauncher(string option)
        {
            foreach (string[] args in new[] { new[] { "run", option }, new[] { "run", option, "1" } })
            {
                try
                {
                    LauncherOptions.Parse(args);
                    return true;
                }
                catch (UsageException)
                {
                }
            }

            return false;
        }
    }
}
