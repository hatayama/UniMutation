using System;
using System.Linq;
using NUnit.Framework;
using UniMutation.Editor.Running;
using UnityEditor;

namespace UniMutation.Editor.Tests.Running
{
    public class UpdateHandlersTests
    {
        private static readonly string OwnAssembly = typeof(UpdateHandlersTests).Assembly.GetName().Name;

        /// <summary>
        /// The session's handler comes first and the ones of the given assembly next, so that no other handler can keep them from
        /// running by throwing. The session's other two enclose the rest, which stay in order.
        /// </summary>
        [Test]
        public void Arrange_OrdersTheHandlers()
        {
            Session session = new Session();
            EditorApplication.CallbackFunction own = Own;
            EditorApplication.CallbackFunction otherA = AssetDatabase.Refresh;
            EditorApplication.CallbackFunction otherB = AssetDatabase.SaveAssets;

            EditorApplication.CallbackFunction arranged = UpdateHandlers.Arrange(
                otherA + otherB + own, session.First, OwnAssembly, session.Before, session.Last);

            Assert.That(
                arranged.GetInvocationList().Select(handler => handler.Method.Name),
                Is.EqualTo(new[] { "First", "Own", "Before", "Refresh", "SaveAssets", "Last" }));
        }

        /// <summary>
        /// Arranging again leaves none of the session's earlier handlers behind.
        /// </summary>
        [Test]
        public void Arrange_Again_ReplacesTheHandlersOfTheSession()
        {
            Session session = new Session();
            EditorApplication.CallbackFunction other = AssetDatabase.Refresh;
            EditorApplication.CallbackFunction before = UpdateHandlers.Arrange(other, session.First, OwnAssembly, session.Before, session.Last);

            EditorApplication.CallbackFunction arranged = UpdateHandlers.Arrange(before, session.First, OwnAssembly, null, null);

            Assert.That(arranged.GetInvocationList().Select(handler => handler.Method.Name), Is.EqualTo(new[] { "First", "Refresh" }));
        }

        /// <summary>
        /// Without any other handler, the session's is all there is.
        /// </summary>
        [Test]
        public void Arrange_NoHandlers_IsTheFirstAlone()
        {
            EditorApplication.CallbackFunction arranged = UpdateHandlers.Arrange(null, new Session().First, OwnAssembly, null, null);

            Assert.That(arranged.GetInvocationList().Select(handler => handler.Method.Name), Is.EqualTo(new[] { "First" }));
        }

        private static void Own()
        {
        }

        private sealed class Session
        {
            public void First()
            {
            }

            public void Before()
            {
            }

            public void Last()
            {
            }
        }
    }
}
