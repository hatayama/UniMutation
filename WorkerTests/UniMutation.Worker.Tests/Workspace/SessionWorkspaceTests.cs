using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Shouldly;
using UniMutation.Worker.Generation;
using UniMutation.Worker.Protocol;
using UniMutation.Worker.Workspace;

namespace UniMutation.Worker.Tests.Workspace
{
    [TestClass]
    public class SessionWorkspaceTests
    {
        private const string MutatedText = "class A { int M(int a) { return a - 1; } }";
        private const string SwitchText = "namespace UniMutation.Generated { }";
        private const string EditedText = "class A { int M(int a) { return 42; } }";

        // A UTF-8 file with a byte order mark and CRLF line breaks, so a round trip must restore the exact bytes.
        private static readonly byte[] OriginalBytes =
            new UTF8Encoding(true).GetPreamble().Concat(Encoding.UTF8.GetBytes("class A\r\n{\r\n    int M(int a) { return a + 1; }\r\n}\r\n")).ToArray();

        private string root = "";
        private string sessionDirectory = "";
        private string manifestPath = "";
        private string sourcePath = "";
        private string otherSourcePath = "";
        private string switchPath = "";

        [TestInitialize]
        public void SetUp()
        {
            root = Path.Combine(Path.GetTempPath(), "unimutation-tests-" + Guid.NewGuid().ToString("N"));
            string target = Path.Combine(root, "Assets", "Target");
            Directory.CreateDirectory(target);
            sessionDirectory = Path.Combine(root, "Library", "UniMutation", "session");
            manifestPath = Path.Combine(sessionDirectory, "manifest.json");
            sourcePath = Path.Combine(target, "A.cs");
            otherSourcePath = Path.Combine(target, "B.cs");
            switchPath = Path.Combine(target, SwitchSource.FileName);
            File.WriteAllBytes(sourcePath, OriginalBytes);
            File.WriteAllBytes(otherSourcePath, OriginalBytes);
        }

        [TestCleanup]
        public void TearDown()
        {
            Directory.Delete(root, true);
        }

        /// <summary>
        /// Applying then restoring gives back the exact original bytes (byte order mark and CRLF included), removes the
        /// created switch and its .meta, and removes the manifest and the backups.
        /// </summary>
        [TestMethod]
        public void Apply_ThenRestore_RoundTripsBytes()
        {
            SessionWorkspace.Apply(sessionDirectory, Result(sourcePath));

            File.ReadAllBytes(sourcePath).ShouldBe(Encoding.UTF8.GetBytes(MutatedText));
            File.ReadAllText(switchPath).ShouldBe(SwitchText);
            ReadManifest().Status.ShouldBe("Applied");
            File.WriteAllText(switchPath + ".meta", "imported by Unity");

            RestoreResult result = SessionWorkspace.Restore(manifestPath);

            result.Outcome.ShouldBe(RestoreOutcome.Restored);
            File.ReadAllBytes(sourcePath).ShouldBe(OriginalBytes);
            File.Exists(switchPath).ShouldBeFalse();
            File.Exists(switchPath + ".meta").ShouldBeFalse();
            File.Exists(manifestPath).ShouldBeFalse();
            Directory.Exists(Path.Combine(sessionDirectory, "backup")).ShouldBeFalse();
        }

        /// <summary>
        /// The manifest lists every rewritten source with its backup and both hashes, and the created switch.
        /// </summary>
        [TestMethod]
        public void Apply_WritesManifestEntries()
        {
            SessionWorkspace.Apply(sessionDirectory, Result(otherSourcePath, sourcePath));

            WorkspaceManifest manifest = ReadManifest();
            manifest.Version.ShouldBe(1);
            manifest.Entries.Select(entry => entry.Path).ShouldBe(new[] { sourcePath, otherSourcePath, switchPath });
            ManifestEntry modified = manifest.Entries[0];
            modified.Kind.ShouldBe("Modified");
            File.ReadAllBytes(modified.BackupPath).ShouldBe(OriginalBytes);
            modified.OriginalSha256.ShouldBe(ContentHash.Sha256Hex(OriginalBytes));
            modified.MutatedSha256.ShouldBe(ContentHash.Sha256Hex(Encoding.UTF8.GetBytes(MutatedText)));
            ManifestEntry created = manifest.Entries[2];
            created.Kind.ShouldBe("Created");
            created.BackupPath.ShouldBe("");
            created.OriginalSha256.ShouldBe("");
            created.MutatedSha256.ShouldBe(ContentHash.Sha256Hex(Encoding.UTF8.GetBytes(SwitchText)));
        }

        /// <summary>
        /// When Apply dies after writing some sources, the manifest is already there as Applying, so a restore brings
        /// every file back: the written one, the one that failed and the switch that was never written.
        /// </summary>
        [TestMethod]
        public void Apply_FailsMidWrite_RestoreBringsBackEverything()
        {
            GenerationResult result = Result(sourcePath, otherSourcePath);
            File.SetAttributes(otherSourcePath, FileAttributes.ReadOnly);
            try
            {
                Should.Throw<UnauthorizedAccessException>(() => SessionWorkspace.Apply(sessionDirectory, result));
            }
            finally
            {
                File.SetAttributes(otherSourcePath, FileAttributes.Normal);
            }

            ReadManifest().Status.ShouldBe("Applying");
            File.ReadAllText(sourcePath).ShouldBe(MutatedText);

            SessionWorkspace.Restore(manifestPath).Outcome.ShouldBe(RestoreOutcome.Restored);
            File.ReadAllBytes(sourcePath).ShouldBe(OriginalBytes);
            File.ReadAllBytes(otherSourcePath).ShouldBe(OriginalBytes);
            File.Exists(switchPath).ShouldBeFalse();
        }

        /// <summary>
        /// A manifest left by an earlier session means its files are not restored yet, so nothing is written.
        /// </summary>
        [TestMethod]
        public void Apply_ManifestExists_Throws()
        {
            Directory.CreateDirectory(sessionDirectory);
            File.WriteAllText(manifestPath, "{}");

            Should.Throw<ManifestExistsException>(() => SessionWorkspace.Apply(sessionDirectory, Result(sourcePath)));

            AssertNothingWritten();
            File.ReadAllText(manifestPath).ShouldBe("{}");
        }

        /// <summary>
        /// A switch file that is already there is not overwritten, and nothing is written.
        /// </summary>
        [TestMethod]
        public void Apply_SwitchFileExists_Throws()
        {
            File.WriteAllText(switchPath, "// left over");

            Should.Throw<InvalidRequestException>(() => SessionWorkspace.Apply(sessionDirectory, Result(sourcePath)));

            File.ReadAllBytes(sourcePath).ShouldBe(OriginalBytes);
            File.ReadAllText(switchPath).ShouldBe("// left over");
            Directory.Exists(sessionDirectory).ShouldBeFalse();
        }

        /// <summary>
        /// A source edited after the generation would be overwritten with mutants of its old text, so nothing is
        /// written. The check covers every file before the first write.
        /// </summary>
        [TestMethod]
        public void Apply_SourceChangedAfterGeneration_Throws()
        {
            GenerationResult result = Result(sourcePath, otherSourcePath);
            File.WriteAllText(otherSourcePath, EditedText);

            Should.Throw<InvalidRequestException>(() => SessionWorkspace.Apply(sessionDirectory, result));

            File.ReadAllBytes(sourcePath).ShouldBe(OriginalBytes);
            File.Exists(switchPath).ShouldBeFalse();
            Directory.Exists(sessionDirectory).ShouldBeFalse();
        }

        /// <summary>
        /// Without a manifest there is nothing to restore and nothing is touched.
        /// </summary>
        [TestMethod]
        public void Restore_NoManifest_ReturnsNothingToRestore()
        {
            SessionWorkspace.Restore(manifestPath).Outcome.ShouldBe(RestoreOutcome.NothingToRestore);
            File.ReadAllBytes(sourcePath).ShouldBe(OriginalBytes);
        }

        /// <summary>
        /// A manifest path that is not absolute cannot be told apart from a missing manifest, so it is rejected instead
        /// of reporting that there was nothing to restore.
        /// </summary>
        [TestMethod]
        [DataRow("")]
        [DataRow("Library/UniMutation/session/manifest.json")]
        public void Restore_PathNotAbsolute_Throws(string path)
        {
            ApplyThenSetStatus("Applied");

            Should.Throw<InvalidRequestException>(() => SessionWorkspace.Restore(path));

            AssertUntouchedAfterRejectedRestore();
        }

        /// <summary>
        /// While applying, a source that still has its original bytes was not written yet and is left alone; its backup
        /// is not even needed.
        /// </summary>
        [TestMethod]
        public void Restore_ApplyingModifiedOriginal_LeavesFile()
        {
            ApplyThenSetStatus("Applying");
            File.WriteAllBytes(sourcePath, OriginalBytes);
            File.Delete(ReadManifest().Entries[0].BackupPath);

            SessionWorkspace.Restore(manifestPath).Outcome.ShouldBe(RestoreOutcome.Restored);
            File.ReadAllBytes(sourcePath).ShouldBe(OriginalBytes);
        }

        /// <summary>
        /// While applying, a source may hold the mutants, a half-written text or nothing at all; whatever it holds, the
        /// backup is copied back, since nobody else edits the project during the write.
        /// </summary>
        [TestMethod]
        [DataRow("mutated")]
        [DataRow("partial")]
        [DataRow("missing")]
        public void Restore_ApplyingModifiedPartial_CopiesBackup(string state)
        {
            ApplyThenSetStatus("Applying");
            SetSource(state);

            SessionWorkspace.Restore(manifestPath).Outcome.ShouldBe(RestoreOutcome.Restored);
            File.ReadAllBytes(sourcePath).ShouldBe(OriginalBytes);
        }

        /// <summary>
        /// While applying, a switch that was not written yet only leaves a possible .meta to remove.
        /// </summary>
        [TestMethod]
        public void Restore_ApplyingCreatedMissing_DeletesMeta()
        {
            ApplyThenSetStatus("Applying");
            File.Delete(switchPath);
            File.WriteAllText(switchPath + ".meta", "meta");

            SessionWorkspace.Restore(manifestPath).Outcome.ShouldBe(RestoreOutcome.Restored);
            File.Exists(switchPath + ".meta").ShouldBeFalse();
        }

        /// <summary>
        /// While applying, a half-written switch is removed with its .meta.
        /// </summary>
        [TestMethod]
        public void Restore_ApplyingCreatedPartial_DeletesFile()
        {
            ApplyThenSetStatus("Applying");
            File.WriteAllText(switchPath, "namespace UniMutation.Gen");
            File.WriteAllText(switchPath + ".meta", "meta");

            SessionWorkspace.Restore(manifestPath).Outcome.ShouldBe(RestoreOutcome.Restored);
            File.Exists(switchPath).ShouldBeFalse();
            File.Exists(switchPath + ".meta").ShouldBeFalse();
        }

        /// <summary>
        /// After applying, a source that already has its original bytes is left alone; its backup is not needed.
        /// </summary>
        [TestMethod]
        public void Restore_AppliedModifiedOriginal_LeavesFile()
        {
            ApplyThenSetStatus("Applied");
            File.WriteAllBytes(sourcePath, OriginalBytes);
            File.Delete(ReadManifest().Entries[0].BackupPath);

            SessionWorkspace.Restore(manifestPath).Outcome.ShouldBe(RestoreOutcome.Restored);
            File.ReadAllBytes(sourcePath).ShouldBe(OriginalBytes);
        }

        /// <summary>
        /// After applying, a source that holds the mutants gets its backup back.
        /// </summary>
        [TestMethod]
        public void Restore_AppliedModifiedMutated_CopiesBackup()
        {
            ApplyThenSetStatus("Applied");

            SessionWorkspace.Restore(manifestPath).Outcome.ShouldBe(RestoreOutcome.Restored);
            File.ReadAllBytes(sourcePath).ShouldBe(OriginalBytes);
        }

        /// <summary>
        /// After applying, a source that was deleted gets its backup back.
        /// </summary>
        [TestMethod]
        public void Restore_AppliedModifiedMissing_CopiesBackup()
        {
            ApplyThenSetStatus("Applied");
            File.Delete(sourcePath);

            SessionWorkspace.Restore(manifestPath).Outcome.ShouldBe(RestoreOutcome.Restored);
            File.ReadAllBytes(sourcePath).ShouldBe(OriginalBytes);
        }

        /// <summary>
        /// After applying, a source someone edited is neither the original nor the mutants. Copying the backup would
        /// lose the edit, so it is reported with its backup and left alone, and the manifest stays.
        /// </summary>
        [TestMethod]
        public void Restore_AppliedModifiedEdited_ReportsConflict()
        {
            ApplyThenSetStatus("Applied");
            File.WriteAllText(sourcePath, EditedText);
            string backupPath = ReadManifest().Entries[0].BackupPath;

            RestoreResult result = SessionWorkspace.Restore(manifestPath);

            result.Outcome.ShouldBe(RestoreOutcome.Conflict);
            result.Conflicts.Single().Path.ShouldBe(sourcePath);
            result.Conflicts.Single().BackupPath.ShouldBe(backupPath);
            File.ReadAllText(sourcePath).ShouldBe(EditedText);
            File.Exists(manifestPath).ShouldBeTrue();
            File.ReadAllBytes(backupPath).ShouldBe(OriginalBytes);
        }

        /// <summary>
        /// After applying, a switch that is gone only leaves a possible .meta to remove.
        /// </summary>
        [TestMethod]
        public void Restore_AppliedCreatedMissing_DeletesMeta()
        {
            ApplyThenSetStatus("Applied");
            File.Delete(switchPath);
            File.WriteAllText(switchPath + ".meta", "meta");

            SessionWorkspace.Restore(manifestPath).Outcome.ShouldBe(RestoreOutcome.Restored);
            File.Exists(switchPath + ".meta").ShouldBeFalse();
        }

        /// <summary>
        /// After applying, the switch as it was written is removed with its .meta.
        /// </summary>
        [TestMethod]
        public void Restore_AppliedCreatedMutated_DeletesFileAndMeta()
        {
            ApplyThenSetStatus("Applied");
            File.WriteAllText(switchPath + ".meta", "meta");

            SessionWorkspace.Restore(manifestPath).Outcome.ShouldBe(RestoreOutcome.Restored);
            File.Exists(switchPath).ShouldBeFalse();
            File.Exists(switchPath + ".meta").ShouldBeFalse();
        }

        /// <summary>
        /// After applying, a switch file with other contents is not ours to delete: it is reported and left alone.
        /// </summary>
        [TestMethod]
        public void Restore_AppliedCreatedEdited_ReportsConflict()
        {
            ApplyThenSetStatus("Applied");
            File.WriteAllText(switchPath, "// someone else's file");
            File.WriteAllText(switchPath + ".meta", "meta");

            RestoreResult result = SessionWorkspace.Restore(manifestPath);

            result.Outcome.ShouldBe(RestoreOutcome.Conflict);
            result.Conflicts.Single().Path.ShouldBe(switchPath);
            result.Conflicts.Single().BackupPath.ShouldBe("");
            File.ReadAllText(switchPath).ShouldBe("// someone else's file");
            File.Exists(switchPath + ".meta").ShouldBeTrue();
            File.Exists(manifestPath).ShouldBeTrue();
        }

        /// <summary>
        /// One conflict does not stop the rest: the other files are restored, and the manifest and backups stay so the
        /// conflicting file can still be restored by hand.
        /// </summary>
        [TestMethod]
        public void Restore_MixedConflict_RestoresOthersAndKeepsManifest()
        {
            SessionWorkspace.Apply(sessionDirectory, Result(sourcePath, otherSourcePath));
            File.WriteAllText(otherSourcePath, EditedText);

            RestoreResult result = SessionWorkspace.Restore(manifestPath);

            result.Outcome.ShouldBe(RestoreOutcome.Conflict);
            result.Conflicts.Select(conflict => conflict.Path).ShouldBe(new[] { otherSourcePath });
            File.ReadAllBytes(sourcePath).ShouldBe(OriginalBytes);
            File.Exists(switchPath).ShouldBeFalse();
            File.ReadAllText(otherSourcePath).ShouldBe(EditedText);
            File.Exists(manifestPath).ShouldBeTrue();
            File.ReadAllBytes(ReadManifest().Entries[1].BackupPath).ShouldBe(OriginalBytes);
        }

        /// <summary>
        /// A source that needs its backup while the backup is gone cannot be restored: it is reported and left alone,
        /// and the manifest stays.
        /// </summary>
        [TestMethod]
        [DataRow("Applying")]
        [DataRow("Applied")]
        public void Restore_BackupMissing_ReportsConflict(string status)
        {
            ApplyThenSetStatus(status);
            File.Delete(ReadManifest().Entries[0].BackupPath);

            RestoreResult result = SessionWorkspace.Restore(manifestPath);

            result.Outcome.ShouldBe(RestoreOutcome.Conflict);
            result.Conflicts.Single().Path.ShouldBe(sourcePath);
            File.ReadAllText(sourcePath).ShouldBe(MutatedText);
            File.Exists(manifestPath).ShouldBeTrue();
        }

        /// <summary>
        /// A backup that no longer holds the original bytes would restore the wrong content, so the file is reported
        /// and left alone.
        /// </summary>
        [TestMethod]
        public void Restore_BackupNotOriginal_ReportsConflict()
        {
            ApplyThenSetStatus("Applied");
            File.WriteAllText(ReadManifest().Entries[0].BackupPath, EditedText);

            RestoreResult result = SessionWorkspace.Restore(manifestPath);

            result.Outcome.ShouldBe(RestoreOutcome.Conflict);
            result.Conflicts.Single().Path.ShouldBe(sourcePath);
            File.ReadAllText(sourcePath).ShouldBe(MutatedText);
        }

        /// <summary>
        /// A manifest that is not JSON is rejected before any file is touched, and it stays with the backups.
        /// </summary>
        [TestMethod]
        public void Restore_UnreadableManifest_ThrowsWithoutTouching()
        {
            ApplyThenSetStatus("Applied");
            File.WriteAllText(manifestPath, "{ not json");

            Should.Throw<InvalidManifestException>(() => SessionWorkspace.Restore(manifestPath));

            AssertUntouchedAfterRejectedRestore();
            File.ReadAllText(manifestPath).ShouldBe("{ not json");
        }

        /// <summary>
        /// A manifest of another format version is rejected before any file is touched.
        /// </summary>
        [TestMethod]
        public void Restore_UnknownVersion_ThrowsWithoutTouching()
        {
            WorkspaceManifest manifest = ApplyThenSetStatus("Applied");
            manifest.Version = 2;
            ProtocolJson.Write(manifestPath, manifest);

            Should.Throw<InvalidManifestException>(() => SessionWorkspace.Restore(manifestPath));

            AssertUntouchedAfterRejectedRestore();
        }

        /// <summary>
        /// A manifest with an unknown status is rejected before any entry is processed.
        /// </summary>
        [TestMethod]
        public void Restore_UnknownStatus_ThrowsWithoutTouching()
        {
            ApplyThenSetStatus("Restoring");

            Should.Throw<InvalidManifestException>(() => SessionWorkspace.Restore(manifestPath));

            AssertUntouchedAfterRejectedRestore();
        }

        /// <summary>
        /// An unknown kind on a later entry rejects the whole manifest before the valid entries before it are restored.
        /// </summary>
        [TestMethod]
        public void Restore_UnknownKind_ThrowsWithoutTouching()
        {
            WorkspaceManifest manifest = ApplyThenSetStatus("Applied");
            manifest.Entries[1].Kind = "Moved";
            ProtocolJson.Write(manifestPath, manifest);

            Should.Throw<InvalidManifestException>(() => SessionWorkspace.Restore(manifestPath));

            AssertUntouchedAfterRejectedRestore();
        }

        /// <summary>
        /// A manifest whose entry list is missing or empty (Apply always records at least the switch), or whose entry
        /// lacks a path or a rewritten source's backup or original hash, is rejected before any file is touched.
        /// </summary>
        [TestMethod]
        [DataRow("{\"version\":1,\"status\":\"Applied\",\"entries\":null}")]
        [DataRow("{\"version\":1,\"status\":\"Applied\",\"entries\":[]}")]
        [DataRow("{\"version\":1,\"status\":\"Applied\"}")]
        [DataRow("{\"version\":1,\"status\":\"Applied\",\"entries\":[{\"path\":\"\",\"kind\":\"Created\",\"backupPath\":\"\",\"originalSha256\":\"\",\"mutatedSha256\":\"00\"}]}")]
        [DataRow("{\"version\":1,\"status\":\"Applied\",\"entries\":[{\"path\":\"/p/A.cs\",\"kind\":\"Modified\",\"backupPath\":\"\",\"originalSha256\":\"00\",\"mutatedSha256\":\"00\"}]}")]
        [DataRow("{\"version\":1,\"status\":\"Applied\",\"entries\":[{\"path\":\"/p/A.cs\",\"kind\":\"Modified\",\"backupPath\":\"/p/0000.bak\",\"originalSha256\":null,\"mutatedSha256\":\"00\"}]}")]
        public void Restore_IncompleteManifest_ThrowsWithoutTouching(string json)
        {
            ApplyThenSetStatus("Applied");
            File.WriteAllText(manifestPath, json);

            Should.Throw<InvalidManifestException>(() => SessionWorkspace.Restore(manifestPath));

            AssertUntouchedAfterRejectedRestore();
        }

        private GenerationResult Result(params string[] modifiedPaths)
        {
            List<ModifiedFile> modified = modifiedPaths
                .Select(path => new ModifiedFile(path, ContentHash.Sha256Hex(File.ReadAllBytes(path)), MutatedText))
                .ToList();
            GeneratedSwitch[] switches = { new GeneratedSwitch("Target", "UniMutation.Generated.MutantSwitch", switchPath, SwitchText) };
            return new GenerationResult(new List<MutantRecord>(), modified, switches, Array.Empty<string>(), Array.Empty<string>(), new MissedRecord());
        }

        // Applies one source and the switch, then rewrites the manifest with the given status.
        private WorkspaceManifest ApplyThenSetStatus(string status)
        {
            SessionWorkspace.Apply(sessionDirectory, Result(sourcePath));
            WorkspaceManifest manifest = ReadManifest();
            manifest.Status = status;
            ProtocolJson.Write(manifestPath, manifest);
            return manifest;
        }

        private WorkspaceManifest ReadManifest()
        {
            return ProtocolJson.Read<WorkspaceManifest>(manifestPath);
        }

        private void SetSource(string state)
        {
            switch (state)
            {
                case "mutated":
                    File.WriteAllText(sourcePath, MutatedText);
                    return;
                case "partial":
                    File.WriteAllText(sourcePath, "class A { int M(int a) { re");
                    return;
                case "missing":
                    File.Delete(sourcePath);
                    return;
                default:
                    throw new ArgumentException("Unknown state: " + state);
            }
        }

        private void AssertNothingWritten()
        {
            File.ReadAllBytes(sourcePath).ShouldBe(OriginalBytes);
            File.Exists(switchPath).ShouldBeFalse();
            Directory.Exists(Path.Combine(sessionDirectory, "backup")).ShouldBeFalse();
        }

        private void AssertUntouchedAfterRejectedRestore()
        {
            File.ReadAllText(sourcePath).ShouldBe(MutatedText);
            File.ReadAllText(switchPath).ShouldBe(SwitchText);
            File.Exists(manifestPath).ShouldBeTrue();
            File.Exists(Path.Combine(sessionDirectory, "backup", "0000.bak")).ShouldBeTrue();
        }
    }
}
