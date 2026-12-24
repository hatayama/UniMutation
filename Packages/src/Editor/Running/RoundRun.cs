using UniMutation.Editor.Session;

namespace UniMutation.Editor.Running
{
    /// <summary>
    /// Tells which mutant has to be on while the test framework runs a round. It is told when a suite or a test starts and
    /// finishes.
    /// </summary>
    internal sealed class RoundRun
    {
        private readonly SearchRound round;
        private int mutantOfFixture = SearchRound.NoMutant;

        public RoundRun(SearchRound round)
        {
            this.round = round;
        }

        /// <summary>The mutant that has to be on now, or <see cref="SearchRound.NoMutant"/>.</summary>
        public int ActiveId { get; private set; } = SearchRound.NoMutant;

        /// <summary>
        /// What to blame when the Editor stops answering now, or null for nothing. After a test it is still the mutant of that test,
        /// which can have left something running.
        /// </summary>
        public RunningMutant Running { get; private set; }

        /// <summary>Full name of the test of the round that runs now, or "" between two tests.</summary>
        public string CurrentTest { get; private set; } = "";

        public void SuiteStarted(string name)
        {
            int id = round.MutantOfFixture(name);
            if (id == SearchRound.NoMutant)
            {
                return;
            }

            mutantOfFixture = id;
            ActiveId = id;
            Running = new RunningMutant(id, "");
        }

        public void SuiteFinished(string name)
        {
            if (round.MutantOfFixture(name) == SearchRound.NoMutant)
            {
                return;
            }

            mutantOfFixture = SearchRound.NoMutant;
            ActiveId = SearchRound.NoMutant;
        }

        public void TestStarted(string name)
        {
            if (!round.Has(name))
            {
                return;
            }

            CurrentTest = name;
            int id = round.MutantOf(name);
            ActiveId = round.HasMutants ? id : SearchRound.NoMutant;
            // Without its mutant the test does not tell anything about it, so it is not named. With no mutant to blame, the test itself is.
            bool isNamed = round.HasMutants || id == SearchRound.NoMutant;
            Running = new RunningMutant(id, isNamed ? name : "");
        }

        public void TestFinished()
        {
            if (CurrentTest == "")
            {
                return;
            }

            CurrentTest = "";
            ActiveId = mutantOfFixture;
            Running = Running.MutantId == SearchRound.NoMutant ? null : new RunningMutant(Running.MutantId, "");
        }
    }
}
