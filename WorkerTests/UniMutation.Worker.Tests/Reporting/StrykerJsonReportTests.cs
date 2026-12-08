using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Shouldly;
using UniMutation.Worker.Protocol;
using UniMutation.Worker.Reporting;

namespace UniMutation.Worker.Tests.Reporting
{
    [TestClass]
    public class StrykerJsonReportTests
    {
        private static readonly string[] SchemaStatuses =
        {
            "Killed", "Survived", "NoCoverage", "CompileError", "RuntimeError", "Timeout", "Ignored", "Pending",
        };

        /// <summary>
        /// The report has the keys the Stryker schema requires, and every mutant has an id, a mutator name, a location
        /// and one of the schema's eight statuses.
        /// </summary>
        [TestMethod]
        public void Build_HasRequiredKeysAndSchemaStatuses()
        {
            JsonElement report = Build();

            report.GetProperty("schemaVersion").GetString().ShouldBe("2");
            report.GetProperty("thresholds").GetProperty("high").GetInt32().ShouldBe(80);
            report.GetProperty("thresholds").GetProperty("low").GetInt32().ShouldBe(60);
            List<JsonElement> mutants = report.GetProperty("files").EnumerateObject()
                .SelectMany(file => file.Value.GetProperty("mutants").EnumerateArray())
                .ToList();
            mutants.Count.ShouldBe(4);
            foreach (JsonElement mutant in mutants)
            {
                mutant.GetProperty("id").ValueKind.ShouldBe(JsonValueKind.String);
                mutant.GetProperty("mutatorName").GetString().ShouldNotBeNullOrEmpty();
                mutant.GetProperty("location").GetProperty("start").GetProperty("line").GetInt32().ShouldBeGreaterThan(0);
                mutant.GetProperty("location").GetProperty("end").GetProperty("column").GetInt32().ShouldBeGreaterThan(0);
                SchemaStatuses.ShouldContain(mutant.GetProperty("status").GetString());
            }
        }

        /// <summary>
        /// Each file carries its language, its original source and its mutants in id order, with the mapped status,
        /// reason, killers and the run's duration.
        /// </summary>
        [TestMethod]
        public void Build_WritesFilesWithSourceAndMutants()
        {
            JsonElement file = Build().GetProperty("files").GetProperty("Assets/A.cs");

            file.GetProperty("language").GetString().ShouldBe("cs");
            file.GetProperty("source").GetString().ShouldBe("class A { }");
            JsonElement[] mutants = file.GetProperty("mutants").EnumerateArray().ToArray();
            mutants.Select(mutant => mutant.GetProperty("id").GetString()).ShouldBe(new[] { "0", "1", "3" });
            JsonElement killed = mutants[0];
            killed.GetProperty("status").GetString().ShouldBe("Killed");
            killed.GetProperty("statusReason").GetString().ShouldBe("1 test(s) failed");
            killed.GetProperty("killedBy").EnumerateArray().Select(test => test.GetString()).ShouldBe(new[] { "Fixture.Test" });
            killed.GetProperty("duration").GetInt64().ShouldBe(120);
            killed.GetProperty("replacement").GetString().ShouldBe("a - 1");
            killed.GetProperty("location").GetProperty("start").GetProperty("column").GetInt32().ShouldBe(5);
            killed.GetProperty("location").GetProperty("end").GetProperty("column").GetInt32().ShouldBe(10);
            killed.GetProperty("static").GetBoolean().ShouldBeFalse();
            mutants[1].TryGetProperty("duration", out _).ShouldBeFalse();
        }

        /// <summary>
        /// A mutant ignored because it sits in a static initializer is marked static.
        /// </summary>
        [TestMethod]
        public void Build_MarksStaticMutants()
        {
            JsonElement mutant = Build().GetProperty("files").GetProperty("Assets/A.cs").GetProperty("mutants")
                .EnumerateArray().Single(element => element.GetProperty("id").GetString() == "3");

            mutant.GetProperty("status").GetString().ShouldBe("Ignored");
            mutant.GetProperty("static").GetBoolean().ShouldBeTrue();
        }

        /// <summary>
        /// Tests are grouped by fixture, and the framework names UniMutation with its and Unity's versions.
        /// </summary>
        [TestMethod]
        public void Build_WritesTestFilesAndFramework()
        {
            JsonElement report = Build();

            report.GetProperty("testFiles").GetProperty("Fixture").GetProperty("tests").EnumerateArray()
                .Select(test => test.GetProperty("id").GetString()).ShouldBe(new[] { "Fixture.Other", "Fixture.Test" });
            report.GetProperty("framework").GetProperty("name").GetString().ShouldBe("UniMutation");
            report.GetProperty("framework").GetProperty("version").GetString().ShouldBe("0.1.0");
            report.GetProperty("framework").GetProperty("dependencies").GetProperty("unity").GetString().ShouldBe("6000.0.85f2");
            report.GetProperty("projectRoot").GetString().ShouldBe("/project");
        }

        private static JsonElement Build()
        {
            ReportInput input = new ReportInput
            {
                ProjectRoot = "/project",
                TargetAssemblies = new[] { "Target" },
                UnityVersion = "6000.0.85f2",
                FrameworkVersion = "0.1.0",
                Tests = new[]
                {
                    new TestRecord { FullName = "Fixture.Test", Fixture = "Fixture" },
                    new TestRecord { FullName = "Fixture.Other", Fixture = "Fixture" },
                },
            };
            List<ReportedMutant> mutants = new List<ReportedMutant>
            {
                Reported(Mutant(3, "Assets/A.cs", "Ignored", "static context: evaluated once"), null),
                Reported(Mutant(0, "Assets/A.cs", "Pending", ""),
                    new MutantResultRecord { Id = 0, Outcome = "Killed", FailedTests = new[] { "Fixture.Test" }, DurationMs = 120 }),
                Reported(Mutant(1, "Assets/A.cs", "Pending", ""), null),
                Reported(Mutant(2, "Assets/B.cs", "CompileError", "rolled back: does not compile"), null),
            };
            Dictionary<string, string> sources = new Dictionary<string, string>
            {
                { "Assets/A.cs", "class A { }" },
                { "Assets/B.cs", "class B { }" },
            };

            using JsonDocument document = JsonDocument.Parse(StrykerJsonReport.Build(input, mutants, sources));
            return document.RootElement.Clone();
        }

        private static MutantRecord Mutant(int id, string relativePath, string status, string reason)
        {
            return new MutantRecord
            {
                Id = id, RelativePath = relativePath, FilePath = "/project/" + relativePath, MutatorName = "Arithmetic",
                Description = "Arithmetic mutation", OriginalText = "a + 1", Replacement = "a - 1", StartLine = 1,
                StartColumn = 5, EndLine = 1, EndColumn = 10, Status = status, StatusReason = reason,
            };
        }

        private static ReportedMutant Reported(MutantRecord mutant, MutantResultRecord? result)
        {
            return new ReportedMutant(mutant, result, OutcomeMapping.Map(mutant, result));
        }
    }
}
