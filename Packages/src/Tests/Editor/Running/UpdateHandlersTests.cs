using System;
using System.Linq;
using NUnit.Framework;
using UniMutation.Editor.Running;
using UnityEditor;

namespace UniMutation.Editor.Tests.Running
{
    public class UpdateHandlersTests
    {
        /// <summary>
        /// The given handler comes first and the ones of the given assembly next, so that no other handler can keep them from
        /// running by throwing. The others stay in order, and none is lost or added.
        /// </summary>
        [Test]
        public void PutFirst_OrdersTheHandlers()
        {
            EditorApplication.CallbackFunction first = First;
            EditorApplication.CallbackFunction own = Own;
            EditorApplication.CallbackFunction otherA = AssetDatabase.Refresh;
            EditorApplication.CallbackFunction otherB = AssetDatabase.SaveAssets;
            string assembly = typeof(UpdateHandlersTests).Assembly.GetName().Name;

            EditorApplication.CallbackFunction ordered = UpdateHandlers.PutFirst(otherA + otherB + own + first, first, assembly);

            Assert.That(ordered.GetInvocationList(), Is.EqualTo(new Delegate[] { first, own, otherA, otherB }));
        }

        /// <summary>
        /// Without any other handler, the given one is all there is.
        /// </summary>
        [Test]
        public void PutFirst_NoHandlers_IsTheFirstAlone()
        {
            EditorApplication.CallbackFunction ordered = UpdateHandlers.PutFirst(null, First, "Any");

            Assert.That(ordered.GetInvocationList().Single(), Is.EqualTo((EditorApplication.CallbackFunction)First));
        }

        private static void First()
        {
        }

        private static void Own()
        {
        }
    }
}
