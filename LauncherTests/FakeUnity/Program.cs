using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;

namespace FakeUnity
{
    /// <summary>
    /// Stands in for the Unity Editor and the worker in the launcher's tests. As the Editor it reads only -projectPath,
    /// to find the session folder, and -logFile, where Unity writes its log, and acts out the case named by
    /// FAKE_UNITY_CASE. It counts its launches in the session folder's fake-count file.
    /// </summary>
    internal static class Program
    {
        private static readonly TimeSpan Hang = TimeSpan.FromSeconds(600);

        // What a process that crashes ends with: an access violation on Windows, the signal of abort() elsewhere. Unity also aborts when
        // the project is open in another Editor.
        private static readonly int Crashed = OperatingSystem.IsWindows() ? unchecked((int)0xC0000005) : 134;

        private static int Main(string[] args)
        {
            if (args.Length > 0 && args[0] == "sleep")
            {
                // The process an Editor starts, like the worker, which has to stop when the watchdog kills the Editor.
                Thread.Sleep(Hang);
                return 0;
            }

            if (args.Length > 0 && args[0] == "hold-memory")
            {
                // A process that the code under test starts.
                HoldMemory();
                return 0;
            }

            if (args.Length > 0 && args[0] == "worker")
            {
                return FakeWorker(args);
            }

            return FakeEditor(args);
        }

        /// <summary>
        /// Acts as the worker's restore command: "worker restore &lt;manifest&gt;".
        /// </summary>
        private static int FakeWorker(string[] args)
        {
            if (Environment.GetEnvironmentVariable("FAKE_WORKER_RESULT") == "conflict")
            {
                return 5;
            }

            string manifest = args[2];
            if (Environment.GetEnvironmentVariable("FAKE_WORKER_RESULT") == "slow")
            {
                File.WriteAllText(Path.Combine(Path.GetDirectoryName(manifest)!, "fake-restoring"), "");
                Thread.Sleep(2000);
            }

            File.AppendAllText(Path.Combine(Path.GetDirectoryName(manifest)!, "fake-restored"), "restored\n");
            File.Delete(manifest);
            return 0;
        }

        private static int FakeEditor(string[] args)
        {
            string project = ValueAfter(args, "-projectPath");
            string logFile = ValueAfter(args, "-logFile");
            if (logFile != "")
            {
                // Like Unity, every launch leaves its log; the watchdog numbers its attempts by these files.
                File.WriteAllText(logFile, "fake unity\n");
            }

            if (Array.IndexOf(args, "-uniMutationShowLastRun") >= 0)
            {
                // The Editor the launcher reopens after a run.
                string library = Path.Combine(project, "Library", "UniMutation");
                Directory.CreateDirectory(library);
                File.WriteAllText(Path.Combine(library, "fake-reopened"), "");
                return 0;
            }

            string session = Path.Combine(project, "Library", "UniMutation", "session");
            Directory.CreateDirectory(session);
            string countFile = Path.Combine(session, "fake-count");
            int count = (File.Exists(countFile) ? int.Parse(File.ReadAllText(countFile).Trim()) : 0) + 1;
            File.WriteAllText(countFile, count + "\n");
            File.WriteAllText(Path.Combine(session, "editor-pid"), Environment.ProcessId + "\n");

            string? fakeCase = Environment.GetEnvironmentVariable("FAKE_UNITY_CASE");
            switch (fakeCase)
            {
                case "done-marker":
                    return FinishDone(session);
                case "prepared":
                    if (count == 1)
                    {
                        return 5;
                    }

                    return FinishDone(session);
                case "runner-error":
                    Heartbeat(session);
                    return 4;
                case "fatal-with-reason":
                    return Fatal(logFile);
                case "vanish-after-prepare":
                    // Renamed rather than deleted, which Windows refuses for a running executable, so that the next
                    // launch cannot find it.
                    File.Move(Environment.ProcessPath!, Environment.ProcessPath + ".gone");
                    return 5;
                case "fatal-after-prepare":
                    // As a failing test stops a real run: after the launch that prepared it.
                    return count == 1 ? 5 : Fatal(logFile);
                case "dry-run-table":
                    WriteDryRun(ValueAfter(args, "-uniMutationOutput"), 0);
                    return 0;
                case "dry-run-outside":
                    WriteDryRun(ValueAfter(args, "-uniMutationOutput"), 2);
                    return 0;
                case "dry-run-many-outside":
                    WriteDryRun(ValueAfter(args, "-uniMutationOutput"), 22);
                    return 0;
                case "stale":
                    if (count == 1)
                    {
                        Heartbeat(session);
                        StartChild(session, "sleep");
                        Thread.Sleep(Hang);
                    }

                    return FinishDone(session);
                case "slow-test":
                    // Longer than the time limit of the tests, but within what the runner has asked for.
                    AskForMoreTime(session, 60);
                    Thread.Sleep(8000);
                    return FinishDone(session);
                case "slow-start":
                    Thread.Sleep(5000);
                    return FinishDone(session);
                case "gives-up-at-start":
                    if (count == 1)
                    {
                        // As when a part of Unity has not answered it for too long.
                        Thread.Sleep(5000);
                        return 199;
                    }

                    return FinishDone(session);
                case "stale-slow-test":
                    if (count == 1)
                    {
                        AskForMoreTime(session, 2);
                        StartChild(session, "sleep");
                        Thread.Sleep(Hang);
                    }

                    return FinishDone(session);
                case "memory":
                    if (count == 1)
                    {
                        Heartbeat(session);
                        HoldMemory();
                    }

                    return FinishDone(session);
                case "child-memory":
                    if (count == 1)
                    {
                        Heartbeat(session);
                        StartChild(session, "hold-memory");
                        Thread.Sleep(Hang);
                    }

                    return FinishDone(session);
                case "crash":
                    if (count == 1)
                    {
                        Heartbeat(session);
                        return 139;
                    }

                    return FinishDone(session);
                case "locked":
                    if (count == 1)
                    {
                        LockMessage(logFile);
                        return Crashed;
                    }

                    return Finish(session, args);
                case "locked-twice":
                    LockMessage(logFile);
                    return Crashed;
                case "stuck-after-done":
                    FinishDone(session);
                    StartChild(session, "sleep");
                    Thread.Sleep(Hang);
                    return 0;
                case "interrupted":
                    // Ctrl+C reaches the Editor as well, which then ends by itself.
                    Heartbeat(session);
                    File.WriteAllText(Path.Combine(session, "fake-ended"), "");
                    return 130;
                case "no-heartbeat":
                    return 1;
                case "no-license":
                    return 198;
                case "crash-at-start":
                    return count == 1 ? Crashed : Finish(session, args);
                case "crash-after-prepare":
                    if (count == 1)
                    {
                        WriteRecorded(session, 0);
                        return 5;
                    }

                    return count == 2 ? Crashed : FinishDone(session);
                case "always-crash-at-start":
                    return Crashed;
                case "fatal-before-heartbeat":
                    // The Editor rejected an option before the runner started.
                    return 4;
                case "prepared-after-heartbeat":
                    if (count == 1)
                    {
                        Heartbeat(session);
                        return 5;
                    }

                    return FinishDone(session);
                case "record-last-run":
                    // Whether the previous run's record was still there while this run was going.
                    string lastRun = Path.Combine(project, "Library", "UniMutation", "last-run.json");
                    File.WriteAllText(Path.Combine(project, "Library", "UniMutation", "fake-last-run-seen"), File.Exists(lastRun) ? "yes" : "no");
                    return FinishDone(session);
                case "record-args":
                    // Outside the session folder, so the arguments stay after the session moves to the output.
                    File.WriteAllLines(Path.Combine(project, "Library", "UniMutation", "fake-args"), args);
                    return Finish(session, args);
                case "startup-hang":
                    StartChild(session, "sleep");
                    Thread.Sleep(Hang);
                    return 0;
                case "startup-hang-after-results":
                    if (count == 1)
                    {
                        return EndWithResults(session);
                    }

                    if (count == 2)
                    {
                        StartChild(session, "sleep");
                        Thread.Sleep(Hang);
                    }

                    return FinishDone(session);
                case "never-starts-after-results":
                    return count == 1 ? EndWithResults(session) : 1;
                case "always-crash":
                    Heartbeat(session);
                    return 139;
                case "progress-crash":
                    if (count >= 13)
                    {
                        return FinishDone(session);
                    }

                    WriteRecorded(session, count);
                    Heartbeat(session);
                    return 139;
                default:
                    Console.Error.WriteLine("fake-unity: unknown FAKE_UNITY_CASE '" + fakeCase + "'");
                    return 70;
            }
        }

        /// <summary>The reason the fatal-with-reason case logs.</summary>
        private const string FatalReason = "test assembly not found: NoSuchTests";

        // The line the Editor logs when it stops, followed by the stack trace Unity adds to an error.
        private static int Fatal(string logFile)
        {
            File.AppendAllText(logFile, "[UniMutation] fatal: " + FatalReason + "\nUnityEngine.Debug:LogError (object)\n");
            return 4;
        }

        // The columns of the table the dry run writes, with the statuses Pending twice, CompileError and Ignored, and the worker's
        // response with the files that changed in no target.
        private static void WriteDryRun(string output, int outsideTargets)
        {
            Directory.CreateDirectory(output);
            IEnumerable<string> outside = Enumerable.Range(1, outsideTargets).Select(number => "\"Assets/Other/B" + number + ".cs\"");
            string folders = outsideTargets > 20 ? "{\"path\":\"Assets/Other\",\"files\":" + outsideTargets + "}" : "";
            File.WriteAllText(
                Path.Combine(output, "dry-run.json"),
                "{\"changes\":{\"outsideTargets\":[" + string.Join(",", outside) + "],\"outsideFolders\":[" + folders + "]}}");
            File.WriteAllLines(Path.Combine(output, "dry-run.tsv"), new[]
            {
                "id\trelativePath\tstartLine\tstartColumn\tmutatorName\toriginalText\treplacement\tcatalogStatus\toutcome\treportStatus\tstatusReason\tkilledByCount",
                "0\tAssets/A.cs\t1\t1\tArithmetic\ta + b\ta - b\tPending\t\t\t\t",
                "1\tAssets/A.cs\t2\t1\tEquality\ta < b\ta <= b\tPending\t\t\t\t",
                "2\tAssets/A.cs\t3\t1\tBlock\t{ }\t{}\tCompileError\t\t\tref return\t",
                "3\tAssets/A.cs\t4\t1\tString\t\"a\"\t\"\"\tIgnored\t\t\tstatic\t",
            });
        }

        private static string ValueAfter(string[] args, string name)
        {
            int index = Array.IndexOf(args, name);
            if (index < 0 || index + 1 >= args.Length)
            {
                return "";
            }

            return args[index + 1];
        }

        private static void Heartbeat(string session)
        {
            AskForMoreTime(session, 0);
        }

        // As the runner does when a test starts that has taken long without mutants.
        private static void AskForMoreTime(string session, int seconds)
        {
            File.WriteAllText(Path.Combine(session, "heartbeat"), seconds.ToString());
        }

        // The runner asks for a new Editor after some mutants, as it does when a mutant leaves the Editor in a bad state.
        private static int EndWithResults(string session)
        {
            WriteRecorded(session, 5);
            Heartbeat(session);
            return 8;
        }

        // The same shape SessionStore writes: one line, no space after the colons.
        private static void WriteRecorded(string session, int recorded)
        {
            File.WriteAllText(
                Path.Combine(session, "state.json"),
                "{\"schemaVersion\":1,\"phase\":\"Running\",\"recorded\":" + recorded + ",\"currentId\":-2}");
        }

        // As the Editor ends that has done what it was launched for. A dry run has no session but writes its table.
        private static int Finish(string session, string[] args)
        {
            if (Array.IndexOf(args, "-uniMutationDryRun") < 0)
            {
                return FinishDone(session);
            }

            WriteDryRun(ValueAfter(args, "-uniMutationOutput"), 0);
            return 0;
        }

        private static int FinishDone(string session)
        {
            Heartbeat(session);
            File.WriteAllText(Path.Combine(session, "done"), "");
            return 0;
        }

        private static void StartChild(string session, string role)
        {
            using Process child = Process.Start(Environment.ProcessPath!, role);
            File.WriteAllText(Path.Combine(session, "child-pid"), child.Id + "\n");
        }

        private static void HoldMemory()
        {
            // Every page is written, or the memory is reserved without counting in what the watchdog reads.
            byte[] block = new byte[512 * 1024 * 1024];
            for (int i = 0; i < block.Length; i += 4096)
            {
                block[i] = 1;
            }

            Thread.Sleep(Hang);
            GC.KeepAlive(block);
        }

        private static void LockMessage(string logFile)
        {
            File.WriteAllText(
                logFile,
                "Aborting batchmode due to fatal error: It looks like another Unity instance is running with this project open.\n");
        }
    }
}
