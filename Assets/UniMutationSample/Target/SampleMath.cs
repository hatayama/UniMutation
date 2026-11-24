using System.ComponentModel;

namespace UniMutationSample
{
    /// <summary>
    /// Plain arithmetic and comparisons used as mutation targets by the UniMutation end-to-end test.
    /// </summary>
    public static class SampleMath
    {
        public const int ConstLimit = 10 + 5;
        public static readonly int StaticThreshold = 3 * 2;

        public static int Add(int a, int b)
        {
            return a + b;
        }

        public static bool IsAdult(int age) => age >= 18;

        public static int Max(int a, int b)
        {
            if (a > b)
            {
                return a;
            }

            return b;
        }

        public static bool BothPositive(int a, int b)
        {
            return a > 0 && b > 0;
        }

        public static bool IsEnabled(bool flag)
        {
            if (!flag)
            {
                return false;
            }

            return true;
        }

        [DefaultValue(1 + 1)]
        public static string Classify(int value)
        {
            switch (value)
            {
                case ConstLimit + 1:
                    return "sixteen";
                default:
                    return "other";
            }
        }
    }

    /// <summary>
    /// Money value with only an addition operator, so a subtraction mutant cannot compile.
    /// </summary>
    public readonly struct Money
    {
        public readonly int Cents;

        public Money(int cents)
        {
            Cents = cents;
        }

        public static Money operator +(Money left, Money right)
        {
            return new Money(left.Cents + right.Cents);
        }

        public static Money Sum(Money left, Money right) => left + right;
    }
}

