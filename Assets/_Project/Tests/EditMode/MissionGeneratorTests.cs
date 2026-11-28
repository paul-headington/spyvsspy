using System.Linq;
using NUnit.Framework;
using Spy.Missions;

namespace Spy.Tests
{
    public class MissionGeneratorTests
    {
        // Same shape as the eight starter missions: four items each, linked in a chain by shared items
        // (3 Office uniform, 8 Lockpick, 11 Crowbar, 14 Gloves, 7 Wire cutters, 19 Toolkit).
        static readonly int[][] Missions =
        {
            new[] { 0, 1, 2, 3 },     // The Long Shot
            new[] { 15, 16, 8, 3 },   // The Switch
            new[] { 8, 9, 10, 11 },   // Safe Cracker
            new[] { 12, 13, 14, 11 }, // Cat Burglar
            new[] { 7, 14, 21, 22 },  // Blackout
            new[] { 4, 5, 6, 7 },     // Big Bang
            new[] { 17, 19, 18, 7 },  // Wiretap
            new[] { 23, 24, 20, 19 }, // Getaway
        };

        [Test]
        public void StarterMissionsAllShareSomethingWithAnother() =>
            Assert.That(MissionGenerator.EverySpyHasARival(Missions, Enumerable.Range(0, Missions.Length).ToArray()), Is.True);

        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        [TestCase(5)]
        [TestCase(6)]
        [TestCase(7)]
        [TestCase(8)]
        public void PicksDistinctMissionsWithRivals(int players)
        {
            for (int seed = 1; seed <= 200; seed++)
            {
                var picks = MissionGenerator.PickMissions(Missions, players, new System.Random(seed));
                Assert.That(picks.Length, Is.EqualTo(players));
                Assert.That(picks.Distinct().Count(), Is.EqualTo(players), $"Repeated mission (seed {seed})");
                Assert.That(MissionGenerator.EverySpyHasARival(Missions, picks), Is.True, $"A spy has no rival (seed {seed})");
            }
        }

        [Test]
        public void DealsVaryFromMatchToMatch()
        {
            var deals = Enumerable.Range(1, 100)
                .Select(seed => string.Join(",", MissionGenerator.PickMissions(Missions, 3, new System.Random(seed)).OrderBy(i => i)))
                .Distinct().Count();
            Assert.That(deals, Is.GreaterThanOrEqualTo(5), "Three-player games should see a variety of mission sets");
        }

        [Test]
        public void MorePlayersThanMissionsReusesMissions()
        {
            var picks = MissionGenerator.PickMissions(Missions, 10, new System.Random(3));
            Assert.That(picks.Length, Is.EqualTo(10));
            Assert.That(picks.Distinct().Count(), Is.EqualTo(Missions.Length));
        }

        [Test]
        public void ContestedItemsGetOneCopyFewerThanTheirNeeders()
        {
            // Item 0 wanted by three spies, item 1 by two, the rest by one.
            var copies = MissionGenerator.CopiesNeeded(new[] { new[] { 0, 1, 2 }, new[] { 0, 1, 3 }, new[] { 0, 4 } });
            Assert.That(copies[0], Is.EqualTo(2));
            Assert.That(copies[1], Is.EqualTo(1));
            Assert.That(copies[2], Is.EqualTo(1));
            Assert.That(copies[3], Is.EqualTo(1));
            Assert.That(copies[4], Is.EqualTo(1));
        }
    }
}
