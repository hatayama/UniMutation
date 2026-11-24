using System;

namespace UniMutation.Editor.Protocol
{
    /// <summary>
    /// One test that ran in the baseline. The field names are the worker's protocol names.
    /// </summary>
    [Serializable]
    internal sealed class TestRecordData
    {
        public string fullName = "";

        /// <summary>Full name of the class that holds the test, or "(unknown)".</summary>
        public string fixture = "";
    }
}
