using System;
using NUnit.Framework;
using UniMutation.Editor.Running;

namespace UniMutation.Editor.Tests.Running
{
    public class FailureSourceTests
    {
        private static readonly FailureSource Source = new FailureSource(
            new[] { "Game.Shop", "Game.Box`1", "Game.Shared" }, new[] { "Game.Tests.ShopTests", "Game.Shared" });

        /// <summary>
        /// A failed assertion is a check, also when it is in code that the target calls back.
        /// </summary>
        [TestCase("Failed", "Expected: 1", "at Game.Tests.ShopTests.Buy () [0x00000] in A.cs:1")]
        [TestCase("Failed", "Expected: 1", "at Game.Shop.Buy () [0x00000] in B.cs:1\nat Game.Tests.ShopTests.Buy () [0x00000] in A.cs:1")]
        [TestCase("Failed", null, null)]
        public void IsCheck_Assertion_IsTrue(string resultState, string message, string stackTrace)
        {
            Assert.That(Source.IsCheck(resultState, message, stackTrace), Is.True);
        }

        /// <summary>
        /// An exception that came out of the target is not a check, whatever the target called to throw it, and in whatever kind
        /// of member.
        /// </summary>
        [TestCase("Game.Shop.Buy (System.Int32 count)")]
        [TestCase("Game.Shop..ctor ()")]
        [TestCase("Game.Shop+Shelf.Take ()")]
        [TestCase("Game.Shop+<Load>d__3.MoveNext ()")]
        [TestCase("Game.Box`1[T].Open ()")]
        [TestCase("Game.Shop.System.IDisposable.Dispose ()")]
        public void IsCheck_ExceptionFromTheTarget_IsFalse(string member)
        {
            string stackTrace = "  at System.Collections.Generic.List`1[T].get_Item (System.Int32 index) [0x00009] in <0>:0 \n"
                + "  at " + member + " [0x00000] in B.cs:1 \n  at Game.Tests.ShopTests.Buy () [0x00000] in A.cs:1 ";

            Assert.That(Source.IsCheck("Failed:Error", "System.ArgumentOutOfRangeException : index", stackTrace), Is.False);
            Assert.That(Source.IsCheck("Failed:Error", "TearDown : System.ArgumentOutOfRangeException : index", stackTrace), Is.False);
        }

        /// <summary>
        /// An exception that the test threw counts as a check: it got something from the target that it could not use, as with
        /// Single() on a list. So does one that nothing tells the origin of, or whose type is on both sides.
        /// </summary>
        [TestCase("at System.Linq.Enumerable.Single[TSource] (System.Object source) [0x00000] in <0>:0\nat Game.Tests.ShopTests.Buy () [0x00000] in A.cs:1")]
        [TestCase("at Game.Tests.ShopTests+<>c.<Buy>b__0_0 () [0x00000] in A.cs:1\nat Game.Shop.Buy () [0x00000] in B.cs:1")]
        [TestCase("at Game.Shared.Run () [0x00000] in A.cs:1")]
        [TestCase("at Game.ShopWindow.Run () [0x00000] in A.cs:1")]
        [TestCase("")]
        [TestCase(null)]
        public void IsCheck_OtherException_IsTrue(string stackTrace)
        {
            Assert.That(Source.IsCheck("Failed:Error", "System.InvalidOperationException : no", stackTrace), Is.True);
        }

        /// <summary>
        /// A logged error that the test did not expect is not a check, although the test framework reports it like an assertion.
        /// The other way round, an error that the test expected and did not get is one.
        /// </summary>
        [TestCase("Unhandled log message: '[Error] no'. Use UnityEngine.TestTools.LogAssert.Expect", false)]
        [TestCase("TearDown : Unhandled log message: '[Assert] no'. Use UnityEngine.TestTools.LogAssert.Expect", false)]
        [TestCase("AfterTest : Unhandled log message: '[Assert] no'. Use UnityEngine.TestTools.LogAssert.Expect", false)]
        [TestCase("Expected log did not appear: [Error] no", true)]
        public void IsCheck_Log(string message, bool expected)
        {
            Assert.That(Source.IsCheck("Failed", message, "\n"), Is.EqualTo(expected));
        }

        /// <summary>
        /// The exception that ended an endless wait is not a check, although it often comes out of the test itself. When the test compares
        /// it with the exception that it expects, that is one.
        /// </summary>
        [TestCase("Failed:Error", "System.Threading.ThreadInterruptedException : Thread was interrupted from a waiting state.", false)]
        [TestCase("Failed:Error", "TearDown : System.Threading.ThreadInterruptedException : Thread was interrupted from a waiting state.", false)]
        [TestCase("Failed", "  Expected: <System.InvalidOperationException>\n  But was:  <System.Threading.ThreadInterruptedException: no", true)]
        public void IsCheck_EndedWait(string resultState, string message, bool expected)
        {
            string stackTrace = "  at System.Threading.Tasks.Task.Wait () [0x00000] in <0>:0 \n  at Game.Tests.ShopTests.Buy () [0x00000] in A.cs:1 ";

            Assert.That(Source.IsCheck(resultState, message, stackTrace), Is.EqualTo(expected));
        }

        /// <summary>
        /// The stack trace of a real exception is understood, with the types that the loaded assemblies have.
        /// </summary>
        [Test]
        public void FromLoaded_RealException()
        {
            string target = typeof(FailureSource).Assembly.GetName().Name;
            string tests = typeof(FailureSourceTests).Assembly.GetName().Name;
            Exception thrown = Assert.Catch(() => Source.IsCheck(null, null, null));

            Assert.That(FailureSource.FromLoaded(new[] { target }, new[] { tests }).IsCheck("Failed:Error", "", thrown.StackTrace), Is.False);
            Assert.That(FailureSource.FromLoaded(new[] { tests }, new[] { target }).IsCheck("Failed:Error", "", thrown.StackTrace), Is.True);
        }
    }
}
