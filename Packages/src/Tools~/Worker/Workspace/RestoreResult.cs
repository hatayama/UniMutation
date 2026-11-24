using System;
using System.Collections.Generic;

namespace UniMutation.Worker.Workspace
{
    /// <summary>How a restore ended.</summary>
    internal enum RestoreOutcome
    {
        /// <summary>Every file is back as it was; the manifest and backups are gone.</summary>
        Restored,

        /// <summary>There was no manifest, so nothing was changed.</summary>
        NothingToRestore,

        /// <summary>Some files were left alone because someone changed them; the manifest and backups stay.</summary>
        Conflict,
    }

    /// <summary>A file a restore left alone, with the backup it would have been restored from (empty if none).</summary>
    internal sealed class RestoreConflict
    {
        public RestoreConflict(string path, string backupPath)
        {
            Path = path;
            BackupPath = backupPath;
        }

        public string Path { get; }

        public string BackupPath { get; }
    }

    /// <summary>
    /// The outcome of a restore and, only for <see cref="RestoreOutcome.Conflict"/>, the files it left alone.
    /// </summary>
    internal sealed class RestoreResult
    {
        private RestoreResult(RestoreOutcome outcome, IReadOnlyList<RestoreConflict> conflicts)
        {
            Outcome = outcome;
            Conflicts = conflicts;
        }

        public RestoreOutcome Outcome { get; }

        /// <summary>Empty unless the outcome is <see cref="RestoreOutcome.Conflict"/>.</summary>
        public IReadOnlyList<RestoreConflict> Conflicts { get; }

        public static RestoreResult Restored()
        {
            return new RestoreResult(RestoreOutcome.Restored, Array.Empty<RestoreConflict>());
        }

        public static RestoreResult NothingToRestore()
        {
            return new RestoreResult(RestoreOutcome.NothingToRestore, Array.Empty<RestoreConflict>());
        }

        public static RestoreResult Conflict(IReadOnlyList<RestoreConflict> conflicts)
        {
            if (conflicts.Count == 0)
            {
                throw new ArgumentException("A conflict needs at least one file.", nameof(conflicts));
            }

            return new RestoreResult(RestoreOutcome.Conflict, conflicts);
        }
    }
}
