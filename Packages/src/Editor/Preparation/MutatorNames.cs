using System.Linq;

namespace UniMutation.Editor.Preparation
{
    /// <summary>
    /// The mutator types a run can ask the worker for, by their Stryker names.
    /// </summary>
    internal static class MutatorNames
    {
        /// <summary>
        /// Every type the worker accepts.
        /// </summary>
        public static readonly string[] All =
        {
            "Arithmetic", "Equality", "Logical", "Boolean", "Bitwise", "Assignment", "Unary", "Update", "String",
            "NullCoalescing", "Conditional", "Checked", "Linq", "Initializer", "Statement", "Block", "Math", "StringMethod",
        };

        /// <summary>
        /// The types a run uses unless it names others: the ones in Stryker's standard level. Math and StringMethod are in
        /// its advanced level, so they are used only when asked for.
        /// </summary>
        public static readonly string[] Default = All.Where(name => name != "Math" && name != "StringMethod").ToArray();
    }
}
