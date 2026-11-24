using UnityEngine;

namespace UniMutationSample
{
    /// <summary>
    /// Loops and recursion whose mutants never finish, used to check each runaway-mutant safeguard.
    /// </summary>
    public static class SampleLoops
    {
        public static long CountUp(long n)
        {
            long count = 0;
            for (long i = 0; i < n; i = i + 1)
            {
                count = count + 1;
            }

            return count;
        }

        public static int Depth(int n)
        {
            if (n <= 0)
            {
                return 0;
            }

            return Depth(n - 1) + 1;
        }

        public static int Step(int value)
        {
            return value + 1;
        }

        public static long Limit()
        {
            return 3 + 5;
        }

        public static int FrameTarget()
        {
            return 1 + 2;
        }

        public static long WarnEach(long count)
        {
            long warned = 0;
            for (long i = 0; i < count; i = i + 1)
            {
                Debug.LogWarning("sample warning");
                warned = warned + 1;
            }

            return warned;
        }
    }
}

