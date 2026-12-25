using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UniMutation.Editor.Running;

namespace UniMutation.Editor.Tests.Running
{
    public class WaitGuardTests
    {
        // The guard tells that it ends a wait, which takes a while here.
        private volatile bool isTelling;
        private volatile bool hasTold;
        private volatile bool hasLooked;
        private volatile bool goesOn;

        [SetUp]
        public void SetUp()
        {
            isTelling = false;
            hasTold = false;
        }

        /// <summary>
        /// A wait that goes on after the time that was allowed is ended, whatever the thread waits for.
        /// </summary>
        [TestCase("task")]
        [TestCase("signal")]
        [TestCase("semaphore")]
        [TestCase("thread")]
        [TestCase("sleep")]
        public void Allow_WaitThatNeverEnds_IsEnded(string kind)
        {
            RunWatched(WaitGuard.IsWaiting, guard =>
            {
                guard.Allow(0.1);
                Assert.Throws<ThreadInterruptedException>(() => WaitForever(kind));
                Assert.That(hasTold, Is.True, "the wait was ended before the guard had told it");
            });
        }

        /// <summary>
        /// A second wait is ended too, because a teardown can wait for the same as its test, and code can catch the exception and wait
        /// again.
        /// </summary>
        [Test]
        public void Allow_SecondWait_IsEndedToo()
        {
            RunWatched(WaitGuard.IsWaiting, guard =>
            {
                guard.Allow(0.1);
                Assert.Throws<ThreadInterruptedException>(() => WaitForever("signal"));
                Assert.Throws<ThreadInterruptedException>(() => WaitForever("signal"));
            });
        }

        /// <summary>
        /// A wait that is over within the time goes on to its end.
        /// </summary>
        [Test]
        public void Allow_WaitWithinTheTime_IsLeftAlone()
        {
            RunWatched(WaitGuard.IsWaiting, guard =>
            {
                guard.Allow(60);
                Thread.Sleep(500);
                Assert.That(isTelling, Is.False);
            });
        }

        /// <summary>
        /// A thread that works is left alone, however long it takes, and also when it waits for something later.
        /// </summary>
        [Test]
        public void Allow_WorkPastTheTime_IsLeftAlone()
        {
            RunWatched(WaitGuard.IsWaiting, guard =>
            {
                guard.Allow(0);
                Work(500);
                guard.Off();
                Thread.Sleep(50);
                Assert.That(isTelling, Is.False);
            });
        }

        /// <summary>
        /// Switched off, the guard ends no wait.
        /// </summary>
        [Test]
        public void Off_WaitPastTheTime_IsLeftAlone()
        {
            RunWatched(WaitGuard.IsWaiting, guard =>
            {
                guard.Allow(0.1);
                guard.Off();
                Thread.Sleep(500);
                Assert.That(isTelling, Is.False);
            });
        }

        /// <summary>
        /// A wait can end by itself right before the guard ends it. That must not end the next wait instead, which would be in another
        /// test with another mutant.
        /// </summary>
        [Test]
        public void Off_AfterAWaitThatWasOver_EndsNoLaterWait()
        {
            RunWatched(_ => true, guard =>
            {
                guard.Allow(0);
                WorkUntilItTells();
                Work(200);
                guard.Off();
                Thread.Sleep(50);
            });
        }

        /// <summary>
        /// The same holds when the guard is just about to end the wait.
        /// </summary>
        [Test]
        public void Off_WhileAWaitIsBeingEnded_EndsNoLaterWait()
        {
            RunWatched(_ => true, guard =>
            {
                guard.Allow(0);
                WorkUntilItTells();
                guard.Off();
                Thread.Sleep(500);
            });
        }

        /// <summary>
        /// When the thread goes on to the next test while the guard looks at it, the new time counts.
        /// </summary>
        [Test]
        public void Allow_WhileTheGuardLooks_StartsOver()
        {
            hasLooked = false;
            goesOn = false;
            RunWatched(LookUntilItGoesOn, guard =>
            {
                guard.Allow(0);
                while (!hasLooked)
                {
                    Thread.SpinWait(100);
                }

                guard.Allow(60);
                goesOn = true;
                Work(500);
                Assert.That(isTelling, Is.False);
            });
        }

        private bool LookUntilItGoesOn(Thread thread)
        {
            hasLooked = true;
            while (!goesOn)
            {
                Thread.SpinWait(100);
            }

            return true;
        }

        // On a thread of its own, because a wait that the guard does not end would freeze the Editor.
        private void RunWatched(Func<Thread, bool> isWaiting, Action<WaitGuard> body)
        {
            Exception thrown = null;
            Thread thread = new Thread(() =>
            {
                WaitGuard guard = WaitGuard.Install(isWaiting, Tell);
                try
                {
                    body(guard);
                }
                catch (Exception exception)
                {
                    thrown = exception;
                }
                finally
                {
                    guard.Uninstall();
                }
            });
            thread.IsBackground = true;
            thread.Start();

            Assert.That(thread.Join(10000), Is.True, "the wait was not ended");
            Assert.That(thrown, Is.Null);
        }

        private void Tell()
        {
            isTelling = true;
            Thread.Sleep(100);
            hasTold = true;
        }

        private void WorkUntilItTells()
        {
            while (!isTelling)
            {
                Thread.SpinWait(100);
            }
        }

        private static void Work(int milliseconds)
        {
            Stopwatch clock = Stopwatch.StartNew();
            while (clock.ElapsedMilliseconds < milliseconds)
            {
                Thread.SpinWait(100);
            }
        }

        private static void WaitForever(string kind)
        {
            switch (kind)
            {
                case "task":
                    new TaskCompletionSource<int>().Task.Wait();
                    break;
                case "signal":
                    new ManualResetEvent(false).WaitOne();
                    break;
                case "semaphore":
                    new SemaphoreSlim(0).Wait();
                    break;
                case "thread":
                    Thread other = new Thread(() => Thread.Sleep(30000)) { IsBackground = true };
                    other.Start();
                    other.Join();
                    break;
                case "sleep":
                    Thread.Sleep(Timeout.Infinite);
                    break;
                default:
                    throw new ArgumentException("There is no such wait: " + kind, nameof(kind));
            }
        }
    }
}
