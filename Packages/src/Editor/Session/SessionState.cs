using System;
using System.Collections.Generic;
using UniMutation.Editor.Protocol;

namespace UniMutation.Editor.Session
{
    /// <summary>
    /// Everything a mutation run keeps on disk so that a relaunched Editor continues where the previous one stopped.
    /// Saved as JSON, so every field is public and none is null. The mutants and the results are kept in other files, because the
    /// state is saved before and after every mutant and they are many times as large as the rest of it.
    /// </summary>
    [Serializable]
    internal sealed class SessionState
    {
        public const int CurrentSchemaVersion = 5;

        public const string Prepared = "Prepared";
        public const string Running = "Running";
        public const string Finished = "Finished";
        public const string Failed = "Failed";

        /// <summary><see cref="currentId"/> while a round of a search for useless tests runs, in which each test has another mutant.</summary>
        public const int Round = -3;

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

        /// <summary>The changed C# files that are neither in a target nor in a test assembly, relative to the project with '/'.</summary>
        public string[] changedOutsideTargets = Array.Empty<string>();

        /// <summary>The regular expression for the sources that are not mutated, or "" when none are left out.</summary>
        public string exclude = "";

        /// <summary>The regular expression for the code that is not mutated, or "" when none is left out.</summary>
        public string excludeCode = "";

        /// <summary>The folder of the earlier report whose missed mutants the run is limited to, or "" when it is not.</summary>
        public string onlyMissed = "";

        /// <summary>What became of the mutants of that report.</summary>
        public MissedData missed = new MissedData();

        /// <summary>The generated switches: one for every target with a mutant to run.</summary>
        public SwitchData[] switches = Array.Empty<SwitchData>();

        /// <summary>Ids of the mutants to run, in ascending order. A search for useless tests chooses among them.</summary>
        public List<int> plan = new List<int>();

        /// <summary>Position in <see cref="plan"/> of the next mutant to run. A search for useless tests does not use it.</summary>
        public int nextIndex;

        /// <summary>
        /// How many of the <see cref="results"/> have been saved. The watchdog gives up when several Editors in a row add none.
        /// </summary>
        public int recorded;

        /// <summary>The mutant running now, <see cref="Baseline"/>, <see cref="Round"/>, or <see cref="NothingRunning"/>.</summary>
        public int currentId = NothingRunning;

        /// <summary>Why the running tests are being cancelled: "", <see cref="CancelRunDeadline"/> or <see cref="CancelLogFlood"/>.</summary>
        public string currentCancelReason = "";

        /// <summary>
        /// Whether the running mutant, or the running round, started after another one in the same Editor. The Editor's memory grows
        /// from one mutant to the next, so only then can running out of memory come from the mutants before it.
        /// </summary>
        public bool currentFollowsMutant;

        /// <summary>How many times an Editor has started on this session.</summary>
        public int attempt;

        /// <summary>Number of tests in the baseline, or -1 before the baseline has run.</summary>
        public int baselineTotal = -1;

        /// <summary>The tests that ran in the baseline.</summary>
        public List<TestRecordData> tests = new List<TestRecordData>();

        /// <summary>Every mutant the worker generated, including those that do not run. The worker's response keeps them on disk.</summary>
        [NonSerialized]
        public List<MutantRecordData> catalog = new List<MutantRecordData>();

        /// <summary>
        /// In the order they were recorded: one per mutant that ran, or, in a search for useless tests, one for each time a test met a
        /// mutant and that counts. A file of their own keeps them, to which each save adds the new ones.
        /// </summary>
        [NonSerialized]
        public List<MutantResultData> results = new List<MutantResultData>();

        /// <summary>For the tests that a search for useless tests still runs, the mutants they do not have to meet again.</summary>
        public List<MetMutantsData> met = new List<MetMutantsData>();

        /// <summary>
        /// Ids of the mutants that a search for useless tests does not run again, because they had to be stopped or may have left the
        /// Editor in a bad state.
        /// </summary>
        public List<int> stopped = new List<int>();

        /// <summary>
        /// Positions in <see cref="tests"/> of those that failed without a mutant at the end of the last Editor. The next one finds out
        /// whether they can run without the other tests at all.
        /// </summary>
        public List<int> doubtful = new List<int>();

        /// <summary>Why the session failed, when <see cref="phase"/> is <see cref="Failed"/>.</summary>
        public string failureReason = "";
    }
}
