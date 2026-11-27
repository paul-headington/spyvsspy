using NUnit.Framework;
using Spy.Core;

namespace Spy.Tests
{
    public class LocalProfileTests
    {
        [TestCase("  Bob  ", "Bob")]
        [TestCase("<b>Evil</b>", "bEvil/b")]
        [TestCase("Tab\tName", "TabName")]
        [TestCase("", "")]
        [TestCase(null, "")]
        public void SanitizeCleansNames(string input, string expected) =>
            Assert.That(LocalProfile.Sanitize(input), Is.EqualTo(expected));

        [Test]
        public void SanitizeCapsLength() =>
            Assert.That(LocalProfile.Sanitize(new string('x', 50)).Length, Is.EqualTo(LocalProfile.MaxNameLength));
    }
}
