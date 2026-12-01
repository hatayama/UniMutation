using System;

namespace UniMutation.Editor.Settings
{
    /// <summary>
    /// The saved settings could not be read, because the file is not settings JSON.
    /// </summary>
    internal sealed class SettingsLoadException : Exception
    {
        public SettingsLoadException(string message, Exception innerException)
            : base(message, innerException)
        {
        }
    }
}
