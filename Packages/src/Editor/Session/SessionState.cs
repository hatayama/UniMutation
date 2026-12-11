using System;
using System.Collections.Generic;
using UniMutation.Editor.Protocol;

namespace UniMutation.Editor.Session
{
    /// <summary>
    /// Everything a mutation run keeps on disk so that a relaunched Editor continues where the previous one stopped.
    /// Saved as JSON, so every field is public and none is null.
    /// </summary>
    [Serializable]
    internal sealed class SessionState
    {
        public const int CurrentSchemaVersion = 3;

        public const string Prepared = "Prepared";
        public const string Running = "Running";
        public const string Finished = "Finished";
        public const string Failed = "Failed";

        /// <summary><see cref="currentId"/> when nothing is running.</summary>
        public const int NothingRunning = -2;

        /// <summary><see cref="currentId"/> while the baseline, the tests against the original code, runs.</summary>
        public const int Baseline = -1;

        public const string CancelRunDeadline = "RunDeadline";
        public const string CancelLogFlood = "LogFlood";

        public int schemaVersion = CurrentSchemaVersion;

        /// <summary><see cref="Prepared"/>, <see cref="Running"/>, <see cref="Finished"/> or <see cref="Failed"/>.</summary>
        public string phase = "";

        public string[] targetAssemblies = Array.Empty<string>();

        public string[] testAssemblies = Array.Empty<string>();

        /// <summary>Absolute path of the folder the reports go to.</summary>
        public string outputDirectory = "";

        public int guardSeconds;

        public int runSeconds;

        public int logLimit;

        /// <summary>The regular expressions that choose the tests by name, or none to run all of <see cref="testAssemblies"/>.</summary>
        public string[] testFilters = Array.Empty<string>();

        /// <summary>Only look for tests that never fail, and stop using a test once it has failed.</summary>
        public bool findUselessTests;

        /// <summary>The git revision the run is limited to the changes since, or "" when it mutates all the sources.</summary>
        public string since = "";

        /// <summary>The sources changed since that revision, relative to the project with '/'.</summary>
        public string[] changedFiles = Array.Empty<string>();

        /// <summary>The regular expression for the sources that are not mutated, or "" when none are left out.</summary>
        public string exclude = "";

        /// <summary>The generated switches: one for every target with a mutant to run.</summary>
        public SwitchData[] switches = Array.Empty<SwitchData>();

        /// <summary>
        /// Ids of the mutants to run, in the order they run: ascending, except that a search for useless tests brings each
        /// mutant it chooses to <see cref="nextIndex"/>, and adds it again at the end when it has to run with more tests.
        /// </summary>
        public List<int> plan = new List<int>();

        /// <summary>Position in <see cref="plan"/> of the next mutant to run.</summary>
        public int nextIndex;

        /// <summary>The mutant running now, <see cref="Baseline"/>, or <see cref="NothingRunning"/>.</summary>
        public int currentId = NothingRunning;

        /// <summary>Why the running tests are being cancelled: "", <see cref="CancelRunDeadline"/> or <see cref="CancelLogFlood"/>.</summary>
        public string currentCancelReason = "";

        /// <summary>
        /// Whether the running mutant started after another mutant in the same Editor. The Editor's memory grows from one
        /// mutant to the next, so only then can running out of memory come from the mutants before it.
        /// </summary>
        public bool currentFollowsMutant;

        /// <summary>How many times an Editor has started on this session.</summary>
        public int attempt;

        /// <summary>Number of tests in the baseline, or -1 before the baseline has run.</summary>
        public int baselineTotal = -1;

        /// <summary>The tests that ran in the baseline.</summary>
        public List<TestRecordData> tests = new List<TestRecordData>();

        /// <summary>Every mutant the worker generated, including those that do not run.</summary>
        public List<MutantRecordData> catalog = new List<MutantRecordData>();

        /// <summary>One per mutant that ran.</summary>
        public List<MutantResultData> results = new List<MutantResultData>();

        /// <summary>For the mutants that are in <see cref="plan"/> again, the tests they do not have to run with.</summary>
        public List<MetTestsData> met = new List<MetTestsData>();

        /// <summary>Why the session failed, when <see cref="phase"/> is <see cref="Failed"/>.</summary>
        public string failureReason = "";
    }
}
