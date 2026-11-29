using System.Linq;
using NUnit.Framework;
using Spy.Missions;
using UnityEditor;

namespace Spy.Tests
{
    /// <summary>The mission content itself: four items each, every item used, steps that make sense, rivals for all.</summary>
    public class MissionContentTests
    {
        static MissionCatalog Catalog =>
            AssetDatabase.LoadAssetAtPath<MissionCatalog>("Assets/_Project/ScriptableObjects/MissionCatalog.asset");

        static MissionDefinition[] Missions => Catalog.missions;

        [Test]
        public void CatalogHasEightMissions()
        {
            Assert.That(Catalog, Is.Not.Null);
            Assert.That(Missions.Length, Is.EqualTo(8));
            Assert.That(Missions.All(m => m != null), Is.True);
        }

        [Test]
        public void EveryItemAndMadeThingHasAnIcon()
        {
            foreach (var item in Catalog.items)
                Assert.That(item.icon, Is.Not.Null, $"{item.displayName} has no icon in Art/Items");
            var made = Missions.SelectMany(m => m.steps).Select(s => s.produces).Where(p => !string.IsNullOrEmpty(p)).Distinct().ToList();
            Assert.That(made.Count, Is.EqualTo(7));
            foreach (var thing in made)
                Assert.That(Catalog.MadeIcon(thing), Is.Not.Null, $"{thing} has no icon in Art/Items");
        }

        [Test]
        public void EveryMissionHasExactlyFourDistinctItems()
        {
            foreach (var m in Missions)
            {
                Assert.That(m.items.Length, Is.EqualTo(MissionDefinition.ItemsPerMission), m.title);
                Assert.That(m.items.Distinct().Count(), Is.EqualTo(MissionDefinition.ItemsPerMission), $"{m.title} repeats an item");
                Assert.That(m.items.All(i => Catalog.IndexOf(i) >= 0), Is.True, $"{m.title} uses an item missing from the catalog");
            }
        }

        [Test]
        public void StepsUseExactlyTheMissionsItems()
        {
            foreach (var m in Missions)
            {
                var used = m.steps.SelectMany(s => s.uses).Distinct().ToList();
                Assert.That(used, Is.EquivalentTo(m.items), $"{m.title}: steps should use all four items and nothing else");
                // Every item is used up by some step, so it counts as done on the HUD.
                foreach (var item in m.items)
                    Assert.That(m.steps.Any(s => s.consumes && s.uses.Contains(item)), Is.True, $"{m.title}: {item.displayName} is never used up");
            }
        }

        [Test]
        public void StepsNeedOnlyWhatEarlierStepsMade()
        {
            foreach (var m in Missions)
            {
                Assert.That(m.steps.Count, Is.GreaterThanOrEqualTo(2), m.title);
                Assert.That(m.steps.Last().kind, Is.EqualTo(StepKind.Extract), $"{m.title} should end with a getaway");
                var made = new System.Collections.Generic.List<string>();
                foreach (var s in m.steps)
                {
                    if (!string.IsNullOrEmpty(s.needs))
                    {
                        Assert.That(made, Does.Contain(s.needs), $"{m.title}: '{s.verb}' needs {s.needs} before it's made");
                        made.Remove(s.needs);
                    }
                    if (!string.IsNullOrEmpty(s.produces)) made.Add(s.produces);
                    Assert.That(s.kind == StepKind.Prepare || s.kind == StepKind.Extract || !string.IsNullOrEmpty(s.site), Is.True,
                        $"{m.title}: job '{s.verb}' has no site");
                }
                Assert.That(made, Is.Empty, $"{m.title} makes something it never uses");
            }
        }

        [Test]
        public void EverySpyHasARivalWhenAllMissionsAreDealt()
        {
            var items = Missions.Select(m => m.items.Select(Catalog.IndexOf).ToArray()).ToList();
            Assert.That(MissionGenerator.EverySpyHasARival(items, Enumerable.Range(0, items.Count).ToArray()), Is.True);
        }
    }
}
