namespace UniMutation.Worker.Generation
{
    /// <summary>
    /// The switch file to add to one target.
    /// </summary>
    internal sealed class GeneratedSwitch
    {
        public GeneratedSwitch(string assemblyName, string typeName, string path, string text)
        {
            AssemblyName = assemblyName;
            TypeName = typeName;
            Path = path;
            Text = text;
        }

        public string AssemblyName { get; }

        /// <summary>Full name of the switch type.</summary>
        public string TypeName { get; }

        /// <summary>Absolute path of the file.</summary>
        public string Path { get; }

        public string Text { get; }
    }
}
