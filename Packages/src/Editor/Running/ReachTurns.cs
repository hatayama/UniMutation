using System;

namespace UniMutation.Editor.Running
{
    /// <summary>
    /// Tells what the tests reach from what else runs in the Editor. In each frame the test framework takes a step, the handlers of the
    /// project have their turn, and then comes everything else, such as the objects in the scene. This is told whose turn it is.
    /// </summary>
    internal sealed class ReachTurns
    {
        private readonly ReachRecorder recorder;
        private readonly Func<bool[], bool[]> exchange;
        private readonly int size;

        // What the last step reached, until the next one starts.
        private bool[] lastStep;
        private bool[] beforeTick;
        private bool handlersAreOver;

        /// <param name="recorder">Decides what counts for the test or the setup that is running.</param>
        /// <param name="exchange">Has every mutant that is reached from now on marked in the given array, by id, and returns the marks
        /// made until now.</param>
        /// <param name="size">One more than the highest mutant id.</param>
        public ReachTurns(ReachRecorder recorder, Func<bool[], bool[]> exchange, int size)
        {
            this.recorder = recorder;
            this.exchange = exchange;
            this.size = size;
        }

        /// <summary>
        /// The step of the framework is over, and the handlers of the project are next.
        /// </summary>
        public void HandlersStart()
        {
            lastStep = Take();
        }

        /// <summary>
        /// The handlers are over. What they reached belongs to no test: a mutant there fails whatever test is running at that moment,
        /// and a search would take that test for a useful one.
        /// </summary>
        public void HandlersEnd()
        {
            if (lastStep != null)
            {
                Take();
                handlersAreOver = true;
            }
        }

        /// <summary>
        /// The handlers of the Editor's tick are next. Unity raises it apart from the update, also while a test runs.
        /// </summary>
        public void TickStarts()
        {
            beforeTick = Take();
        }

        /// <summary>
        /// The handlers of the tick are over. What they reached belongs to no test either.
        /// </summary>
        public void TickEnds()
        {
            if (beforeTick != null)
            {
                exchange(beforeTick);
                beforeTick = null;
            }
        }

        /// <summary>
        /// The next step of the framework starts.
        /// </summary>
        public void StepStarts()
        {
            // Unity skips the handlers behind one that throws, so the end of the tick or of the handlers can be missing.
            TickEnds();
            if (lastStep == null)
            {
                return;
            }

            bool[] sinceThen = Take();
            exchange(recorder.StepStarted(lastStep, handlersAreOver ? sinceThen : new bool[size]));
            lastStep = null;
            handlersAreOver = false;
        }

        private bool[] Take()
        {
            return exchange(new bool[size]);
        }
    }
}
