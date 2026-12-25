using System.Linq;
using NUnit.Framework;
using UniMutation.Editor.Running;

namespace UniMutation.Editor.Tests.Running
{
    public class ReachTurnsTests
    {
        private const int MutantCount = 6;

        /// <summary>
        /// A test gets what the steps of the framework reach while it runs and what the rest of a frame reaches, but not what the handlers
        /// of the project reach.
        /// </summary>
        [Test]
        public void StepStarts_DuringATest_LeavesOutTheHandlers()
        {
            Marks marks = new Marks();
            ReachRecorder recorder = new ReachRecorder(MutantCount, false);
            ReachTurns turns = new ReachTurns(recorder, marks.Exchange, MutantCount);
            recorder.TestStarted(marks.Take());

            marks.Reach(0);
            turns.HandlersStart();
            marks.Reach(1);
            turns.HandlersEnd();
            marks.Reach(2);
            turns.StepStarts();
            marks.Reach(3);

            Assert.That(marks.Now, Is.EqualTo(new[] { 0, 2, 3 }));
        }

        /// <summary>
        /// Unity skips the handlers behind one that throws. What ran after that cannot be told from what the handlers ran, so none of it
        /// counts. The frames before and after are as usual.
        /// </summary>
        [Test]
        public void StepStarts_AHandlerHasThrown_CountsOnlyTheStep()
        {
            Marks marks = new Marks();
            ReachRecorder recorder = new ReachRecorder(MutantCount, false);
            ReachTurns turns = new ReachTurns(recorder, marks.Exchange, MutantCount);
            recorder.TestStarted(marks.Take());

            Frame(turns, marks, 0);
            marks.Reach(1);
            turns.HandlersStart();
            marks.Reach(5);
            turns.StepStarts();
            int[] afterThrow = marks.Now;
            Frame(turns, marks, 2);

            Assert.That(afterThrow, Is.EqualTo(new[] { 0, 1 }));
            Assert.That(marks.Now, Is.EqualTo(new[] { 0, 1, 2 }));
        }

        /// <summary>
        /// When the step itself throws, Unity skips the handlers behind it, and with them the start of their turn. What is marked stays.
        /// </summary>
        [Test]
        public void StepStarts_TheStepHasThrown_KeepsTheMarks()
        {
            Marks marks = new Marks();
            ReachRecorder recorder = new ReachRecorder(MutantCount, false);
            ReachTurns turns = new ReachTurns(recorder, marks.Exchange, MutantCount);
            recorder.TestStarted(marks.Take());

            Frame(turns, marks, 0);
            marks.Reach(1);
            turns.StepStarts();

            Assert.That(marks.Now, Is.EqualTo(new[] { 0, 1 }));
        }

        /// <summary>
        /// Before the first step has ended there is nothing to bring back, and what is reached stays.
        /// </summary>
        [Test]
        public void StepStarts_FirstStep_KeepsTheMarks()
        {
            Marks marks = new Marks();
            ReachTurns turns = new ReachTurns(new ReachRecorder(MutantCount, false), marks.Exchange, MutantCount);
            marks.Reach(0);

            turns.HandlersEnd();
            turns.TickEnds();
            turns.StepStarts();

            Assert.That(marks.Now, Is.EqualTo(new[] { 0 }));
        }

        /// <summary>
        /// Unity can raise the tick at any time: while a test runs, while the handlers of the update do, and in the rest of a frame. What
        /// its handlers reach never counts, and what had been reached before is still there afterwards.
        /// </summary>
        [Test]
        public void TickEnds_AnywhereInAFrame_LeavesOutTheTick()
        {
            Marks marks = new Marks();
            ReachRecorder recorder = new ReachRecorder(MutantCount, false);
            ReachTurns turns = new ReachTurns(recorder, marks.Exchange, MutantCount);
            recorder.TestStarted(marks.Take());

            marks.Reach(0);
            Tick(turns, marks);
            marks.Reach(1);
            turns.HandlersStart();
            marks.Reach(4);
            Tick(turns, marks);
            turns.HandlersEnd();
            marks.Reach(2);
            Tick(turns, marks);
            turns.StepStarts();
            Frame(turns, marks, 3);

            Assert.That(marks.Now, Is.EqualTo(new[] { 0, 1, 2, 3 }));
        }

        /// <summary>
        /// When a handler of the tick throws, Unity skips the end of the tick, and the next step makes up for it.
        /// </summary>
        [Test]
        public void StepStarts_AHandlerOfTheTickHasThrown_BringsTheMarksBack()
        {
            Marks marks = new Marks();
            ReachRecorder recorder = new ReachRecorder(MutantCount, false);
            ReachTurns turns = new ReachTurns(recorder, marks.Exchange, MutantCount);
            recorder.TestStarted(marks.Take());

            marks.Reach(0);
            turns.HandlersStart();
            turns.HandlersEnd();
            marks.Reach(1);
            turns.TickStarts();
            marks.Reach(5);
            turns.StepStarts();

            Assert.That(marks.Now, Is.EqualTo(new[] { 0, 1 }));
        }

        // A frame whose step and handlers reach nothing, and the rest of it the given mutant.
        private static void Frame(ReachTurns turns, Marks marks, int id)
        {
            turns.HandlersStart();
            turns.HandlersEnd();
            marks.Reach(id);
            turns.StepStarts();
        }

        private static void Tick(ReachTurns turns, Marks marks)
        {
            turns.TickStarts();
            marks.Reach(5);
            turns.TickEnds();
        }

        // Stands for the switches in the mutated code, which mark what is reached in the array that they were given last.
        private sealed class Marks
        {
            private bool[] current = new bool[MutantCount];

            public int[] Now => Enumerable.Range(0, MutantCount).Where(id => current[id]).ToArray();

            public void Reach(int id)
            {
                current[id] = true;
            }

            public bool[] Take()
            {
                return Exchange(new bool[MutantCount]);
            }

            public bool[] Exchange(bool[] marks)
            {
                bool[] previous = current;
                current = marks;
                return previous;
            }
        }
    }
}
