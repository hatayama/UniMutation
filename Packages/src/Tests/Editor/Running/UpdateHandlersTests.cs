using System;
using System.Linq;
using System.Reflection;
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

        /// <summary>
        /// The session's two handlers enclose the others, which stay in order, so that what the others run is set apart.
        /// </summary>
        [Test]
        public void Enclose_PutsTheOthersBetweenTheTwo()
        {
            Session session = new Session();
            EditorApplication.CallbackFunction otherA = AssetDatabase.Refresh;
            EditorApplication.CallbackFunction otherB = AssetDatabase.SaveAssets;

            EditorApplication.CallbackFunction enclosed = UpdateHandlers.Enclose(otherA + otherB, session, session.Before, session.Last);

            Assert.That(enclosed.GetInvocationList().Select(handler => handler.Method.Name), Is.EqualTo(new[] { "Before", "Refresh", "SaveAssets", "Last" }));
        }

        /// <summary>
        /// Enclosing again, here with nothing, leaves none of the session's earlier handlers behind.
        /// </summary>
        [Test]
        public void Enclose_Again_ReplacesTheHandlersOfTheSession()
        {
            Session session = new Session();
            EditorApplication.CallbackFunction other = AssetDatabase.Refresh;
            EditorApplication.CallbackFunction before = UpdateHandlers.Enclose(other, session, session.Before, session.Last);

            EditorApplication.CallbackFunction enclosed = UpdateHandlers.Enclose(before, session, null, null);

            Assert.That(enclosed.GetInvocationList().Select(handler => handler.Method.Name), Is.EqualTo(new[] { "Refresh" }));
        }

        /// <summary>
        /// The Editor's tick, which Unity raises apart from the update, gets the session's two handlers around its own, and loses
        /// them again. Every supported version of Unity has this event.
        /// </summary>
        [Test]
        public void EncloseTick_ChangesTheHandlersOfTheEditorsTick()
        {
            Session session = new Session();
            TickHandlers tick = TickHandlers.ResolveOrNull();
            Assert.That(tick, Is.Not.Null);
            try
            {
                tick.Enclose(session, session.Before, session.Last);

                Delegate[] enclosed = Tick().GetInvocationList();
                Assert.That(enclosed.First().Method.Name, Is.EqualTo("Before"));
                Assert.That(enclosed.Last().Method.Name, Is.EqualTo("Last"));
            }
            finally
            {
                tick.Enclose(session, null, null);
            }

            Assert.That(Tick()?.GetInvocationList().Where(handler => ReferenceEquals(handler.Target, session)), Is.Null.Or.Empty);
        }

        // Read apart from the class under test, so that a field it fails to find fails the test.
        private static EditorApplication.CallbackFunction Tick()
        {
            FieldInfo field = typeof(EditorApplication).GetField("tick", BindingFlags.Static | BindingFlags.NonPublic);
            return (EditorApplication.CallbackFunction)field.GetValue(null);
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
