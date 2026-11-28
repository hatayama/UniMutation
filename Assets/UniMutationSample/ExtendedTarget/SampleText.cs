using System.Collections.Generic;
using System.Linq;

namespace UniMutationSample
{
    /// <summary>
    /// One method for each mutator type beyond arithmetic, equality, logical and boolean, named after the type, used as
    /// mutation targets by the UniMutation end-to-end test of the extended sample.
    /// </summary>
    public static class SampleText
    {
        public static int Bitwise(int flags, int mask) => flags & mask;

        public static int Assignment(int total, int step)
        {
            total += step;
            return total;
        }

        public static int Unary(int value) => -value;

        public static int Update(int count)
        {
            count++;
            return count;
        }

        public static string String(string name) => "Hello, " + name + "!";

        public static string NullCoalescing(string name) => name ?? "anonymous";

        public static int Conditional(bool high) => high ? 10 : 1;

        public static int Checked(int a, int b) => checked(a + b);

        public static int Linq(int[] values) => values.OrderBy(value => value).First();

        public static int Initializer()
        {
            int[] values = { 1, 2, 3 };
            return values.Length;
        }

        public static List<int> Statement(int value)
        {
            List<int> list = new List<int>();
            list.Add(value);
            return list;
        }

        public static string Block(int value)
        {
            if (value == 0)
            {
                return "zero";
            }

            return "other";
        }

        // The method is named Math, so System.Math is written out in full.
        public static double Math(double value) => System.Math.Floor(value);

        public static string StringMethod(string text) => text.ToUpper();
    }
}
