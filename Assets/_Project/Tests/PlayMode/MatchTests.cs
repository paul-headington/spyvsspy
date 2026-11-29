using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Spy.Core;
using Spy.Items;
using Spy.Map;
using Spy.MiniGames;
using Spy.Missions;
using Spy.Networking;
using Spy.Player;
using Spy.UI;
using UnityEngine;
using UnityEngine.TestTools;

namespace Spy.Tests
{
    /// <summary>M3: secret missions with steps: find the items, prepare, do the job, get away.</summary>
    public class MatchTests : HostTestBase
    {
        const int TownhouseStreetDoor = 40;

        MatchManager Match => MatchManager.Instance;
        PlayerMission Mission => HostPlayer.GetComponent<PlayerMission>();

        int MissionIndex(string title)
        {
            int i = System.Array.FindIndex(Match.Catalog.missions, m => m.title == title);
            Assert.That(i, Is.GreaterThanOrEqualTo(0), $"No mission '{title}'");
            return i;
        }

        IEnumerator StartFastMatch(int mission = -1, bool vipAlwaysThere = true, bool miniGames = false)
        {
            Assert.That(Match, Is.Not.Null, "Game scene has no MatchManager");
            Match.Seed = 7;
            Match.ForceMission = mission;
            Match.BriefingSeconds = 0.2f;
            Match.SearchSeconds = 0.2f;
            Match.ActionTimeScale = 0.05f;
            Match.MiniGames = miniGames;
            Match.SetVipTimetable(vipAlwaysThere ? 0f : 9999f, 10000f, 10000f);
            Assert.That(Match.ServerStartMatch(out var error), Is.True, error);
            yield return WaitFor(() => Match.Phase == MatchPhase.Hunt, "the hunt");
        }

        /// <summary>Stands the host at (or just south of) a point, in its area.</summary>
        IEnumerator StandAt(Vector2 target, int areaId, float below = 0f)
        {
            var member = HostPlayer.GetComponent<AreaMember>();
            yield return MoveHostTo(target + Vector2.down * below);
            if (member.CurrentArea != areaId)
            {
                member.ServerChangeArea(areaId);
                yield return WaitFor(() => !member.InTransit, "arrival in the area");
            }
        }

        IEnumerator Collect(int item)
        {
            var pm = Mission;
            if (Match.CarriedBy(pm).Contains(item)) yield break;
            int spotId = Match.SpotsHolding(item).First();
            var spot = HidingSpot.Get(spotId);
            yield return StandAt(spot.Position, spot.AreaId, below: 1f);
            Assert.That(Match.ServerTryStartSearch(pm, spotId, out var error), Is.True, $"{spot.name}: {error}");
            Assert.That(pm.PublicActivity.Value, Is.EqualTo(Activity.Searching), "Searching should be visible to others");
            yield return WaitFor(() => Match.CarriedBy(pm).Contains(item), $"finding {Match.Catalog.ItemName(item)}");
        }

        IEnumerator GoToStep(MissionStep step)
        {
            var pm = Mission;
            if (!string.IsNullOrEmpty(step.site))
            {
                var site = MissionSite.Get(step.site);
                Assert.That(site, Is.Not.Null, $"No site '{step.site}' in the city");
                yield return StandAt(site.Position, site.AreaId);
            }
            else if (step.kind == StepKind.Extract)
            {
                var drop = DropPoint.Get(Match.DropPointOf(pm));
                yield return StandAt(drop.Position, drop.AreaId);
            }
        }

        /// <summary>Plays one mission from the hunt to the win, the way a player would.</summary>
        IEnumerator PlayThrough(MissionDefinition def, int steps = int.MaxValue)
        {
            var pm = Mission;
            for (int i = 0; i < def.steps.Count && i < steps; i++)
            {
                var step = def.steps[i];
                foreach (var item in step.uses) yield return Collect(Match.Catalog.IndexOf(item));
                yield return GoToStep(step);
                Assert.That(Match.ServerTryStartStep(pm, out var error), Is.True, $"{def.title}, '{step.verb}': {error}");
                Assert.That(pm.PublicActivity.Value, Is.EqualTo(Activity.Working));
                int next = i + 1;
                yield return WaitFor(() => Match.StepIndexOf(pm) == next || Match.Phase == MatchPhase.Results, $"{def.title}: '{step.verb}'");
                if (!string.IsNullOrEmpty(step.produces) && next < def.steps.Count)
                    Assert.That(Match.MadeBy(pm), Does.Contain(step.produces));
            }
        }

        [UnityTest]
        public IEnumerator EveryMissionCanBeCompleted()
        {
            yield return StartHostInGame();
            var pm = Mission;
            for (int m = 0; m < Match.Catalog.missions.Length; m++)
            {
                var def = Match.Catalog.missions[m];
                yield return StartFastMatch(m);
                yield return WaitFor(() => pm.HasMission && pm.MissionId == m, $"{def.title}: the briefing reaching the spy");
                Assert.That(pm.Hints.Length, Is.EqualTo(MissionDefinition.ItemsPerMission));

                yield return PlayThrough(def);

                Assert.That(Match.Phase, Is.EqualTo(MatchPhase.Results), $"{def.title} didn't end the match");
                yield return WaitFor(() => pm.YouWon, $"{def.title}: the win");
                foreach (var step in def.steps.Where(s => s.triggers != WorldFlags.None && s.triggers != WorldFlags.VaultBlown))
                    Assert.That(WorldState.HasServer(step.triggers), Is.True, $"{def.title} should have caused {step.triggers}");

                Match.ServerReturnToLobby();
                yield return WaitFor(() => pm.Phase == MatchPhase.Lobby && !pm.HasMission, "the lobby");
                Assert.That(WorldState.Server, Is.EqualTo(WorldFlags.None), "World events should reset between matches");
            }
        }

        [UnityTest]
        public IEnumerator MissingTheDarkMeansNewOrders()
        {
            yield return StartHostInGame();
            int blackout = MissionIndex("Blackout");
            yield return StartFastMatch(blackout);
            Match.BlackoutSeconds = 2f;
            var pm = Mission;
            var def = Match.Catalog.missions[blackout];
            yield return WaitFor(() => pm.HasMission && pm.Phase == MatchPhase.Hunt, "the mission");

            // Cut the power: the HUD counts down to the lights coming back, and nags you to get away.
            yield return PlayThrough(def, steps: 1);
            Assert.That(WorldState.HasServer(WorldFlags.Blackout), Is.True);
            yield return WaitFor(() => WorldState.HasLocal(WorldFlags.Blackout) && WorldState.BlackoutEndsAt > 0, "the blackout news");
            Assert.That(WorldState.BlackoutEndsAt - Net.ServerTime.Time, Is.InRange(0.0, 2.1), "The countdown is to the end of the blackout");
            Assert.That(GameHud.BlackoutCountdown(pm), Does.Contain("lights back in 0:0").And.Contain("Get away before"));
            // Then dawdle until the lights come back on.
            yield return WaitFor(() => !WorldState.HasServer(WorldFlags.Blackout), "the lights to come back on");

            Assert.That(Match.MissionOf(pm), Is.Not.EqualTo(blackout), "A stranded spy gets a different mission");
            Assert.That(Match.StepIndexOf(pm), Is.Zero);
            Assert.That(Match.MadeBy(pm), Is.Empty);
            yield return WaitFor(() => pm.MissionId == Match.MissionOf(pm), "the new orders reaching the spy");
            Assert.That(pm.NewOrdersReason, Does.Contain("lights"));
            Assert.That(pm.Message, Does.Contain("New orders"));
            Assert.That(pm.StepIndex, Is.Zero);

            // Everything on the new list can be found.
            foreach (var item in Match.Catalog.ItemsOf(Match.MissionOf(pm)))
                Assert.That(Match.SpotsHolding(item).Any() || Match.CarriedBy(pm).Contains(item), Is.True,
                    $"No copy of {Match.Catalog.ItemName(item)} to find");

            // And the new mission can be won.
            var next = Match.Catalog.missions[Match.MissionOf(pm)];
            yield return PlayThrough(next);
            yield return WaitFor(() => pm.YouWon, "winning on the new orders");
        }

        [UnityTest]
        public IEnumerator ALostItemTurnsUpAgain()
        {
            yield return StartHostInGame();
            int mission = MissionIndex("Safe Cracker");
            yield return StartFastMatch(mission);
            Match.RespawnSeconds = 0.3f;
            var pm = Mission;
            yield return WaitFor(() => pm.HasMission && pm.Phase == MatchPhase.Hunt, "the mission");
            int item = Match.Catalog.ItemsOf(mission)[0];

            Match.ServerRemoveHidden(item);
            Assert.That(Match.SpotsHolding(item).Any(), Is.False);
            yield return WaitFor(() => Match.SpotsHolding(item).Any(), "a fresh copy to be hidden", 5f);
            Assert.That(Match.MissionOf(pm), Is.EqualTo(mission), "A missing item is replaced, not a failed mission");
        }

        [UnityTest]
        public IEnumerator NewOrdersAreAMissionYouHaventFailed()
        {
            yield return StartHostInGame();
            yield return StartFastMatch(MissionIndex("Blackout"));
            var pm = Mission;
            yield return WaitFor(() => pm.HasMission && pm.Phase == MatchPhase.Hunt, "the mission");
            var failed = new System.Collections.Generic.HashSet<int> { Match.MissionOf(pm) };
            for (int i = 1; i < Match.Catalog.missions.Length; i++)
            {
                Assert.That(Match.ServerFailMission(pm, "Test."), Is.True);
                Assert.That(failed.Add(Match.MissionOf(pm)), Is.True, "Dealt a mission already failed");
            }
        }

        [UnityTest]
        public IEnumerator SearchesAndStepsAreMiniGames()
        {
            yield return StartHostInGame();
            int mission = MissionIndex("Safe Cracker");
            yield return StartFastMatch(mission, miniGames: true);
            var pm = Mission;
            var def = Match.Catalog.missions[mission];
            yield return WaitFor(() => pm.HasMission && pm.Phase == MatchPhase.Hunt, "the mission");

            // A search lasts until you've finished rummaging, however long that takes.
            int lockpick = Match.Catalog.IndexOf(def.steps[0].uses[0]);
            int spotId = Match.SpotsHolding(lockpick).First();
            var spot = HidingSpot.Get(spotId);
            yield return StandAt(spot.Position, spot.AreaId, below: 1f);
            Assert.That(Match.ServerTryStartSearch(pm, spotId, out var error), Is.True, error);
            Assert.That(Match.GameOf(pm), Is.EqualTo(MiniGameKind.Rummage));
            yield return WaitFor(() => pm.BusyGame == MiniGameKind.Rummage && MiniGameRunner.Active, "the rummage to open");
            yield return new WaitForSeconds(0.6f);
            Assert.That(Match.IsBusy(pm), Is.True, "Still rummaging");
            Assert.That(Match.CarriedBy(pm), Has.No.Member(lockpick));
            pm.RequestFinishGame();
            yield return WaitFor(() => Match.CarriedBy(pm).Contains(lockpick), "finding the lockpick once done");
            yield return WaitFor(() => !MiniGameRunner.Active, "the game to close");

            // A perfect player does the rest: each step has a game that suits it.
            MiniGameRunner.Autoplay = true;
            try
            {
                var played = new List<MiniGameKind>();
                for (int i = 0; i < def.steps.Count; i++)
                {
                    var step = def.steps[i];
                    foreach (var item in step.uses) yield return Collect(Match.Catalog.IndexOf(item));
                    yield return GoToStep(step);
                    Assert.That(Match.ServerTryStartStep(pm, out error), Is.True, $"'{step.verb}': {error}");
                    played.Add(Match.GameOf(pm));
                    int next = i + 1;
                    yield return WaitFor(() => Match.StepIndexOf(pm) == next || Match.Phase == MatchPhase.Results, $"'{step.verb}'", 40f);
                }
                Assert.That(played, Is.EqualTo(new[] { MiniGameKind.Lockpick, MiniGameKind.SafeDial, MiniGameKind.Getaway }));
                yield return WaitFor(() => pm.YouWon, "the win");
            }
            finally
            {
                MiniGameRunner.Autoplay = false;
            }
        }

        [UnityTest]
        public IEnumerator AnAbandonedGameStopsTheAction()
        {
            yield return StartHostInGame();
            int mission = MissionIndex("Safe Cracker");
            yield return StartFastMatch(mission, miniGames: true);
            Match.GameTimeoutSeconds = 0.5f;
            var pm = Mission;
            yield return WaitFor(() => pm.HasMission && pm.Phase == MatchPhase.Hunt, "the mission");

            int item = Match.Catalog.IndexOf(Match.Catalog.missions[mission].items[0]);
            var spot = HidingSpot.Get(Match.SpotsHolding(item).First());
            yield return StandAt(spot.Position, spot.AreaId, below: 1f);
            Assert.That(Match.ServerTryStartSearch(pm, spot.Id, out var error), Is.True, error);
            yield return WaitFor(() => !Match.IsBusy(pm), "giving up");
            Assert.That(Match.CarriedBy(pm), Has.No.Member(item), "Nothing found without finishing");
            yield return WaitFor(() => !MiniGameRunner.Active, "the game to close");

            // Giving up yourself (Esc) works the same way.
            Assert.That(Match.ServerTryStartSearch(pm, spot.Id, out error), Is.True, error);
            yield return WaitFor(() => MiniGameRunner.Active, "the rummage to open");
            pm.RequestCancel();
            yield return WaitFor(() => !Match.IsBusy(pm) && !MiniGameRunner.Active, "stopping");
            Assert.That(Match.CarriedBy(pm), Has.No.Member(item));
        }

        [UnityTest]
        public IEnumerator InventoryShowsWhatYouCarryAndMake()
        {
            yield return StartHostInGame();
            int mission = MissionIndex("Safe Cracker");
            yield return StartFastMatch(mission);
            var pm = Mission;
            var def = Match.Catalog.missions[mission];
            int Item(string name) => Match.Catalog.IndexOf(def.items.First(i => i.displayName == name));
            yield return WaitFor(() => pm.HasMission && pm.Phase == MatchPhase.Hunt, "the mission");

            var slots = InventoryBar.SlotsFor(pm);
            Assert.That(slots.Count, Is.EqualTo(4));
            Assert.That(slots.All(s => s.empty), Is.True, "Nothing carried at the start");

            // A find shows up; the lockpick is outlined because the first step (picking the lock) uses it.
            yield return Collect(Item("Stethoscope"));
            yield return Collect(Item("Lockpick"));
            yield return WaitFor(() => pm.Carried.Length == 2, "the client to hear about the finds");
            slots = InventoryBar.SlotsFor(pm);
            Assert.That(slots.Select(s => s.label).Take(2), Is.EquivalentTo(new[] { "Stethoscope", "Lockpick" }));
            Assert.That(slots.Single(s => s.label == "Lockpick").neededNow, Is.True);
            Assert.That(slots.Where(s => !s.empty).All(s => s.icon != null), Is.True, "Every carried item shows its icon");
            Assert.That(slots.Single(s => s.label == "Stethoscope").neededNow, Is.False);
            Assert.That(slots.Count(s => s.empty), Is.EqualTo(2));

            // Pick the lock (uses up the lockpick) and crack the safe: the ledger you made is in the bag, wanted next.
            yield return PlayThrough(def, steps: 2);
            yield return WaitFor(() => pm.Made.Length == 1 && pm.StepIndex == 2, "the client to hear about the ledger");
            slots = InventoryBar.SlotsFor(pm);
            Assert.That(slots.Count, Is.EqualTo(1), string.Join(", ", slots.Select(s => s.label)));
            Assert.That(slots[0].label, Is.EqualTo("Ledger"));
            Assert.That(slots[0].made && slots[0].neededNow, Is.True);
            Assert.That(slots[0].icon, Is.Not.Null, "The ledger shows its icon");
        }

        [UnityTest]
        public IEnumerator BigBangBlowsTheVaultForEveryone()
        {
            yield return StartHostInGame();
            yield return StartFastMatch(MissionIndex("Big Bang"));
            var def = Match.Catalog.Mission(MissionIndex("Big Bang"));
            // Up to and including planting the bomb (not the getaway, which would end the match before the bang).
            yield return PlayThrough(def, steps: 2);
            yield return WaitFor(() => WorldState.HasLocal(WorldFlags.VaultBlown), "the bang to be announced");
        }

        [UnityTest]
        public IEnumerator TheTownhouseStaysLockedUntilSomeonePicksIt()
        {
            yield return StartHostInGame();
            var travel = HostPlayer.GetComponent<PlayerTravel>();
            var door = Door.Get(TownhouseStreetDoor);
            Assert.That(door, Is.Not.Null, "No Townhouse street door");
            Assert.That(door.IsLockedOnServer, Is.True);
            yield return StandAt(door.Position + Vector2.down, Area.City);
            Assert.That(travel.ServerTryUseDoor(TownhouseStreetDoor, out var error), Is.False);
            Assert.That(error, Does.Contain("Locked"));

            yield return StartFastMatch(MissionIndex("Safe Cracker"));
            var lockpick = Match.Catalog.items.First(i => i.displayName == "Lockpick");
            yield return Collect(Match.Catalog.IndexOf(lockpick));
            var site = MissionSite.Get("townhouse-door");
            yield return StandAt(site.Position, Area.City);
            Assert.That(Match.ServerTryStartStep(Mission, out error), Is.True, error);
            yield return WaitFor(() => !door.IsLockedOnServer, "the lock to be picked");

            yield return StandAt(door.Position + Vector2.down, Area.City);
            yield return new WaitForSeconds(0.8f);
            Assert.That(travel.ServerTryUseDoor(TownhouseStreetDoor, out error), Is.True, error);
        }

        [UnityTest]
        public IEnumerator HostRejectsStepsOutOfTurn()
        {
            yield return StartHostInGame();
            int longShot = MissionIndex("The Long Shot");
            var def = Match.Catalog.Mission(longShot);
            yield return StartFastMatch(longShot, vipAlwaysThere: false);
            var pm = Mission;

            // Nothing collected yet.
            Assert.That(Match.ServerTryStartStep(pm, out var error), Is.False);
            Assert.That(error, Does.Contain("You still need"));

            // Assemble the rifle (anywhere).
            foreach (var item in def.steps[0].uses) yield return Collect(Match.Catalog.IndexOf(item));
            Assert.That(Match.ServerTryStartStep(pm, out error), Is.True, error);
            Assert.That(Match.ServerTryStartStep(pm, out error), Is.False, "Two things at once");
            yield return WaitFor(() => Match.StepIndexOf(pm) == 1, "the rifle");
            Assert.That(Match.MadeBy(pm), Does.Contain("Sniper rifle"));

            // The shot needs the uniform, the window and the target.
            foreach (var item in def.steps[1].uses) yield return Collect(Match.Catalog.IndexOf(item));
            Assert.That(Match.ServerTryStartStep(pm, out error), Is.False);
            Assert.That(error, Does.Contain("target"), "Should wait for the VIP");
            Match.SetVipTimetable(0f, 10000f, 10000f);
            yield return WaitFor(() => WorldState.HasServer(WorldFlags.VipPresent), "the VIP");
            Assert.That(Match.ServerTryStartStep(pm, out error), Is.False);
            Assert.That(error, Does.Contain("Office top-floor window"));

            var window = MissionSite.Get(def.steps[1].site);
            yield return StandAt(window.Position, window.AreaId);
            Assert.That(Match.ServerTryStartStep(pm, out error), Is.True, error);

            // Walking away mid-step abandons it.
            yield return MoveHostTo(window.Position + Vector2.right * 6f);
            yield return WaitFor(() => !Match.IsBusy(pm), "the step to be abandoned");
            Assert.That(Match.StepIndexOf(pm), Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator HostRejectsInvalidSearches()
        {
            yield return StartHostInGame();
            Match.BriefingSeconds = 0.5f;
            Match.SearchSeconds = 0.2f;
            Match.MiniGames = false;
            Assert.That(Match.ServerStartMatch(out var error), Is.True, error);
            var pm = Mission;
            var spot = HidingSpot.All.First(s => s.AreaId == Area.City);
            var inside = HidingSpot.All.First(s => s.AreaId != Area.City);

            yield return StandAt(spot.Position, spot.AreaId, below: 1f);
            Assert.That(Match.ServerTryStartSearch(pm, spot.Id, out error), Is.False);
            Assert.That(error, Does.Contain("briefing"));
            yield return WaitFor(() => Match.Phase == MatchPhase.Hunt, "the hunt");

            yield return MoveHostTo(spot.Position + new Vector2(0, -6f));
            Assert.That(Match.ServerTryStartSearch(pm, spot.Id, out error), Is.False);
            Assert.That(error, Does.Contain("Too far"));
            Assert.That(Match.ServerTryStartSearch(pm, inside.Id, out error), Is.False, "Searched an interior from the street");

            yield return StandAt(spot.Position, spot.AreaId, below: 1f);
            Assert.That(Match.ServerTryStartSearch(pm, spot.Id, out error), Is.True, error);
            Assert.That(Match.ServerTryStartSearch(pm, spot.Id, out error), Is.False);
            Assert.That(error, Does.Contain("already"));
        }

        [UnityTest]
        public IEnumerator SpotsSitesAndDropPointsAreReachable()
        {
            yield return StartHostInGame();
            Assert.That(Match.Catalog, Is.Not.Null, "MatchManager has no catalog");
            Assert.That(HidingSpot.All.Count, Is.GreaterThanOrEqualTo(40));
            foreach (var areaId in new[] { 1, 2, 3 })
                Assert.That(HidingSpot.All.Count(s => s.AreaId == areaId), Is.GreaterThanOrEqualTo(3), $"Too few spots in area {areaId}");
            Assert.That(HidingSpot.All.Count(s => s.AreaId == 4), Is.Zero, "The locked Townhouse must not hide items");
            Assert.That(DropPoint.All.Count, Is.GreaterThanOrEqualTo(4));

            foreach (var spot in HidingSpot.All)
            {
                Assert.That(Area.FindAt(spot.Position), Is.EqualTo(spot.AreaId), $"{spot.name} is outside its area");
                Assert.That(Physics2D.OverlapCircle(spot.Position + Vector2.down, 0.35f), Is.Null, $"Nowhere to stand in front of {spot.name}");
            }
            foreach (var drop in DropPoint.All)
            {
                Assert.That(Area.FindAt(drop.Position), Is.EqualTo(drop.AreaId), $"{drop.name} is outside its area");
                Assert.That(Physics2D.OverlapCircle(drop.Position, 0.35f), Is.Null, $"{drop.name} is blocked");
            }

            // Every site a mission names exists, in its area, on open ground.
            foreach (var def in Match.Catalog.missions)
            foreach (var step in def.steps.Where(s => !string.IsNullOrEmpty(s.site)))
            {
                var site = MissionSite.Get(step.site);
                Assert.That(site, Is.Not.Null, $"{def.title}: no site '{step.site}'");
                Assert.That(Area.FindAt(site.Position), Is.EqualTo(site.AreaId), $"{site.name} is outside its area");
                Assert.That(Physics2D.OverlapCircle(site.Position, 0.35f), Is.Null, $"{site.name} is blocked");
            }
        }
    }
}
