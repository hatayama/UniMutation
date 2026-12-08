namespace UniMutation.Worker.Protocol
{
    /// <summary>
    /// The switch that was added to one target.
    /// </summary>
    internal sealed class SwitchRecord
    {
        public string AssemblyName { get; set; } = "";

        /// <summary>Full name of the switch type the editor sets the active mutant on.</summary>
        public string TypeName { get; set; } = "";
    }
}
