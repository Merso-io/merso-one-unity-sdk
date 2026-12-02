using NUnit.Framework;

namespace Merso.One.Tests
{
    public class RetryPolicyTests
    {
        const double Tolerance = 1e-9;

        [Test]
        public void Delay_DoublesUpToSixtySeconds()
        {
            var expected = new double[] { 1, 2, 4, 8, 16, 32, 60, 60 };
            for (var attempt = 0; attempt < expected.Length; attempt++)
            {
                Assert.AreEqual(expected[attempt], RetryPolicy.DelaySeconds(attempt, null, 0.5), Tolerance, "attempt " + attempt);
            }
        }

        [Test]
        public void Delay_JitterStaysWithinTwentyPercent()
        {
            Assert.AreEqual(6.4, RetryPolicy.DelaySeconds(3, null, 0), Tolerance);
            Assert.AreEqual(9.6, RetryPolicy.DelaySeconds(3, null, 1), Tolerance);
            Assert.AreEqual(48, RetryPolicy.DelaySeconds(10, null, 0), Tolerance);
            Assert.AreEqual(72, RetryPolicy.DelaySeconds(10, null, 1), Tolerance);
        }

        [Test]
        public void Delay_RetryAfterWins()
        {
            Assert.AreEqual(7, RetryPolicy.DelaySeconds(5, 7, 0), Tolerance);
            Assert.AreEqual(0, RetryPolicy.DelaySeconds(5, 0, 1), Tolerance);
        }

        [Test]
        public void Delay_HugeAttemptStaysCapped()
        {
            Assert.AreEqual(60, RetryPolicy.DelaySeconds(int.MaxValue, null, 0.5), Tolerance);
        }
    }
}
