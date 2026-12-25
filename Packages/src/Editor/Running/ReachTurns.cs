using System;

namespace UniMutation.Editor.Running
{
    /// <summary>
    /// Tells apart by whom the mutants were reached. In each frame the test framework takes a step, the handlers of the project have their
    /// turn, and then comes everything else, such as the objects in the scene. This is told whose turn it is, and tells the recorder what
    /// was reached in each.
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
            TickEnds();
            lastStep = Take();
        }

        /// <summary>
        /// The handlers are over.
        /// </summary>
        public void HandlersEnd()
        {
            if (lastStep != null)
            {
                recorder.HandlersRan(Take());
                handlersAreOver = true;
            }
        }

        /// <summary>
        /// The handlers of the Editor's tick are next. Unity raises it apart from the update, also while a test runs.
        /// </summary>
        public void TickStarts()
        {
            TickEnds();
            beforeTick = Take();
        }

        /// <summary>
        /// The handlers of the tick are over. Unity skips the ones behind one that throws, so this can be missing, and what comes next makes
        /// up for it.
        /// </summary>
        public void TickEnds()
        {
            if (beforeTick != null)
            {
                recorder.HandlersRan(exchange(beforeTick));
                beforeTick = null;
            }
        }

        /// <summary>
        /// The next step of the framework starts.
        /// </summary>
        public void StepStarts()
        {
            TickEnds();
            if (lastStep == null)
            {
                return;
            }

            // The end of the handlers can be missing for the same reason as that of the tick.
            if (!handlersAreOver)
            {
                HandlersEnd();
            }

            GoOnWith(recorder.StepStarted(lastStep, Take()));
            lastStep = null;
            handlersAreOver = false;
        }

        private bool[] Take()
        {
            return exchange(new bool[size]);
        }

        private void GoOnWith(bool[] marks)
        {
            // Another thread can have reached something since the marks were taken.
            bool[] late = exchange(marks);
            for (int id = 0; id < size; id++)
            {
                if (late[id])
                {
                    marks[id] = true;
                }
            }
        }
    }
}
