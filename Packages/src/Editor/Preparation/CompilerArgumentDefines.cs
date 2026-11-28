using System.Collections.Generic;
using System.Linq;

namespace UniMutation.Editor.Preparation
{
    /// <summary>
    /// Reads the define symbols that compiler arguments add, such as the additional compiler arguments of the Player
    /// settings.
    /// </summary>
    internal static class CompilerArgumentDefines
    {
        private static readonly char[] Separators = { ';', ',' };

        /// <summary>
        /// The symbols of each <c>-define:</c> or <c>-d:</c> argument, in order. The compiler also takes the options
        /// with <c>/</c> and in any case, and a value with several symbols separated by <c>;</c> or <c>,</c>.
        /// </summary>
        public static IReadOnlyList<string> Parse(IEnumerable<string> arguments)
        {
            List<string> defines = new List<string>();
            foreach (string argument in arguments)
            {
                string option = argument.Trim();
                int colon = option.IndexOf(':');
                if (colon < 2 || (option[0] != '-' && option[0] != '/'))
                {
                    continue;
                }

                string name = option.Substring(1, colon - 1).ToLowerInvariant();
                if (name != "d" && name != "define")
                {
                    continue;
                }

                defines.AddRange(option.Substring(colon + 1).Split(Separators).Select(symbol => symbol.Trim()).Where(symbol => symbol.Length > 0));
            }

            return defines;
        }
    }
}
