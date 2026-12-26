using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;

namespace UniMutation.Editor.Running
{
    /// <summary>
    /// Tells a test that found something wrong from one that failed only because the code under test threw an exception or
    /// logged an error. The second fails without checking anything, so it says little about what the test is worth.
    /// </summary>
    internal sealed class FailureSource
    {
        private const string UncaughtException = "Failed:Error";
        private const string UnexpectedLog = "Unhandled log message:";

        // What the test framework puts in front of the message when a test failed in one of these.
        private static readonly string[] Places = { "OneTimeSetUp: ", "SetUp : ", "BeforeTest : ", "TearDown : ", "AfterTest : " };

        private static readonly string EndedWait = typeof(ThreadInterruptedException).FullName;

        // What can stand behind the name of a type in a stack trace: a member, a nested type or type arguments.
        private static readonly char[] TypeNameEnds = { '.', '+', '[' };

        private readonly HashSet<string> targetTypes;
        private readonly HashSet<string> testTypes;

        /// <param name="targetTypes">Full names of the types in the target assemblies. Nested types are not needed.</param>
        /// <param name="testTypes">Full names of the types in the test assemblies. Nested types are not needed.</param>
        public FailureSource(IEnumerable<string> targetTypes, IEnumerable<string> testTypes)
        {
            this.targetTypes = new HashSet<string>(targetTypes, StringComparer.Ordinal);
            this.testTypes = new HashSet<string>(testTypes, StringComparer.Ordinal);
        }

        /// <summary>
        /// Takes the types from the loaded assemblies with the names <paramref name="targets"/> and <paramref name="tests"/>.
        /// </summary>
        public static FailureSource FromLoaded(IEnumerable<string> targets, IEnumerable<string> tests)
        {
            ILookup<string, Assembly> loaded = AppDomain.CurrentDomain.GetAssemblies()
                .ToLookup(assembly => assembly.GetName().Name, StringComparer.OrdinalIgnoreCase);
            return new FailureSource(
                targets.SelectMany(name => loaded[name]).SelectMany(TypeNames), tests.SelectMany(name => loaded[name]).SelectMany(TypeNames));
        }

        /// <summary>
        /// Whether a test failed because an error was logged that it did not expect, given the message from the test framework, which can
        /// be null.
        /// </summary>
        public static bool IsLoggedError(string message)
        {
            return StartsWith(message ?? "", UnexpectedLog);
        }

        /// <summary>
        /// Whether a check failed, given the result state, the message and the stack trace from the test framework; the last two
        /// can be null. An exception that the test itself threw counts as a check, and so does one that cannot be traced to the
        /// targets: the test is then not reported as one that checks nothing.
        /// </summary>
        public bool IsCheck(string resultState, string message, string stackTrace)
        {
            // The log guard turns the stack traces of logs off, so nothing tells who logged. Tests hardly ever log errors to check.
            if (IsLoggedError(message))
            {
                return false;
            }

            if (!resultState.StartsWith(UncaughtException, StringComparison.Ordinal))
            {
                return true;
            }

            // The guard of endless waits throws it into whatever waits, which is often the test itself.
            if (StartsWith(message ?? "", EndedWait))
            {
                return false;
            }

            // The first line that belongs to either side is the closest to the cause. The lines above it are of libraries, which
            // both of them call.
            foreach (string line in (stackTrace ?? "").Split('\n'))
            {
                string member = MemberOf(line);
                if (StartsWithType(member, testTypes))
                {
                    return true;
                }

                if (StartsWithType(member, targetTypes))
                {
                    return false;
                }
            }

            return true;
        }

        private static bool StartsWith(string message, string text)
        {
            string place = Places.FirstOrDefault(name => message.StartsWith(name, StringComparison.Ordinal)) ?? "";
            return string.CompareOrdinal(message, place.Length, text, 0, text.Length) == 0;
        }

        // "  at A.B.Method (System.Int32 x) [0x00000] in A.cs:1" gives "A.B.Method".
        private static string MemberOf(string line)
        {
            string trimmed = line.Trim();
            string withoutAt = trimmed.StartsWith("at ", StringComparison.Ordinal) ? trimmed.Substring(3) : trimmed;
            int parameters = withoutAt.IndexOf(" (", StringComparison.Ordinal);
            return parameters < 0 ? withoutAt : withoutAt.Substring(0, parameters);
        }

        private static bool StartsWithType(string member, HashSet<string> types)
        {
            for (int end = member.IndexOfAny(TypeNameEnds); end >= 0; end = member.IndexOfAny(TypeNameEnds, end + 1))
            {
                if (types.Contains(member.Substring(0, end)))
                {
                    return true;
                }
            }

            return false;
        }

        private static IEnumerable<string> TypeNames(Assembly assembly)
        {
            return TypesOf(assembly).Where(type => type != null && !type.IsNested).Select(type => type.FullName);
        }

        // A type whose base is in a missing assembly cannot be loaded, and then it is not in a stack trace either.
        private static Type[] TypesOf(Assembly assembly)
        {
            try
            {
                return assembly.GetTypes();
            }
            catch (ReflectionTypeLoadException exception)
            {
                return exception.Types;
            }
        }
    }
}
