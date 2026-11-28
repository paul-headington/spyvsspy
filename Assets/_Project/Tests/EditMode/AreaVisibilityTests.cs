using NUnit.Framework;
using Spy.Networking;

namespace Spy.Tests
{
    public class AreaVisibilityTests
    {
        [TestCase(0, 0, false, false, true, TestName = "Same area is visible")]
        [TestCase(0, 1, false, false, false, TestName = "Other area is hidden")]
        [TestCase(1, 1, false, true, false, TestName = "Object in transit is hidden")]
        [TestCase(0, 2, true, false, true, TestName = "Own player always visible")]
        [TestCase(0, 2, true, true, true, TestName = "Own player visible while travelling")]
        public void ShouldSee(int viewerArea, int objectArea, bool own, bool inTransit, bool expected) =>
            Assert.That(AreaVisibility.ShouldSee(viewerArea, objectArea, own, inTransit), Is.EqualTo(expected));
    }
}
