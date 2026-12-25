using System;
using System.Runtime.CompilerServices;
using System.Threading;
using NUnit.Framework;
using UniMutation.Editor.Running;

namespace UniMutation.Editor.Tests.Running
{
    public class GarbageTests
    {
        // The garbage collector can take a few of them for still in use.
        private const int LeftoverCount = 100;

        /// <summary>
        /// What nothing uses any more has done its last work when the call returns, such as logging the exception of a task that nobody has
        /// waited for.
        /// </summary>
        [Test]
        public void Collect_LeftoversHaveWorkToDo_ReturnsAfterThat()
        {
            int finished = 0;
            LeaveBehind(() => Interlocked.Increment(ref finished));

            new Garbage().Collect();

            Assert.That(Volatile.Read(ref finished), Is.GreaterThan(0));
        }

        /// <summary>
        /// A leftover of the project can wait for something that only the main thread does. The call gives up on it instead of waiting for
        /// good, as the main thread is the one that calls.
        /// </summary>
        [Test]
        public void Collect_LeftoverWaitsForThisThread_ReturnsAnyway()
        {
            // Never disposed, because a leftover that is found only after this test still uses them, and an exception there would end the
            // Editor.
            ManualResetEventSlim isDone = new ManualResetEventSlim();
            ManualResetEventSlim isWaiting = new ManualResetEventSlim();
            LeaveBehind(() =>
            {
                isWaiting.Set();
                isDone.Wait();
            });

            new Garbage().Collect();

            bool wasWaiting = isWaiting.IsSet;
            isDone.Set();
            Assert.That(wasWaiting, Is.True);
        }

        // On a thread of its own, whose stack is gone afterwards and does not keep the last of them in use.
        private static void LeaveBehind(Action lastWork)
        {
            Thread thread = new Thread(() => CreateLeftovers(lastWork));
            thread.Start();
            thread.Join();
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void CreateLeftovers(Action lastWork)
        {
            for (int count = 0; count < LeftoverCount; count++)
            {
                GC.KeepAlive(new Leftover(lastWork));
            }
        }

        private sealed class Leftover
        {
            private readonly Action lastWork;

            public Leftover(Action lastWork)
            {
                this.lastWork = lastWork;
            }

            ~Leftover()
            {
                lastWork();
            }
        }
    }
}
