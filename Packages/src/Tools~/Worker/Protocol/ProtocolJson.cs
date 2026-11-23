using System.IO;
using System.Text.Json;

namespace UniMutation.Worker.Protocol
{
    /// <summary>
    /// Reads and writes the JSON files exchanged with the editor, with camelCase names to match the editor's fields.
    /// </summary>
    internal static class ProtocolJson
    {
        private static readonly JsonSerializerOptions Options = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        };

        public static T Read<T>(string path)
        {
            string text = File.ReadAllText(path);
            T? value = JsonSerializer.Deserialize<T>(text, Options);
            if (value == null)
            {
                throw new InvalidDataException("The JSON file holds null: " + path);
            }

            return value;
        }

        /// <summary>
        /// Writes through a temporary file and then replaces <paramref name="path"/>, so a reader never sees a half
        /// written file.
        /// </summary>
        public static void Write<T>(string path, T value)
        {
            string temporaryPath = path + ".tmp";
            File.WriteAllText(temporaryPath, JsonSerializer.Serialize(value, Options));
            File.Move(temporaryPath, path, true);
        }
    }
}
