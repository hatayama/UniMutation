using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using UniMutation.Worker.Protocol;

namespace UniMutation.Worker.Reporting
{
    /// <summary>
    /// Writes the mutants in the Stryker mutation testing report format (schema version 2), which the report viewer
    /// and other Stryker tools read.
    /// </summary>
    internal static class StrykerJsonReport
    {
        private const string StaticReason = "static context: evaluated once";

        /// <summary>
        /// Builds the report text. <paramref name="sources"/> maps each relative path to the file's original text.
        /// </summary>
        public static string Build(ReportInput input, IReadOnlyList<ReportedMutant> mutants, IReadOnlyDictionary<string, string> sources)
        {
            // Relaxed escaping keeps non-ASCII source text readable; the HTML report escapes what a page needs.
            JsonWriterOptions options = new JsonWriterOptions { Indented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
            using MemoryStream stream = new MemoryStream();
            using (Utf8JsonWriter writer = new Utf8JsonWriter(stream, options))
            {
                writer.WriteStartObject();
                writer.WriteString("schemaVersion", "2");
                writer.WriteStartObject("thresholds");
                writer.WriteNumber("high", 80);
                writer.WriteNumber("low", 60);
                writer.WriteEndObject();
                writer.WriteString("projectRoot", input.ProjectRoot);
                WriteFiles(writer, mutants, sources);
                WriteTestFiles(writer, input.Tests);
                writer.WriteStartObject("framework");
                writer.WriteString("name", "UniMutation");
                writer.WriteString("version", input.FrameworkVersion);
                writer.WriteStartObject("dependencies");
                writer.WriteString("unity", input.UnityVersion);
                writer.WriteEndObject();
                writer.WriteEndObject();
                writer.WriteEndObject();
            }

            return Encoding.UTF8.GetString(stream.ToArray());
        }

        private static void WriteFiles(Utf8JsonWriter writer, IReadOnlyList<ReportedMutant> mutants, IReadOnlyDictionary<string, string> sources)
        {
            writer.WriteStartObject("files");
            foreach (IGrouping<string, ReportedMutant> file in mutants
                         .GroupBy(mutant => mutant.Mutant.RelativePath)
                         .OrderBy(group => group.Key, StringComparer.Ordinal))
            {
                writer.WriteStartObject(file.Key);
                writer.WriteString("language", "cs");
                writer.WriteString("source", sources[file.Key]);
                writer.WriteStartArray("mutants");
                foreach (ReportedMutant mutant in file.OrderBy(mutant => mutant.Mutant.Id))
                {
                    WriteMutant(writer, mutant);
                }

                writer.WriteEndArray();
                writer.WriteEndObject();
            }

            writer.WriteEndObject();
        }

        private static void WriteMutant(Utf8JsonWriter writer, ReportedMutant reported)
        {
            MutantRecord mutant = reported.Mutant;
            writer.WriteStartObject();
            writer.WriteString("id", mutant.Id.ToString());
            writer.WriteString("mutatorName", mutant.MutatorName);
            writer.WriteString("description", mutant.Description);
            writer.WriteString("replacement", mutant.Replacement);
            writer.WriteStartObject("location");
            WritePosition(writer, "start", mutant.StartLine, mutant.StartColumn);
            WritePosition(writer, "end", mutant.EndLine, mutant.EndColumn);
            writer.WriteEndObject();
            writer.WriteString("status", reported.Reported.Status);
            writer.WriteString("statusReason", reported.Reported.StatusReason);
            writer.WriteStartArray("killedBy");
            foreach (string test in reported.Reported.KilledBy)
            {
                writer.WriteStringValue(test);
            }

            writer.WriteEndArray();
            if (reported.Result != null)
            {
                writer.WriteNumber("duration", reported.Result.DurationMs);
            }

            writer.WriteBoolean("static", mutant.StatusReason == StaticReason);
            writer.WriteEndObject();
        }

        private static void WritePosition(Utf8JsonWriter writer, string name, int line, int column)
        {
            writer.WriteStartObject(name);
            writer.WriteNumber("line", line);
            writer.WriteNumber("column", column);
            writer.WriteEndObject();
        }

        private static void WriteTestFiles(Utf8JsonWriter writer, IReadOnlyList<TestRecord> tests)
        {
            writer.WriteStartObject("testFiles");
            foreach (IGrouping<string, TestRecord> fixture in tests
                         .GroupBy(test => test.Fixture)
                         .OrderBy(group => group.Key, StringComparer.Ordinal))
            {
                writer.WriteStartObject(fixture.Key);
                writer.WriteStartArray("tests");
                foreach (string fullName in fixture.Select(test => test.FullName).Distinct().OrderBy(name => name, StringComparer.Ordinal))
                {
                    writer.WriteStartObject();
                    writer.WriteString("id", fullName);
                    writer.WriteString("name", fullName);
                    writer.WriteEndObject();
                }

                writer.WriteEndArray();
                writer.WriteEndObject();
            }

            writer.WriteEndObject();
        }
    }
}
