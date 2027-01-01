using System;

namespace UniMutationSample
{
    /// <summary>
    /// Values that are made once in each Editor and then kept, so the UniMutation end-to-end test sees that no test is blamed for not
    /// noticing a mutant that came too late.
    /// </summary>
    public static class SampleTable
    {
        private static readonly int Width = Measure(3);
        private static readonly Lazy<int> Height = new Lazy<int>(MeasureHeight);

        /// <summary>From a method that only the initial value of a static field calls.</summary>
        public static int GetWidth() => Width;

        /// <summary>From a method that runs when the value is needed for the first time.</summary>
        public static int GetHeight() => Height.Value;

        private static int Measure(int size)
        {
            return size * 4 + 1;
        }

        private static int MeasureHeight()
        {
            return Width - 6;
        }
    }
}
