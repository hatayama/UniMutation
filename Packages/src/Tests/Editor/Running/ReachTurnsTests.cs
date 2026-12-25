using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UniMutation.Editor.Running;

namespace UniMutation.Editor.Tests.Running
{
    public class ReachTurnsTests
    {
        private const int MutantCount = 6;

        /// <summary>
        /// A test gets what the steps of the framework reach while it runs, what the handlers of the project do, and what the rest of a
        /// frame does.
        /// </summary>
        [Test]
        public void StepStarts_DuringATest_CountsTheWholeFrame()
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

            Assert.That(ReachedByTheTest(recorder, marks), Is.EqualTo(new[] { 0, 1, 2, 3 }));
        }

        /// <summary>
        /// What the handlers of the update or the tick reach between two tests comes from none of them, unlike what else is reached there,
        /// such as by a setup of the fixture.
        /// </summary>
        [Test]
        public void StepStarts_BetweenTests_LeavesOutTheHandlers()
        {
            Marks marks = new Marks();
            ReachRecorder recorder = new ReachRecorder(MutantCount, false);
            ReachTurns turns = new ReachTurns(recorder, marks.Exchange, MutantCount);
            recorder.TestStarted(marks.Take());
            recorder.TestFinished("F.A", marks.Take());

            marks.Reach(0);
            turns.HandlersStart();
            marks.Reach(4);
            Tick(turns, marks);
            turns.HandlersEnd();
            marks.Reach(1);
            Tick(turns, marks);
            turns.StepStarts();

            Assert.That(marks.Now, Is.EqualTo(new[] { 0, 1 }));
        }

        /// <summary>
        /// Unity skips the handlers behind one that throws. What ran after that cannot be told from what the handlers ran, so between two
        /// tests none of it counts. The frames before and after are as usual.
        /// </summary>
        [Test]
        public void StepStarts_AHandlerHasThrown_TakesTheRestForTheHandlers()
        {
            Marks marks = new Marks();
            ReachRecorder recorder = new ReachRecorder(MutantCount, false);
            ReachTurns turns = new ReachTurns(recorder, marks.Exchange, MutantCount);
            recorder.TestStarted(marks.Take());
            recorder.TestFinished("F.A", marks.Take());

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
        /// A test that waits for what a handler runs reaches it, also when another handler throws after that.
        /// </summary>
        [Test]
        public void StepStarts_AHandlerHasThrownDuringATest_CountsTheWholeFrame()
        {
            Marks marks = new Marks();
            ReachRecorder recorder = new ReachRecorder(MutantCount, false);
            ReachTurns turns = new ReachTurns(recorder, marks.Exchange, MutantCount);
            recorder.TestStarted(marks.Take());

            marks.Reach(0);
            turns.HandlersStart();
            marks.Reach(1);
            turns.StepStarts();

            Assert.That(ReachedByTheTest(recorder, marks), Is.EqualTo(new[] { 0, 1 }));
        }

        /// <summary>
        /// Another thread goes on while the marks are taken and brought back, and what it reaches then is not lost.
        /// </summary>
        [Test]
        public void StepStarts_AnotherThreadReachesSomethingInBetween_KeepsIt()
        {
            Marks marks = new Marks();
            ReachRecorder recorder = new ReachRecorder(MutantCount, false);
            int left = int.MaxValue;
            ReachTurns turns = new ReachTurns(
                recorder,
                next =>
                {
                    left--;
                    if (left == 0)
                    {
                        marks.Reach(4);
                    }

                    return marks.Exchange(next);
                },
                MutantCount);
            recorder.TestStarted(marks.Take());

            turns.HandlersStart();
            turns.HandlersEnd();
            // The marks are taken first and brought back next.
            left = 2;
            turns.StepStarts();

            Assert.That(marks.Now, Is.EqualTo(new[] { 4 }));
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
        /// Unity can raise the tick at any time: while a test runs, while the handlers of the update do, and in the rest of a frame. A test
        /// gets what its handlers reach, and what had been reached before is still there afterwards.
        /// </summary>
        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        public void TickEnds_AnywhereInAFrame_CountsForTheTest(int when)
        {
            Marks marks = new Marks();
            ReachRecorder recorder = new ReachRecorder(MutantCount, false);
            ReachTurns turns = new ReachTurns(recorder, marks.Exchange, MutantCount);
            recorder.TestStarted(marks.Take());

            marks.Reach(0);
            TickIf(when == 0, turns, marks);
            turns.HandlersStart();
            marks.Reach(1);
            TickIf(when == 1, turns, marks);
            turns.HandlersEnd();
            marks.Reach(2);
            TickIf(when == 2, turns, marks);
            turns.StepStarts();

            Assert.That(ReachedByTheTest(recorder, marks), Is.EqualTo(new[] { 0, 1, 2, 5 }));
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

        /// <summary>
        /// A handler of the tick that throws every time does not take away what the test has reached.
        /// </summary>
        [Test]
        public void TickStarts_TheTickBeforeHasThrown_KeepsTheMarks()
        {
            Marks marks = new Marks();
            ReachRecorder recorder = new ReachRecorder(MutantCount, false);
            ReachTurns turns = new ReachTurns(recorder, marks.Exchange, MutantCount);
            recorder.TestStarted(marks.Take());

            marks.Reach(0);
            turns.TickStarts();
            turns.TickStarts();
            turns.HandlersStart();
            turns.HandlersEnd();
            turns.StepStarts();

            Assert.That(marks.Now, Is.EqualTo(new[] { 0 }));
        }

        // A frame whose step and handlers reach nothing, and the rest of it the given mutant.
        private static void Frame(ReachTurns turns, Marks marks, int id)
        {
            turns.HandlersStart();
            turns.HandlersEnd();
            marks.Reach(id);
            turns.StepStarts();
        }

        // The handlers of the tick reach a mutant that nothing else does.
        private static void Tick(ReachTurns turns, Marks marks)
        {
            turns.TickStarts();
            marks.Reach(5);
            turns.TickEnds();
        }

        private static void TickIf(bool now, ReachTurns turns, Marks marks)
        {
            if (now)
            {
                Tick(turns, marks);
            }
        }

        private static IEnumerable<int> ReachedByTheTest(ReachRecorder recorder, Marks marks)
        {
            recorder.TestFinished("F.A", marks.Take());
            return recorder.Finish(new[] { "F.A" }, Array.Empty<string>(), marks.Take()).MutantsOf("F.A");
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
