using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using UniMutation.Worker.Generation;
using UniMutation.Worker.Protocol;

namespace UniMutation.Worker.Workspace
{
    /// <summary>
    /// Writes a generation's mutants into the project and undoes it. Every change is recorded in a manifest with
    /// backups before the first file is touched, so the project can be restored after a crash at any point.
    /// </summary>
    internal static class SessionWorkspace
    {
        private const string ManifestFileName = "manifest.json";
        private const string BackupDirectoryName = "backup";

        // Unity skips files ending in .tmp, so a restore interrupted mid-copy never leaves a file it imports.
        private const string TemporarySuffix = ".unimutation.tmp";

        private static readonly Encoding Utf8WithoutBom = new UTF8Encoding(false);

        /// <summary>
        /// Checks that no earlier session in <paramref name="sessionDirectory"/> is waiting to be restored. A pending
        /// session means the sources hold its mutants, so nothing new may be generated from them or written over them.
        /// </summary>
        /// <exception cref="ManifestExistsException">An earlier session has not been restored.</exception>
        /// <exception cref="InvalidRequestException">The session folder is not an absolute path.</exception>
        public static void EnsureRestored(string sessionDirectory)
        {
            if (!Path.IsPathFullyQualified(sessionDirectory))
            {
                throw new InvalidRequestException("The session folder is not an absolute path: '" + sessionDirectory + "'.");
            }

            string manifestPath = Path.Combine(sessionDirectory, ManifestFileName);
            if (File.Exists(manifestPath))
            {
                throw new ManifestExistsException("The manifest of an earlier session must be restored first: " + manifestPath);
            }
        }

        /// <summary>
        /// Backs up the sources in <paramref name="result"/>, records them in the session's manifest, then writes the
        /// mutated sources and the switches. Nothing is written when a check fails.
        /// </summary>
        /// <exception cref="ManifestExistsException">An earlier session has not been restored.</exception>
        /// <exception cref="InvalidRequestException">The session folder is not absolute, a source changed after the
        /// generation, or a switch file already exists.</exception>
        public static void Apply(string sessionDirectory, GenerationResult result)
        {
            EnsureRestored(sessionDirectory);
            string manifestPath = Path.Combine(sessionDirectory, ManifestFileName);

            List<ModifiedFile> files = result.ModifiedFiles.OrderBy(file => file.Path, StringComparer.Ordinal).ToList();
            // The backups are written from the bytes that were checked, so a backup is exactly what the hash vouches for.
            List<byte[]> originals = files.Select(ReadUnchanged).ToList();
            GeneratedSwitch? leftOver = result.Switches.FirstOrDefault(added => File.Exists(added.Path));
            if (leftOver != null)
            {
                throw new InvalidRequestException("The switch file already exists: " + leftOver.Path);
            }

            string backupDirectory = Path.Combine(sessionDirectory, BackupDirectoryName);
            Directory.CreateDirectory(backupDirectory);
            List<ManifestEntry> entries = new List<ManifestEntry>();
            List<byte[]> mutated = new List<byte[]>();
            for (int index = 0; index < files.Count; index++)
            {
                string backupPath = Path.Combine(backupDirectory, index.ToString("D4") + ".bak");
                File.WriteAllBytes(backupPath, originals[index]);
                mutated.Add(Utf8WithoutBom.GetBytes(files[index].NewText));
                entries.Add(new ManifestEntry
                {
                    Path = files[index].Path,
                    Kind = ManifestEntry.Modified,
                    BackupPath = backupPath,
                    OriginalSha256 = files[index].OriginalSha256,
                    MutatedSha256 = ContentHash.Sha256Hex(mutated[index]),
                });
            }

            List<byte[]> switchBytes = result.Switches.Select(added => Utf8WithoutBom.GetBytes(added.Text)).ToList();
            entries.AddRange(result.Switches.Select((added, index) => new ManifestEntry
            {
                Path = added.Path,
                Kind = ManifestEntry.Created,
                MutatedSha256 = ContentHash.Sha256Hex(switchBytes[index]),
            }));

            WriteManifest(manifestPath, WorkspaceManifest.Applying, entries);
            for (int index = 0; index < files.Count; index++)
            {
                File.WriteAllBytes(files[index].Path, mutated[index]);
            }

            for (int index = 0; index < switchBytes.Count; index++)
            {
                File.WriteAllBytes(result.Switches[index].Path, switchBytes[index]);
            }

            WriteManifest(manifestPath, WorkspaceManifest.Applied, entries);
        }

        /// <summary>
        /// Puts every file recorded in the manifest back as it was before <see cref="Apply"/>. A file someone changed
        /// since is left alone and reported; the others are still restored. The manifest and backups are removed only
        /// when nothing was left alone, so a conflict can be resolved and restored again.
        /// </summary>
        /// <exception cref="InvalidRequestException">The manifest path is not absolute; no file is touched.</exception>
        /// <exception cref="InvalidManifestException">The manifest is unreadable, of another version, or incomplete;
        /// no file is touched.</exception>
        public static RestoreResult Restore(string manifestPath)
        {
            // A relative or empty path cannot be told apart from a missing manifest, and "nothing to restore" would
            // then hide a session that is still applied.
            if (!Path.IsPathFullyQualified(manifestPath))
            {
                throw new InvalidRequestException("The manifest path is not an absolute path: '" + manifestPath + "'.");
            }

            if (!File.Exists(manifestPath))
            {
                return RestoreResult.NothingToRestore();
            }

            WorkspaceManifest manifest = ReadManifest(manifestPath);
            bool applying = manifest.Status == WorkspaceManifest.Applying;
            List<RestoreConflict> conflicts = new List<RestoreConflict>();
            foreach (ManifestEntry entry in manifest.Entries)
            {
                bool restored = entry.Kind == ManifestEntry.Modified
                    ? RestoreModified(entry, applying)
                    : RestoreCreated(entry, applying);
                if (!restored)
                {
                    conflicts.Add(new RestoreConflict(entry.Path, entry.BackupPath));
                }
            }

            if (conflicts.Count > 0)
            {
                return RestoreResult.Conflict(conflicts);
            }

            // The manifest goes first: if the process dies in between, only unreferenced backups remain, which the
            // next Apply overwrites. The other order would leave a manifest without backups, and any later edit of a
            // restored file would then be reported as a conflict that no restore can resolve.
            File.Delete(manifestPath);
            string backupDirectory = Path.Combine(Path.GetDirectoryName(manifestPath)!, BackupDirectoryName);
            if (Directory.Exists(backupDirectory))
            {
                Directory.Delete(backupDirectory, true);
            }

            return RestoreResult.Restored();
        }

        /// <summary>
        /// Where each rewritten source's original bytes are while the session is applied: its backup, by the source's
        /// path. Empty when there is no manifest, since the sources then hold their original bytes.
        /// </summary>
        /// <exception cref="InvalidRequestException">The manifest path is not absolute.</exception>
        /// <exception cref="InvalidManifestException">The manifest is unreadable, of another version, or incomplete.</exception>
        public static IReadOnlyDictionary<string, string> BackupPaths(string manifestPath)
        {
            if (!Path.IsPathFullyQualified(manifestPath))
            {
                throw new InvalidRequestException("The manifest path is not an absolute path: '" + manifestPath + "'.");
            }

            if (!File.Exists(manifestPath))
            {
                return new Dictionary<string, string>();
            }

            return ReadManifest(manifestPath).Entries
                .Where(entry => entry.Kind == ManifestEntry.Modified)
                .ToDictionary(entry => entry.Path, entry => entry.BackupPath, StringComparer.Ordinal);
        }

        private static byte[] ReadUnchanged(ModifiedFile file)
        {
            if (!File.Exists(file.Path))
            {
                throw new InvalidRequestException("The source was deleted after the generation: " + file.Path);
            }

            byte[] bytes = File.ReadAllBytes(file.Path);
            if (ContentHash.Sha256Hex(bytes) != file.OriginalSha256)
            {
                throw new InvalidRequestException("The source changed after the generation: " + file.Path);
            }

            return bytes;
        }

        private static void WriteManifest(string manifestPath, string status, List<ManifestEntry> entries)
        {
            WorkspaceManifest manifest = new WorkspaceManifest
            {
                Version = WorkspaceManifest.CurrentVersion,
                Status = status,
                Entries = entries.ToArray(),
            };
            ProtocolJson.Write(manifestPath, manifest);
        }

        // Every entry is checked before the first one is restored, so a manifest that cannot be trusted touches nothing.
        private static WorkspaceManifest ReadManifest(string manifestPath)
        {
            WorkspaceManifest manifest;
            try
            {
                manifest = ProtocolJson.Read<WorkspaceManifest>(manifestPath);
            }
            catch (Exception exception) when (exception is JsonException || exception is InvalidDataException)
            {
                throw new InvalidManifestException(manifestPath + " cannot be read: " + exception.Message);
            }

            if (manifest.Version != WorkspaceManifest.CurrentVersion)
            {
                throw new InvalidManifestException(manifestPath + " has version " + manifest.Version + "; only version " +
                    WorkspaceManifest.CurrentVersion + " can be restored.");
            }

            if (manifest.Status != WorkspaceManifest.Applying && manifest.Status != WorkspaceManifest.Applied)
            {
                throw new InvalidManifestException(manifestPath + " has the unknown status '" + manifest.Status + "'.");
            }

            // Apply always records at least one switch it creates, so an empty list means the manifest lost its entries.
            if (manifest.Entries == null || manifest.Entries.Length == 0)
            {
                throw new InvalidManifestException(manifestPath + " has no entries.");
            }

            foreach (ManifestEntry entry in manifest.Entries)
            {
                if (entry == null || string.IsNullOrEmpty(entry.Path) || !Path.IsPathFullyQualified(entry.Path))
                {
                    throw new InvalidManifestException(manifestPath + " has an entry without an absolute path.");
                }

                if (entry.Kind != ManifestEntry.Modified && entry.Kind != ManifestEntry.Created)
                {
                    throw new InvalidManifestException(manifestPath + " has the unknown kind '" + entry.Kind + "' for " + entry.Path + ".");
                }

                // Without these a missing file would compare equal to an empty original and be taken as restored.
                if (entry.Kind == ManifestEntry.Modified &&
                    (string.IsNullOrEmpty(entry.BackupPath) || string.IsNullOrEmpty(entry.OriginalSha256)))
                {
                    throw new InvalidManifestException(manifestPath + " has no backup or original hash for " + entry.Path + ".");
                }
            }

            return manifest;
        }

        // Returns false when the file is left alone because restoring it could lose someone's change or is impossible.
        private static bool RestoreModified(ManifestEntry entry, bool applying)
        {
            string? current = CurrentSha256(entry.Path);
            if (current == entry.OriginalSha256)
            {
                return true;
            }

            // While applying, a file may be half-written, so whatever it holds is ours to replace; nobody else edits
            // the project then. Once applied, content other than the mutants is someone's edit.
            if (!applying && current != null && current != entry.MutatedSha256)
            {
                return false;
            }

            if (CurrentSha256(entry.BackupPath) != entry.OriginalSha256)
            {
                return false;
            }

            string temporaryPath = entry.Path + TemporarySuffix;
            Directory.CreateDirectory(Path.GetDirectoryName(entry.Path)!);
            File.Copy(entry.BackupPath, temporaryPath, true);
            File.Move(temporaryPath, entry.Path, true);
            return true;
        }

        // Unity writes a .meta next to every file it imports, so a created file takes its .meta with it.
        private static bool RestoreCreated(ManifestEntry entry, bool applying)
        {
            string? current = CurrentSha256(entry.Path);
            if (current != null)
            {
                if (!applying && current != entry.MutatedSha256)
                {
                    return false;
                }

                File.Delete(entry.Path);
            }

            File.Delete(entry.Path + ".meta");
            return true;
        }

        private static string? CurrentSha256(string path)
        {
            return File.Exists(path) ? ContentHash.Sha256Hex(File.ReadAllBytes(path)) : null;
        }
    }
}
