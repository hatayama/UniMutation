using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;

namespace UniMutation.Editor.Running
{
    /// <summary>
    /// Orders the handlers of the Editor's update and tick. Unity skips the rest of them when one throws, so a handler of the project
    /// that a mutant or a guard makes throw would stop the tests and the session behind it, and the Editor would look frozen.
    /// </summary>
    internal static class UpdateHandlers
    {
        /// <summary>
        /// Returns <paramref name="handlers"/>, which can be null, in this order: <paramref name="first"/>, the ones that
        /// <paramref name="nextAssembly"/> declares, <paramref name="beforeOthers"/>, the others, and <paramref name="last"/>. The
        /// last two parameters can be null. The handlers that the object of <paramref name="first"/> already has there are
        /// replaced.
        /// </summary>
        public static EditorApplication.CallbackFunction Arrange(
            EditorApplication.CallbackFunction handlers,
            EditorApplication.CallbackFunction first,
            string nextAssembly,
            EditorApplication.CallbackFunction beforeOthers,
            EditorApplication.CallbackFunction last)
        {
            ILookup<bool, Delegate> isNext = (handlers == null ? Array.Empty<Delegate>() : handlers.GetInvocationList())
                .Where(handler => !ReferenceEquals(handler.Target, first.Target))
                .ToLookup(handler => handler.Method.Module.Assembly.GetName().Name == nextAssembly);
            IEnumerable<Delegate> ordered = new Delegate[] { first }
                .Concat(isNext[true])
                .Append(beforeOthers)
                .Concat(isNext[false])
                .Append(last);
            // Combine skips the ones that are null.
            return (EditorApplication.CallbackFunction)Delegate.Combine(ordered.ToArray());
        }

        /// <summary>
        /// Returns <paramref name="handlers"/>, which can be null, between <paramref name="before"/> and
        /// <paramref name="after"/>, which can be null too. The handlers that <paramref name="owner"/> already has there are
        /// replaced. Null when no handler is left.
        /// </summary>
        public static EditorApplication.CallbackFunction Enclose(
            EditorApplication.CallbackFunction handlers,
            object owner,
            EditorApplication.CallbackFunction before,
            EditorApplication.CallbackFunction after)
        {
            IEnumerable<Delegate> others = (handlers == null ? Array.Empty<Delegate>() : handlers.GetInvocationList())
                .Where(handler => !ReferenceEquals(handler.Target, owner));
            return (EditorApplication.CallbackFunction)Delegate.Combine(new Delegate[] { before }.Concat(others).Append(after).ToArray());
        }
    }
}
