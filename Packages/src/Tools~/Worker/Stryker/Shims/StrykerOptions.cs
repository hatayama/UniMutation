// UniMutation's own code, not derived from Stryker.NET.
// The ported orchestrator takes an IStrykerOptions, but the real StrykerOptions comes with option parsing that was
// not ported. This plain implementation lets the worker and the ported tests set only the options they need.
// The accessors match IStrykerOptions exactly, because an init-only interface member cannot be implemented with set.
// Unset options keep their C# defaults (null, 0, false), as the worker never reads them.
#nullable disable
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis.CSharp;
using Stryker.Abstractions;
using Stryker.Abstractions.Baseline;
using Stryker.Abstractions.Options;
using Stryker.Abstractions.ProjectComponents;

namespace Stryker.Configuration.Options
{
    public class StrykerOptions : IStrykerOptions
    {
        public int AdditionalTimeout { get; init; }
        public double TimeoutRatio { get; init; }
        public string AzureFileStorageSas { get; init; }
        public string AzureFileStorageUrl { get; init; }
        public string S3BucketName { get; init; }
        public string S3Endpoint { get; init; }
        public string S3Region { get; init; }
        public BaselineProvider BaselineProvider { get; init; }
        public string BaselineOutputPath { get; init; }
        public bool BreakOnInitialTestFailure { get; set; }
        public int Concurrency { get; init; }
        public string Configuration { get; init; }
        public string DashboardApiKey { get; init; }
        public string DashboardUrl { get; init; }
        public bool DiagMode { get; init; }
        public IEnumerable<IExclusionPattern> DiffIgnoreChanges { get; init; }
        public IEnumerable<LinqExpression> ExcludedLinqExpressions { get; init; }
        public IEnumerable<Mutator> ExcludedMutations { get; init; }
        public string FallbackVersion { get; init; }
        public IEnumerable<Regex> IgnoredMethods { get; init; }
        public bool IsSolutionContext { get; init; }
        public LanguageVersion LanguageVersion { get; init; }
        public ILogOptions LogOptions { get; init; }
        public string ModuleName { get; init; }
        public string MsBuildPath { get; init; }
        public IEnumerable<IFilePattern> Mutate { get; init; }
        public MutationLevel MutationLevel { get; init; } = MutationLevel.Standard;
        public OptimizationModes OptimizationMode { get; init; } = OptimizationModes.None;
        public string OutputPath { get; init; }
        public string Platform { get; init; }
        public string ProjectName { get; set; }
        public string ProjectPath { get; init; }
        public string ProjectVersion { get; set; }
        public IEnumerable<Reporter> Reporters { get; init; }
        public string ReportFileName { get; init; }
        public string ReportPath { get; init; }
        public ReportType? ReportTypeToOpen { get; init; }
        public bool Since { get; init; }
        public string SinceTarget { get; init; }
        public string SolutionPath { get; init; }
        public string SourceProjectName { get; init; }
        public string TargetFramework { get; init; }
        public string TestCaseFilter { get; init; }
        public IEnumerable<string> TestProjects { get; init; }
        public Stryker.Abstractions.Options.TestRunner TestRunner { get; init; }
        public IThresholds Thresholds { get; init; }
        public bool WithBaseline { get; init; }
        public string WorkingDirectory { get; init; }
        public IProvideId MutantIdProvider { get; set; }
    }
}
