using System;
using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace UniMutation.Launcher
{
    /// <summary>
    /// The package whose entry script started this launcher. Unity installs another version only when it opens the project, and
    /// until then the scripts of the old one are still there to be run.
    /// </summary>
    internal sealed class PackageInUse
    {
        // Unity 2022 names the folder of a git package after the start of its commit, this long. Unity 6 takes a longer part of a
        // hash of the content, which the lock file does not hold.
        private const int CommitLength = 10;

        // Only the releases of this repository are known to have the version of the package as their tag.
        private static readonly Regex ReleaseUrl = new Regex(
            @"/hatayama/UniMutation(\.git)?(\?[^#]*)?#v(?<version>\d+\.\d+\.\d+)$", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

        private readonly string folder;
        private readonly string name;

        /// <param name="folder">The folder of the package, or empty when it is not known.</param>
        public PackageInUse(string folder)
        {
            this.folder = Path.TrimEndingDirectorySeparator(folder);
            using JsonDocument? package = folder.Length == 0 ? null : Read(Path.Combine(folder, "package.json"));
            name = Text(package?.RootElement, "name");
            Version = Text(package?.RootElement, "version");
        }

        /// <summary>
        /// The version of the package, or empty when it is not known.
        /// </summary>
        public string Version { get; }

        /// <summary>
        /// The package that the entry script has named, if one has.
        /// </summary>
        public static PackageInUse FromEnvironment()
        {
            return new PackageInUse(Environment.GetEnvironmentVariable("UNIMUTATION_PACKAGE") ?? "");
        }

        /// <summary>
        /// Says what to do when the project asks for another version of the package than this one, or returns null when it does
        /// not, or when nothing tells for sure.
        /// </summary>
        public string? Outdated(string projectRoot)
        {
            string cache = Path.Combine(Path.GetFullPath(projectRoot), "Library", "PackageCache");
            if (name.Length == 0 || !string.Equals(Path.GetDirectoryName(folder), cache, StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            using JsonDocument? manifest = Read(Path.Combine(projectRoot, "Packages", "manifest.json"));
            using JsonDocument? lockFile = Read(Path.Combine(projectRoot, "Packages", "packages-lock.json"));
            string wanted = Text(Property(manifest?.RootElement, "dependencies"), name);
            JsonElement? locked = Property(Property(lockFile?.RootElement, "dependencies"), name);
            string resolved = Text(locked, "version");
            if (wanted.Length == 0 || Text(locked, "source") != "git")
            {
                return null;
            }

            // Unity copies what the manifest asks for to the lock file when it resolves it.
            if (wanted == resolved && !IsOtherCommit(Text(locked, "hash")) && !IsOtherRelease(resolved))
            {
                return null;
            }

            return "this is UniMutation " + Version + ", but the project asks for " + wanted + ", which Unity has not installed yet. "
                + "Open the project in Unity once (with -batchmode -quit is enough) and run the script of the new version, "
                + "which is in another folder of Library/PackageCache";
        }

        private bool IsOtherCommit(string commit)
        {
            string inUse = folder.Substring(folder.LastIndexOf('@') + 1);
            return inUse.Length == CommitLength && commit.Length > 0 && !commit.StartsWith(inUse, StringComparison.Ordinal);
        }

        private bool IsOtherRelease(string url)
        {
            Match release = ReleaseUrl.Match(url);
            return release.Success && release.Groups["version"].Value != Version;
        }

        // Null for a file that is missing or that is no JSON. Unity complains about those itself.
        private static JsonDocument? Read(string path)
        {
            if (!File.Exists(path))
            {
                return null;
            }

            try
            {
                return JsonDocument.Parse(File.ReadAllText(path));
            }
            catch (JsonException)
            {
                return null;
            }
        }

        private static JsonElement? Property(JsonElement? parent, string property)
        {
            return parent is JsonElement element && element.ValueKind == JsonValueKind.Object && element.TryGetProperty(property, out JsonElement value)
                ? value
                : null;
        }

        private static string Text(JsonElement? parent, string property)
        {
            return Property(parent, property) is JsonElement value && value.ValueKind == JsonValueKind.String ? value.GetString()! : "";
        }
    }
}
