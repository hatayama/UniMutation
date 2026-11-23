using System;

namespace UniMutation.Worker.Workspace
{
    /// <summary>
    /// What a session changed in the project, written next to the backups so the changes can be undone even after a
    /// crash. Read again by a later process, so its shape is a file format.
    /// </summary>
    internal sealed class WorkspaceManifest
    {
        public const int CurrentVersion = 1;

        /// <summary>Written before the first file is touched: any file may be original, half-written or mutated.</summary>
        public const string Applying = "Applying";

        /// <summary>Written after every file was written: each file is mutated unless someone changed it since.</summary>
        public const string Applied = "Applied";

        public int Version { get; set; }

        public string Status { get; set; } = "";

        public ManifestEntry[] Entries { get; set; } = Array.Empty<ManifestEntry>();
    }
}
