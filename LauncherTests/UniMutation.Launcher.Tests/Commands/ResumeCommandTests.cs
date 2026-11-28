using System.IO;
using System.Text;
using System.Text.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Shouldly;
using UniMutation.Launcher.Tests.TestSupport;

namespace UniMutation.Launcher.Tests.Commands
{
    [TestClass]
    [DoNotParallelize]
    public sealed class ResumeCommandTests
    {
        /// <summary>
        /// resume without a session has nothing to run and exits 8.
        /// </summary>
        [TestMethod]
        public void Resume_NoSession_Exits8()
        {
            using LauncherFixture fixture = new LauncherFixture();

            LauncherResult result = fixture.Run("resume");

            result.Code.ShouldBe(8, result.ToString());
            result.Errors.ShouldContain("no session in");
        }

        /// <summary>
        /// resume writes into the output folder the session was started with, read from the state as JSON, so a path
        /// with backslashes (every path on Windows) is used as it is and not with its JSON escapes.
        /// </summary>
        [TestMethod]
        public void Resume_ReadsTheEscapedOutputDirectory()
        {
            using LauncherFixture fixture = new LauncherFixture();
            string output = Path.Combine(fixture.Root, "re\\sume");
            Directory.CreateDirectory(fixture.Session);
            File.WriteAllText(Path.Combine(fixture.Session, "state.json"), StateWithOutput(output));

            LauncherResult result = fixture.Run("resume");

            result.Code.ShouldBe(0, result.ToString());
            result.Output.ShouldContain("uni-mutation: output: " + output);
            Directory.Exists(Path.Combine(output, "session")).ShouldBeTrue();
        }

        /// <summary>
        /// When the Editor cannot be launched at all, the logs an earlier run left in the same output folder are not
        /// shown as this run's: they say nothing about why this one did not start.
        /// </summary>
        [TestMethod]
        public void Resume_EditorCouldNotBeLaunched_DoesNotShowAnEarlierRunsLog()
        {
            using LauncherFixture fixture = new LauncherFixture();
            string output = Path.Combine(fixture.Root, "out");
            Directory.CreateDirectory(output);
            File.WriteAllText(Path.Combine(output, "unity-attempt1.log"), "[UniMutation] fatal: <EARLIER_REASON>\n");
            Directory.CreateDirectory(fixture.Session);
            File.WriteAllText(Path.Combine(fixture.Session, "state.json"), JsonSerializer.Serialize(new { schemaVersion = 1, outputDirectory = output }));

            LauncherResult result = fixture.RunRaw("resume", "--unity", Path.Combine(fixture.Root, "no-unity"), "--project", fixture.Project);

            result.Code.ShouldBe(6, result.ToString());
            result.Errors.ShouldNotContain("unity-attempt1.log");
            result.Errors.ShouldNotContain("<EARLIER_REASON>");
            using (JsonDocument lastRun = JsonDocument.Parse(File.ReadAllText(fixture.LastRun)))
            {
                lastRun.RootElement.GetProperty("message").GetString().ShouldBe("");
            }
        }

        /// <summary>
        /// While a resumed run is going, the previous run's record is gone, as for run.
        /// </summary>
        [TestMethod]
        public void Resume_WhileRunning_HasForgottenThePreviousRun()
        {
            using LauncherFixture fixture = new LauncherFixture();
            fixture.SetEnvironment("FAKE_UNITY_CASE", "record-last-run");
            fixture.PreviousRunRecord();
            Directory.CreateDirectory(fixture.Session);

            LauncherResult result = fixture.Run("resume");

            result.Code.ShouldBe(0, result.ToString());
            File.ReadAllText(fixture.FakeLastRunSeen).ShouldBe("no");
        }

        /// <summary>
        /// A session without a state still gets an output folder for the Editor's logs, under the project's reports.
        /// </summary>
        [TestMethod]
        public void Resume_NoState_UsesADefaultOutput()
        {
            using LauncherFixture fixture = new LauncherFixture();
            Directory.CreateDirectory(fixture.Session);

            LauncherResult result = fixture.Run("resume");

            result.Code.ShouldBe(0, result.ToString());
            result.Errors.ShouldContain("has no state");
            result.Output.ShouldContain("uni-mutation: output: " + Path.Combine(fixture.Project, "Library", "UniMutation", "reports"));
        }

        private static string StateWithOutput(string output)
        {
            using MemoryStream buffer = new MemoryStream();
            using (Utf8JsonWriter writer = new Utf8JsonWriter(buffer))
            {
                writer.WriteStartObject();
                writer.WriteNumber("schemaVersion", 1);
                writer.WriteString("outputDirectory", output);
                writer.WriteEndObject();
            }

            string json = Encoding.UTF8.GetString(buffer.ToArray());
            json.ShouldContain("\\\\");
            return json;
        }
    }
}
