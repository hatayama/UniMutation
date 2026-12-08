using System;

namespace UniMutation.Editor.Protocol
{
    /// <summary>
    /// The mutant switch that the worker added to one target. The field names are the worker's protocol names.
    /// </summary>
    [Serializable]
    internal sealed class SwitchData
    {
        public string assemblyName = "";

        /// <summary>Full name of the switch type the runner sets the active mutant on.</summary>
        public string typeName = "";
    }
}
