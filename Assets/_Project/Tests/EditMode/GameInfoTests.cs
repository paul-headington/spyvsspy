using NUnit.Framework;
using Spy.Core;

namespace Spy.Tests
{
    public class GameInfoTests
    {
        [Test]
        public void PlayerLimitsAreValid()
        {
            Assert.That(GameInfo.MinPlayers, Is.GreaterThanOrEqualTo(4));
            Assert.That(GameInfo.MaxPlayers, Is.GreaterThanOrEqualTo(GameInfo.MinPlayers));
        }
    }
}
