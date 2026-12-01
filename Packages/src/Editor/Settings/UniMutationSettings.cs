using System;
using System.Linq;
using UniMutation.Editor.Preparation;

namespace UniMutation.Editor.Settings
{
    /// <summary>
    /// What the window runs: the target, its tests, the mutator types and the run's options. The fields are public for
    /// JsonUtility, which saves them in ProjectSettings so the choice can be shared with the project.
    /// </summary>
    [Serializable]
    internal sealed class UniMutationSettings
    {
        public string target = "";
        public string[] tests = new string[0];
        // "" uses the default report folder.
        public string outputDirectory = "";
        // 0 uses the Editor's default.
        public int guardSeconds;
        public int runSeconds;
        public int logLimit;
        // 0 uses the launcher's default.
        public int staleSeconds;
        public int memoryLimitMb;
        public int startupSeconds;
        public string[] mutators = MutatorNames.Default.ToArray();
    }
}
