namespace UniMutationSample
{
    /// <summary>
    /// Methods that the tests reach in different ways, so the UniMutation end-to-end test sees which tests each mutant
    /// runs with.
    /// </summary>
    public static class SampleReach
    {
        /// <summary>No test calls this.</summary>
        public static int Untested(int a) => a + 1;

        /// <summary>Only a one-time setup calls this.</summary>
        public static int Prepare(int a) => a * 2;

        /// <summary>Test cases with special characters in their names call this.</summary>
        public static int Triple(int a) => a * 3;

        /// <summary>Only a test whose name is another one in every run calls this.</summary>
        public static int Quadruple(int a) => a * 4;

        /// <summary>Only the source of a test case calls this, once, before any test runs.</summary>
        public static int Operand(int a) => a * 5;
    }
}
