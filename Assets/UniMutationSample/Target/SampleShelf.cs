using UnityEngine;

namespace UniMutationSample
{
    /// <summary>
    /// Code that throws or logs an error with its mutants, so even a test that checks nothing fails with them.
    /// </summary>
    public static class SampleShelf
    {
        private static readonly string[] Items = { "first", "second" };

        public static string Take(int number)
        {
            return Items[number - 1];
        }

        public static void Report(int missing)
        {
            if (missing > 0)
            {
                Debug.LogError("items are missing");
            }
        }

        public static string Hold(string item)
        {
            Debug.Assert(item != null, "item must not be null.");
            return item;
        }
    }
}
