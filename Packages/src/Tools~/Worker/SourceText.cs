using System.IO;
using System.Text;

namespace UniMutation.Worker
{
    /// <summary>
    /// Reads source bytes into text the way Unity does, so positions taken from the text match what Unity compiles.
    /// </summary>
    internal static class SourceText
    {
        /// <summary>
        /// Decodes with byte order mark detection and UTF-8 as the default; the byte order mark is not part of the text.
        /// </summary>
        public static string Decode(byte[] bytes)
        {
            using StreamReader reader = new StreamReader(new MemoryStream(bytes), Encoding.UTF8, true);
            return reader.ReadToEnd();
        }
    }
}
