using System.Collections;
using System.Linq;
using NUnit.Framework;
using Spy.Appearance;
using Spy.Items;
using Spy.Map;
using Spy.Missions;
using Spy.Networking;
using Spy.NPC;
using Spy.Player;
using Spy.UI;
using UnityEngine;
using UnityEngine.TestTools;

namespace Spy.Tests
{
    /// <summary>The city map: a picture of the city marked with you, your next step and your item hints.</summary>
    public class MapTests : HostTestBase
    {
        MatchManager Match => MatchManager.Instance;
        PlayerMission Mission => HostPlayer.GetComponent<PlayerMission>();

        IEnumerator StartMatch(string title)
        {
            Match.Seed = 7;
            Match.ForceMission = System.Array.FindIndex(Match.Catalog.missions, m => m.title == title);
            Match.BriefingSeconds = 0.2f;
            Assert.That(Match.ServerStartMatch(out var error), Is.True, error);
            yield return WaitFor(() => Mission.Phase == MatchPhase.Hunt && Mission.Hints.Length == 4, "the hunt");
            yield return null;
        }

        [UnityTest]
        public IEnumerator MapMarksYouYourNextStepAndYourHints()
        {
            yield return StartHostInGame();
            yield return StartMatch("Safe Cracker");
            var m = Mission;
            var markers = CityMap.MarkersFor(m);
            var city = Area.Get(Area.City).Bounds;

            var you = markers.Single(k => k.kind == CityMap.MarkerKind.You);
            Assert.That(Vector2.Distance(you.position, HostPlayer.transform.position), Is.LessThan(0.01f));

            // Safe Cracker starts at the townhouse door, out in the street.
            var step = markers.Single(k => k.kind == CityMap.MarkerKind.Step);
            Assert.That(step.position, Is.EqualTo(MissionSite.Get(PlayerInteract.CurrentStep(m).site).Position));
            Assert.That(MissionSite.Get(PlayerInteract.CurrentStep(m).site).AreaId, Is.EqualTo(Area.City));
            Assert.That(step.label, Is.EqualTo(PlayerInteract.CurrentStep(m).verb));

            // One pin per item still needed, at the place its hint names, all on the city map.
            var items = markers.Where(k => k.kind == CityMap.MarkerKind.Item).ToList();
            Assert.That(items.Count, Is.EqualTo(4));
            for (int i = 0; i < 4; i++)
            {
                var spot = HidingSpot.Get(Match.SpotsHolding(m.MissionItems[i]).First());
                var pin = items.Single(k => k.label == Match.Catalog.ItemName(m.MissionItems[i]));
                Assert.That(city.Contains(pin.position), Is.True, $"{pin.label} pinned off the map at {pin.position}");
                if (spot.AreaId == Area.City)
                    Assert.That(Vector2.Distance(pin.position, spot.Position), Is.LessThan(12f), $"{pin.label} is pinned far from its alley");
                else
                    Assert.That(Door.All.Any(d => d.AreaId == Area.City && d.Target != null && d.Target.AreaId == spot.AreaId &&
                                                  d.Position == pin.position), Is.True, $"{pin.label} should be pinned at its building's door");
            }

            // Every enterable building is named on the map.
            var buildings = markers.Where(k => k.kind == CityMap.MarkerKind.Building).Select(k => k.label).ToList();
            Assert.That(buildings, Does.Contain("Café").And.Contain("Museum").And.Contain("Office").And.Contain("Townhouse"));
        }

        [UnityTest]
        public IEnumerator RoomMenuTucksAwayWhenTheMatchStarts()
        {
            yield return StartHostInGame();
            yield return WaitFor(() => Mission.Phase == MatchPhase.Lobby, "the lobby");
            GameHud.RoomMenuOpen = false;
            Assert.That(GameHud.RoomMenuMinimised(Mission), Is.False, "The room menu is open in the lobby");

            yield return StartMatch("Safe Cracker");
            Assert.That(GameHud.RoomMenuMinimised(Mission), Is.True, "The room menu shrinks to an icon in a match");
            GameHud.RoomMenuOpen = true; // Tab, or clicking the icon
            Assert.That(GameHud.RoomMenuMinimised(Mission), Is.False);
            GameHud.RoomMenuOpen = false;
        }

        [Test]
        public void BriefcaseArtLoads()
        {
            var art = MissionBriefcase.Art;
            Assert.That(art, Is.Not.Null, "Resources/UI/Briefcase.png is missing");
            Assert.That(art.width / (float)art.height, Is.EqualTo(MissionBriefcase.Aspect).Within(0.01f));
        }

        [UnityTest]
        public IEnumerator InsideABuildingYouShowAtItsDoor()
        {
            yield return StartHostInGame();
            var street = Door.All.First(d => d.AreaId == Area.City && d.Target != null && Area.NameOf(d.Target.AreaId) == "Café");
            var member = HostPlayer.GetComponent<AreaMember>();
            yield return MoveHostTo(street.Target.ArrivalPoint);
            member.ServerChangeArea(street.Target.AreaId);
            yield return WaitFor(() => !member.InTransit && member.CurrentArea == street.Target.AreaId, "arrival in the Café");

            var you = CityMap.MarkersFor(Mission).Single(k => k.kind == CityMap.MarkerKind.You);
            Assert.That(you.position, Is.EqualTo(street.Position));
        }

        [UnityTest]
        public IEnumerator PictureShowsTheCityWithoutPeople()
        {
            yield return StartHostInGame();
            yield return WaitFor(() => NpcAgent.All.Count >= 20, "the pedestrians to spawn");
            yield return null;

            CityMap.Toggle();
            Assert.That(CityMap.IsOpen, Is.True);
            var pic = CityMap.Picture;
            Assert.That(pic, Is.Not.Null);
            var city = Area.Get(Area.City).Bounds;
            Assert.That(CityMap.PictureBounds, Is.EqualTo(city));
            Assert.That(pic.width, Is.EqualTo(Mathf.RoundToInt(city.width * 5)));

            // Not a blank frame: roads, pavements and roofs make plenty of different colours.
            var colours = pic.GetPixels32().Select(c => (c.r >> 4, c.g >> 4, c.b >> 4)).Distinct().Count();
            Assert.That(colours, Is.GreaterThan(30), "The map picture looks empty");

            // Everyone was hidden only for the photo.
            foreach (var c in Object.FindObjectsByType<CharacterAppearance>())
                Assert.That(c.Body.enabled, Is.True, $"{c.name} was left hidden");
            Assert.That(Object.FindObjectsByType<Camera>().Length, Is.EqualTo(1), "The map camera was left behind");

            CityMap.Toggle();
            Assert.That(CityMap.IsOpen, Is.False);
        }
    }
}
