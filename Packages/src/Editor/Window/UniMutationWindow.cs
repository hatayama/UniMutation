using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using UniMutation.Editor.Entry;
using UniMutation.Editor.Preparation;
using UniMutation.Editor.Session;
using UniMutation.Editor.Settings;
using UniMutation.Editor.Worker;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Debug = UnityEngine.Debug;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;

namespace UniMutation.Editor.Window
{
    /// <summary>
    /// The window that sets up a mutation run of this project, lists its mutants, starts it, and shows how the last run
    /// ended.
    /// </summary>
    internal sealed class UniMutationWindow : EditorWindow
    {
        private const string ConfirmText =
            "Unity closes now, runs the mutants in batchmode, and opens this project again when the run ends.";

        private const string DefaultTooltip = "0 uses the default.";

        private string projectRoot = "";
        private UniMutationSettings settings;
        private string settingsError = "";
        private IReadOnlyList<AsmdefInfo> asmdefs = Array.Empty<AsmdefInfo>();
        private LastRunData lastRun;
        private DryRunSummary dryRun;
        private IReadOnlyList<string> problems = Array.Empty<string>();
        private string failure = "";
        private bool optionsShown;
        private Vector2 scroll;

        [MenuItem("Window/UniMutation")]
        public static void Open()
        {
            GetWindow<UniMutationWindow>("UniMutation");
        }

        private void OnEnable()
        {
            titleContent = new GUIContent("UniMutation");
            projectRoot = Path.GetDirectoryName(Application.dataPath);
            // The settings come first, so nothing that fails after them can leave the window without them and offer to
            // reset settings that loaded fine.
            LoadSettings();
            asmdefs = AsmdefCatalog.InProject();
            lastRun = LastRunStore.LoadOrNull(projectRoot);
        }

        private void LoadSettings()
        {
            try
            {
                settings = SettingsStore.Load(projectRoot);
                settingsError = "";
            }
            catch (SettingsLoadException exception)
            {
                settings = null;
                settingsError = exception.Message;
            }
        }

        private void OnGUI()
        {
            scroll = EditorGUILayout.BeginScrollView(scroll);
            if (settings == null)
            {
                DrawSettingsError();
            }
            else
            {
                DrawSetup();
            }

            EditorGUILayout.EndScrollView();
        }

        private void DrawSettingsError()
        {
            EditorGUILayout.HelpBox(settingsError, MessageType.Error);
            // Only a settings file that failed to load may be overwritten with the defaults.
            if (settingsError.Length > 0 && GUILayout.Button("Reset settings"))
            {
                settings = new UniMutationSettings();
                SettingsStore.Save(projectRoot, settings);
                settingsError = "";
            }
        }

        private void DrawSetup()
        {
            bool sessionLeft = SessionLeft();
            if (sessionLeft)
            {
                DrawLeftoverSession();
            }

            DrawTarget();
            DrawTests();
            DrawMutators();
            DrawOptions();
            DrawActions(sessionLeft);
            DrawProblems();
            DrawDryRun();
            DrawLastRun();
        }

        private void DrawLeftoverSession()
        {
            EditorGUILayout.LabelField("Leftover session", EditorStyles.boldLabel);
            string restore = EntryCommand("restore");
            EditorGUILayout.HelpBox(
                "A run that did not finish left mutated sources in this project. Close Unity and run:\n" + restore
                + "\nor continue the run with:\n" + EntryCommand("resume"),
                MessageType.Warning);
            if (GUILayout.Button("Copy restore command"))
            {
                EditorGUIUtility.systemCopyBuffer = restore;
            }
        }

        private void DrawTarget()
        {
            EditorGUILayout.LabelField("Target", EditorStyles.boldLabel);
            List<string> names = asmdefs.Where(asmdef => !asmdef.IsTest).Select(asmdef => asmdef.Name).ToList();
            // A saved name the project no longer has stays visible instead of being dropped without a word.
            if (settings.target.Length > 0 && !names.Contains(settings.target))
            {
                names.Add(settings.target);
            }

            string[] options = new[] { "(none)" }.Concat(names).ToArray();
            int selected = settings.target.Length == 0 ? 0 : names.IndexOf(settings.target) + 1;
            int chosen = EditorGUILayout.Popup("Assembly", selected, options);
            settings.target = chosen == 0 ? "" : names[chosen - 1];
        }

        private void DrawTests()
        {
            EditorGUILayout.LabelField("Tests", EditorStyles.boldLabel);
            List<string> names = asmdefs.Where(asmdef => asmdef.IsTest).Select(asmdef => asmdef.Name).ToList();
            names.AddRange(settings.tests.Where(test => !names.Contains(test)));
            if (names.Count == 0)
            {
                EditorGUILayout.HelpBox("This project has no test assembly definition.", MessageType.Info);
                return;
            }

            settings.tests = Toggles(names, settings.tests);
        }

        private void DrawMutators()
        {
            EditorGUILayout.LabelField("Mutators", EditorStyles.boldLabel);
            // An unknown name from an edited file stays visible, so Save can point it out.
            List<string> names = MutatorNames.All.ToList();
            names.AddRange(settings.mutators.Where(mutator => !names.Contains(mutator)));
            settings.mutators = Toggles(names, settings.mutators);
            if (GUILayout.Button("Use defaults", GUILayout.Width(100)))
            {
                settings.mutators = MutatorNames.Default.ToArray();
            }
        }

        // One toggle for each name; the names whose toggle is on, in the order of the names.
        private static string[] Toggles(IReadOnlyList<string> names, string[] chosen)
        {
            List<string> on = new List<string>();
            foreach (string name in names)
            {
                if (EditorGUILayout.ToggleLeft(name, chosen.Contains(name)))
                {
                    on.Add(name);
                }
            }

            return on.ToArray();
        }

        private void DrawOptions()
        {
            optionsShown = EditorGUILayout.Foldout(optionsShown, "Options", true);
            if (!optionsShown)
            {
                return;
            }

            EditorGUI.indentLevel++;
            using (new EditorGUILayout.HorizontalScope())
            {
                settings.outputDirectory = EditorGUILayout.TextField(
                    new GUIContent("Output folder", "Empty uses a new folder under Library/UniMutation/reports. The folder has to be empty or missing."),
                    settings.outputDirectory);
                if (GUILayout.Button("Browse", GUILayout.Width(70)))
                {
                    string folder = EditorUtility.OpenFolderPanel("Output folder", settings.outputDirectory, "");
                    if (folder.Length > 0)
                    {
                        // The text field keeps showing what it is editing until it loses the focus.
                        GUI.FocusControl(null);
                        settings.outputDirectory = folder;
                    }

                    // The folder panel ran inside this layout pass, which cannot be finished after it.
                    GUIUtility.ExitGUI();
                }
            }

            settings.guardSeconds = NumberField("Guard seconds", settings.guardSeconds);
            settings.runSeconds = NumberField("Run seconds", settings.runSeconds);
            settings.logLimit = NumberField("Log limit", settings.logLimit);
            settings.staleSeconds = NumberField("Stale seconds", settings.staleSeconds);
            settings.memoryLimitMb = NumberField("Memory limit (MB)", settings.memoryLimitMb);
            settings.startupSeconds = NumberField("Startup seconds", settings.startupSeconds);
            EditorGUI.indentLevel--;
        }

        private static int NumberField(string label, int value)
        {
            return EditorGUILayout.IntField(new GUIContent(label, DefaultTooltip), value);
        }

        private void DrawActions(bool sessionLeft)
        {
            EditorGUILayout.Space();
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Save"))
                {
                    Save();
                }

                // The sources may hold the mutants of the session left behind, so neither lists nor runs the real code.
                using (new EditorGUI.DisabledScope(sessionLeft))
                {
                    // Both show dialogs or a progress bar, which cannot run inside this layout pass.
                    if (GUILayout.Button("Dry run"))
                    {
                        EditorApplication.delayCall += DryRun;
                    }

                    if (GUILayout.Button("Run"))
                    {
                        EditorApplication.delayCall += Run;
                    }
                }
            }
        }

        private void DrawProblems()
        {
            foreach (string problem in problems)
            {
                EditorGUILayout.HelpBox(problem, MessageType.Error);
            }

            if (failure.Length > 0)
            {
                EditorGUILayout.HelpBox(failure, MessageType.Error);
            }
        }

        private void DrawDryRun()
        {
            if (dryRun == null)
            {
                return;
            }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Dry run", EditorStyles.boldLabel);
            foreach ((string status, int count) in dryRun.Counts)
            {
                EditorGUILayout.LabelField(status, count.ToString(CultureInfo.InvariantCulture));
            }

            EditorGUILayout.LabelField("Output", dryRun.OutputDirectory);
            if (GUILayout.Button("Show folder", GUILayout.Width(100)))
            {
                EditorUtility.RevealInFinder(dryRun.OutputDirectory);
            }
        }

        private void DrawLastRun()
        {
            if (lastRun == null)
            {
                return;
            }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Last run", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("Finished (UTC)", lastRun.finishedAtUtc);
            EditorGUILayout.HelpBox(
                "Exit code " + lastRun.exitCode + ": " + ExitCodeText.Describe(lastRun.exitCode),
                lastRun.exitCode == 0 ? MessageType.Info : MessageType.Warning);
            if (!string.IsNullOrEmpty(lastRun.message))
            {
                EditorGUILayout.HelpBox(lastRun.message, MessageType.Warning);
            }

            if (string.IsNullOrEmpty(lastRun.outputDirectory))
            {
                // A run that ended before it started has no output to show.
                return;
            }

            EditorGUILayout.LabelField("Output", lastRun.outputDirectory);
            string html = Path.Combine(lastRun.outputDirectory, "mutation-report.html");
            string summary = Path.Combine(lastRun.outputDirectory, "summary.md");
            using (new EditorGUILayout.HorizontalScope())
            {
                if (File.Exists(html) && GUILayout.Button("Open report"))
                {
                    EditorUtility.OpenWithDefaultApp(html);
                }

                if (File.Exists(summary) && GUILayout.Button("Open summary"))
                {
                    EditorUtility.OpenWithDefaultApp(summary);
                }

                if (Directory.Exists(lastRun.outputDirectory) && GUILayout.Button("Show folder"))
                {
                    EditorUtility.RevealInFinder(lastRun.outputDirectory);
                }
            }
        }

        // Saves the settings when they can start a run; otherwise keeps the problems to show.
        private bool Save()
        {
            problems = SettingsValidator.Problems(settings);
            failure = "";
            if (problems.Count > 0)
            {
                return false;
            }

            SettingsStore.Save(projectRoot, settings);
            return true;
        }

        private void DryRun()
        {
            if (!Save() || SessionLeft())
            {
                Repaint();
                return;
            }

            try
            {
                dryRun = DryRunner.Run(settings, new SessionPaths(projectRoot));
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                failure = "The dry run failed: " + exception.Message;
            }

            Repaint();
        }

        private void Run()
        {
            // The launcher would refuse a run with a session left behind anyway, but only after the Editor has closed.
            if (!Save() || SessionLeft())
            {
                Repaint();
                return;
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            AssetDatabase.SaveAssets();
            RuntimePlatform platform = Application.platform;
            string tools = ToolsDirectory();
            string unity = UnityBinary();
            // Checked before the Editor closes, so a launcher that cannot be built, a rejected option or an output
            // folder that is not empty is shown here instead of ending a run nobody watches.
            if (!Check(platform, tools, unity))
            {
                Repaint();
                return;
            }

            if (!EditorUtility.DisplayDialog("UniMutation", ConfirmText, "Run", "Cancel"))
            {
                return;
            }

            string log = Path.Combine(projectRoot, "Library", "UniMutation", "window-run.log");
            try
            {
                // The launcher waits for this Editor to close before it touches the project.
                LauncherProcess.StartDetached(platform, tools, LauncherArguments.ForRun(settings, unity, projectRoot, Process.GetCurrentProcess().Id), log);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                failure = "UniMutation cannot start the run: " + exception.Message;
                Repaint();
                return;
            }

            EditorApplication.Exit(0);
        }

        private bool Check(RuntimePlatform platform, string tools, string unity)
        {
            WorkerProcessResult check;
            try
            {
                EditorUtility.DisplayProgressBar("UniMutation", "Checking the run...", 0.5f);
                check = LauncherProcess.RunCheck(platform, tools, LauncherArguments.ForCheck(settings, unity, projectRoot));
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                failure = "UniMutation cannot start the run: " + exception.Message;
                return false;
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }

            if (check.ExitCode == 0)
            {
                return true;
            }

            failure = "UniMutation cannot start the run (exit " + check.ExitCode + "):\n" + check.StandardOutput + check.StandardError;
            return false;
        }

        private bool SessionLeft()
        {
            return Directory.Exists(new SessionPaths(projectRoot).SessionDirectory);
        }

        private string EntryCommand(string command)
        {
            return EntryCommandLine.Format(Application.platform, ToolsDirectory(), command, UnityBinary(), projectRoot);
        }

        private static string ToolsDirectory()
        {
            return Path.Combine(PackageInfo.FindForAssembly(typeof(UniMutationWindow).Assembly).resolvedPath, "Tools~");
        }

        private static string UnityBinary()
        {
            return EntryCommandLine.UnityBinary(Application.platform, EditorApplication.applicationPath);
        }
    }
}
