namespace UniMutationSample
{
    /// <summary>
    /// Keeps a value for as long as the Editor runs, so the UniMutation end-to-end test sees what happens after a mutant that
    /// leaves a wrong one behind.
    /// </summary>
    public static class SampleState
    {
        public static bool IsOpen { get; private set; }

        public static void Close()
        {
            IsOpen = false;
        }
    }
}
