using System;
using System.Collections.Generic;
using UnityEditor;

namespace UniMutationSample.Tests
{
    /// <summary>
    /// Runs what it is given in a handler of the Editor's update, as many libraries do with the rest of an async method.
    /// </summary>
    [InitializeOnLoad]
    public static class SampleQueue
    {
        private static readonly Queue<Action> Actions = new Queue<Action>();

        static SampleQueue()
        {
            EditorApplication.update += Run;
        }

        public static void Enqueue(Action action)
        {
            Actions.Enqueue(action);
        }

        private static void Run()
        {
            while (Actions.Count > 0)
            {
                Actions.Dequeue().Invoke();
            }
        }
    }
}
