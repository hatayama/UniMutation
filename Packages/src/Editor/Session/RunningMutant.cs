using System.Globalization;

namespace UniMutation.Editor.Session
{
    /// <summary>
    /// The mutant that is running in a round of a search for useless tests, where every test has another one. It is written to a
    /// file before each test, so that an Editor that freezes leaves it behind.
    /// </summary>
    internal sealed class RunningMutant
    {
        public RunningMutant(int mutantId, string testName)
        {
            MutantId = mutantId;
            TestName = testName;
        }

        /// <summary>Below 0 when no mutant is to blame for what happens while the test runs.</summary>
        public int MutantId { get; }

        /// <summary>Full name of the test that runs with the mutant, or "" when no test is to be named with it.</summary>
        public string TestName { get; }

        public string ToText()
        {
            // The name comes last, because it can have line breaks.
            return MutantId.ToString(CultureInfo.InvariantCulture) + "\n" + TestName;
        }

        /// <summary>
        /// Reads what <see cref="ToText"/> wrote, or returns null when <paramref name="text"/> does not have the whole id.
        /// </summary>
        public static RunningMutant ParseOrNull(string text)
        {
            int end = text.IndexOf('\n');
            if (end < 0 || !int.TryParse(text.Substring(0, end), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int mutantId))
            {
                return null;
            }

            return new RunningMutant(mutantId, text.Substring(end + 1));
        }
    }
}
