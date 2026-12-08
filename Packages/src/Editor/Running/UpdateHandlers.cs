using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;

namespace UniMutation.Editor.Running
{
    /// <summary>
    /// Orders the handlers of the Editor's update. Unity skips the rest of them when one throws, so a handler of the project
    /// that a mutant or a guard makes throw would stop the tests and the session behind it, and the Editor would look frozen.
    /// </summary>
    internal static class UpdateHandlers
    {
        /// <summary>
        /// Returns <paramref name="handlers"/>, which can be null, with <paramref name="first"/> in front, the ones that
        /// <paramref name="nextAssembly"/> declares after it, and the others behind them.
        /// </summary>
        public static EditorApplication.CallbackFunction PutFirst(
            EditorApplication.CallbackFunction handlers, EditorApplication.CallbackFunction first, string nextAssembly)
        {
            IEnumerable<Delegate> others = handlers == null
                ? Enumerable.Empty<Delegate>()
                : handlers.GetInvocationList().Where(handler => !handler.Equals(first));
            // The sort keeps the order of the handlers that compare equal.
            IEnumerable<Delegate> ordered = others
                .OrderBy(handler => handler.Method.Module.Assembly.GetName().Name == nextAssembly ? 0 : 1)
                .Prepend(first);
            return (EditorApplication.CallbackFunction)Delegate.Combine(ordered.ToArray());
        }
    }
}
