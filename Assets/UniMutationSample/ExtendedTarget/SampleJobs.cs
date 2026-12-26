using System;

namespace UniMutationSample
{
    /// <summary>
    /// Two mutants of the first method leave a job behind, which fails while the tests of a later mutant run. That is the mutant of the
    /// second method, which no test can notice. So the UniMutation end-to-end test sees that the failure does not count for it.
    /// </summary>
    public static class SampleJobs
    {
        public static void Start(int count, Action job)
        {
            if (count > 0)
            {
                job();
            }
        }

        public static int Same(int number) => number + 0;
    }
}
