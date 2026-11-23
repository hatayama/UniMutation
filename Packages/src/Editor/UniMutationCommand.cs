using UnityEditor;
using UnityEngine;

namespace UniMutation.Editor
{
    /// <summary>
    /// The only public entry point of UniMutation. The shell entry point runs it through -executeMethod in batchmode.
    /// </summary>
    public static class UniMutationCommand
    {
        public static void Run()
        {
            Debug.LogError("[UniMutation] not implemented yet");
            EditorApplication.Exit(4);
        }
    }
}
