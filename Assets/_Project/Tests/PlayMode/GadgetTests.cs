using System.Collections;
using System.Linq;
using NUnit.Framework;
using Spy.Gadgets;
using Spy.Items;
using Spy.Map;
using Spy.Missions;
using Spy.Networking;
using Spy.Player;
using UnityEngine;
using UnityEngine.TestTools;
using G = Spy.Gadgets.Gadgets;

namespace Spy.Tests
{
    /// <summary>M4: gadgets found in hiding spots, and the traps they make.</summary>
    public class GadgetTests : HostTestBase
    {
        static readonly Vector2 OpenRoad = new(-40f, -13f);   // the road between the south and middle rows of blocks

        MatchManager Match => MatchManager.Instance;
        PlayerMission Mission => HostPlayer.GetComponent<PlayerMission>();
        PlayerTraps Traps => HostPlayer.GetComponent<PlayerTraps>();
        PlayerController Controller => HostPlayer.GetComponent<PlayerController>();

        IEnumerator StartFastMatch()
        {
            Match.Seed = 11;
            Match.ForceMission = System.Array.FindIndex(Match.Catalog.missions, m => m.title == "Safe Cracker");
            Match.BriefingSeconds = 0.2f;
            Match.SearchSeconds = 0.2f;
            Match.MiniGames = false;
            Match.ActionTimeScale = 0.05f;
            Match.GadgetRespawnSeconds = 0.3f;
            Match.TrapsHitTheirOwner = false;
            Match.SetVipTimetable(9999f, 10000f, 10000f);
            Assert.That(Match.ServerStartMatch(out var error), Is.True, error);
            yield return WaitFor(() => Match.Phase == MatchPhase.Hunt && Mission.Phase == MatchPhase.Hunt, "the hunt");
            Controller.enabled = true;
        }

        IEnumerator StandAt(Vector2 target, int areaId)
        {
            var member = HostPlayer.GetComponent<AreaMember>();
            yield return MoveHostTo(target);
            if (member.CurrentArea != areaId)
            {
                member.ServerChangeArea(areaId);
                yield return WaitFor(() => !member.InTransit, "arrival in the area");
            }
        }

        IEnumerator Search(HidingSpot spot)
        {
            yield return StandAt(spot.Position + Vector2.down, spot.AreaId);
            Assert.That(Match.ServerTryStartSearch(Mission, spot.Id, out var error), Is.True, error);
            yield return WaitFor(() => !Match.IsBusy(Mission), "the search");
            yield return null;
        }

        IEnumerator Give(GadgetKind kind)
        {
            Match.ServerGiveGadget(Mission, kind);
            yield return WaitFor(() => Traps.Gadget == kind, "the client to hear about the gadget");
        }

        /// <summary>Walk right for a second; how far did we get?</summary>
        IEnumerator Walk(System.Action<float> result)
        {
            Vector2 start = HostPlayer.transform.position;
            Controller.Drive(Vector2.right, false);
            yield return new WaitForSeconds(1f);
            Controller.Drive(Vector2.zero, false);
            yield return new WaitForFixedUpdate();
            result(Vector2.Distance(start, HostPlayer.transform.position));
            Controller.StopDriving();
        }

        IEnumerator WaitForEffect(TrapEffect effect) =>
            WaitFor(() => Traps.Effect.Value == effect && Match.EffectOn(Mission) == effect, $"the {effect} effect");

        // ---------- Content ----------

        [Test]
        public void FifteenGadgetsAllWithArt()
        {
            Assert.That(G.Count, Is.EqualTo(15));
            Assert.That(G.All.Count(g => g.IsTrap), Is.EqualTo(12));
            foreach (var g in G.All)
            {
                Assert.That(G.Icon(g.Kind), Is.Not.Null, $"{g.Name} has no icon in Resources/Gadgets");
                Assert.That(g.Blurb, Is.Not.Empty);
                if (g.IsTrap) Assert.That(g.Effect, Is.Not.EqualTo(TrapEffect.None), g.Name);
            }
            foreach (var fx in new[] { "parcel", "fx-piano", "fx-boxing-glove", "fx-poof", "fx-stink-cloud", "fx-net", "fx-dazed-stars", "fx-mouse", "fx-glue" })
                Assert.That(G.Sprite(fx), Is.Not.Null, fx);
            Assert.That(Resources.Load<GameObject>(LootBag.ResourcePath), Is.Not.Null, "No parcel prefab");
        }

        // ---------- Finding gadgets ----------

        [UnityTest]
        public IEnumerator AsManyGadgetsHiddenAsThereAreSpies()
        {
            yield return StartHostInGame();
            yield return StartFastMatch();
            Assert.That(Match.SpotsWithGadgets.Count(), Is.EqualTo(1), "One spy, so one gadget hidden");

            int spotId = Match.SpotsWithGadgets.First();
            var kind = Match.GadgetIn(spotId);
            yield return Search(HidingSpot.Get(spotId));
            Assert.That(Match.GadgetOf(Mission), Is.EqualTo(kind));
            yield return WaitFor(() => Traps.Gadget == kind, "the client to hear about the gadget");

            // A new one turns up, keeping one in play.
            yield return WaitFor(() => Match.SpotsWithGadgets.Count() == 1, "a replacement gadget");

            // Finding another swaps them: yours goes back in the spot.
            int next = Match.SpotsWithGadgets.First();
            var nextKind = Match.GadgetIn(next);
            yield return Search(HidingSpot.Get(next));
            Assert.That(Match.GadgetOf(Mission), Is.EqualTo(nextKind));
            Assert.That(Match.GadgetIn(next), Is.EqualTo(kind));
        }

        // ---------- Setting traps ----------

        [UnityTest]
        public IEnumerator SetATripwireAndWalkIntoIt()
        {
            yield return StartHostInGame();
            yield return StartFastMatch();
            yield return StandAt(OpenRoad, Area.City);
            yield return Give(GadgetKind.Tripwire);

            Assert.That(Match.ServerTryUseGadget(Mission, out var error), Is.True, error);
            Assert.That(Mission.PublicActivity.Value, Is.EqualTo(Activity.Working), "Setting a trap looks like you're up to something");
            yield return WaitFor(() => Match.TrapCount == 1, "the tripwire to be set");
            Assert.That(Match.GadgetOf(Mission), Is.EqualTo(GadgetKind.None));
            yield return WaitFor(() => Traps.MyTraps.Count == 1, "the owner to hear where their trap is");
            Assert.That(Vector2.Distance(Traps.MyTraps[0].position, OpenRoad), Is.LessThan(0.2f));

            // Your own trap never gets you.
            yield return new WaitForSeconds(0.3f);
            Assert.That(Match.EffectOn(Mission), Is.EqualTo(TrapEffect.None));

            // (Pretend it's a rival's.) Step off and back on: flat on your face, and you can't move.
            yield return StandAt(OpenRoad + Vector2.left * 3f, Area.City);
            Match.TrapsHitTheirOwner = true;
            yield return StandAt(OpenRoad, Area.City);
            yield return WaitForEffect(TrapEffect.Tripped);
            Assert.That(Match.TrapCount, Is.EqualTo(0), "A trap springs once");
            float moved = -1;
            yield return Walk(d => moved = d);
            Assert.That(moved, Is.LessThan(0.2f), "Tripped spies can't walk");
            Assert.That(Match.ServerTryStartSearch(Mission, HidingSpot.All.First().Id, out _), Is.False, "Tripped spies can't search");

            yield return WaitFor(() => Traps.ActiveEffect == TrapEffect.None, "getting back up", 5f);
            yield return Walk(d => moved = d);
            Assert.That(moved, Is.GreaterThan(2f), "Back on your feet");
        }

        [UnityTest]
        public IEnumerator TrapsNeedTheRightPlace()
        {
            yield return StartHostInGame();
            yield return StartFastMatch();

            // Not by a drop point.
            var drop = DropPoint.All.First();
            yield return StandAt(drop.Position, drop.AreaId);
            yield return Give(GadgetKind.GluePot);
            Assert.That(Match.ServerTryUseGadget(Mission, out var error), Is.False);
            Assert.That(error, Does.Contain("drop point"));

            // Not on top of another trap.
            Match.ServerAddTrap(GadgetKind.OilCan, Area.City, OpenRoad + Vector2.right * 0.5f, owner: HostPlayer.OwnerClientId);
            yield return StandAt(OpenRoad, Area.City);
            Assert.That(Match.ServerTryUseGadget(Mission, out error), Is.False);

            // The piano needs a doorway; itching powder needs a hiding spot.
            yield return StandAt(OpenRoad + Vector2.left * 6f, Area.City);
            yield return Give(GadgetKind.PianoRope);
            Assert.That(Match.ServerTryUseGadget(Mission, out error), Is.False);
            Assert.That(error, Does.Contain("door"));
            yield return Give(GadgetKind.ItchingPowder);
            Assert.That(Match.ServerTryUseGadget(Mission, out error), Is.False);
            Assert.That(error, Does.Contain("hiding spot"));

            var door = Door.All.First(d => d.AreaId == Area.City && d.Target != null);
            yield return StandAt(door.Position + Vector2.down * 1.5f, Area.City);
            yield return Give(GadgetKind.PianoRope);
            Assert.That(Match.ServerTryUseGadget(Mission, out error), Is.True, error);
        }

        // ---------- What the traps do ----------

        [UnityTest]
        public IEnumerator GlueSlowsYouDown()
        {
            yield return StartHostInGame();
            yield return StartFastMatch();
            Match.ServerAddTrap(GadgetKind.GluePot, Area.City, OpenRoad);
            yield return StandAt(OpenRoad, Area.City);
            yield return WaitForEffect(TrapEffect.Glued);
            float moved = -1;
            yield return Walk(d => moved = d);
            Assert.That(moved, Is.EqualTo(Controller.WalkSpeed * 0.3f).Within(0.35f), "Glue: a crawl");
        }

        [UnityTest]
        public IEnumerator BananaPeelSkidsYouAlong()
        {
            yield return StartHostInGame();
            yield return StartFastMatch();
            Match.ServerAddTrap(GadgetKind.BananaCrate, Area.City, OpenRoad);
            yield return StandAt(OpenRoad + Vector2.left * 2f, Area.City);
            Controller.Drive(Vector2.right, false);   // walk onto it
            yield return WaitForEffect(TrapEffect.Slipped);
            Controller.Drive(Vector2.zero, false);
            Vector2 at = HostPlayer.transform.position;
            yield return new WaitForSeconds(1f);
            Controller.StopDriving();
            Assert.That(HostPlayer.transform.position.x - at.x, Is.GreaterThan(2f), "Skidded on along the way you were going");
        }

        [UnityTest]
        public IEnumerator StrugglingGetsYouOutOfTheNetSooner()
        {
            yield return StartHostInGame();
            yield return StartFastMatch();
            Match.ServerAddTrap(GadgetKind.BearHugNet, Area.City, OpenRoad);
            yield return StandAt(OpenRoad, Area.City);
            yield return WaitForEffect(TrapEffect.Netted);
            double before = Traps.EffectEndsAt.Value;
            for (int i = 0; i < 3; i++) Match.ServerStruggle(Mission);
            yield return null;
            Assert.That(before - Traps.EffectEndsAt.Value, Is.EqualTo(3 * G.NetMashSeconds).Within(0.05));
        }

        [UnityTest]
        public IEnumerator JackInTheBoxDropsEverythingAndSendsYouHome()
        {
            yield return StartHostInGame();
            yield return StartFastMatch();

            // Find one of your items first.
            int item = Mission.MissionItems[0];
            var itemSpot = HidingSpot.Get(Match.SpotsHolding(item).First());
            yield return Search(itemSpot);
            Assert.That(Match.CarriedBy(Mission), Does.Contain(item));

            // A rigged spot (with nothing else in it).
            var rigged = HidingSpot.All.First(s => s.AreaId == Area.City && Match.ItemIn(s.Id) < 0 && Match.GadgetIn(s.Id) == GadgetKind.None);
            Match.ServerAddTrap(GadgetKind.JackInTheBox, Area.City, rigged.Position, rigged.Id);
            yield return StandAt(rigged.Position + Vector2.down, Area.City);
            Vector2 fellAt = HostPlayer.transform.position;
            Assert.That(Match.ServerTryStartSearch(Mission, rigged.Id, out var error), Is.True, error);
            yield return WaitForEffect(TrapEffect.Punched);

            // Everything you carried is in a parcel where you fell, for anyone to grab.
            Assert.That(Match.CarriedBy(Mission), Is.Empty);
            int bagId = Match.BagIds.Single();
            Assert.That(Match.ItemsInBag(bagId), Does.Contain(item));
            yield return WaitFor(() => LootBag.Get(bagId) != null, "the parcel to appear");
            Assert.That(Vector2.Distance(LootBag.Get(bagId).Position, fellAt), Is.LessThan(0.5f));

            // Back at your safehouse.
            yield return WaitFor(() => Match.EffectOn(Mission) == TrapEffect.None, "the respawn", 6f);
            yield return WaitFor(() => Vector2.Distance(HostPlayer.transform.position, Match.SafehouseOf(Mission)) < 0.5f, "arriving at the safehouse");

            // Go back and pick it up.
            yield return StandAt(LootBag.Get(bagId).Position + Vector2.down * 0.5f, Area.City);
            Assert.That(Match.ServerTryPickUpBag(Mission, bagId, out error), Is.True, error);
            yield return WaitFor(() => Match.CarriedBy(Mission).Contains(item), "getting the item back");
            Assert.That(Match.BagIds, Is.Empty, "An emptied parcel disappears");
        }

        [UnityTest]
        public IEnumerator FakeParcelLooksLikeLootAndGoesBoom()
        {
            yield return StartHostInGame();
            yield return StartFastMatch();
            Match.ServerAddTrap(GadgetKind.FakeParcel, Area.City, OpenRoad);
            yield return WaitFor(() => LootBag.All.Count == 1, "the fake parcel to appear");
            var bag = LootBag.All.First();
            yield return StandAt(OpenRoad + Vector2.down * 0.5f, Area.City);
            Assert.That(Match.ServerTryPickUpBag(Mission, bag.Id.Value, out var error), Is.True, error);
            yield return WaitForEffect(TrapEffect.BlownUp);
            yield return WaitFor(() => LootBag.All.Count == 0, "the fake parcel to go");
        }

        [UnityTest]
        public IEnumerator ExplodingCigarGetsYouIfYouDontRun()
        {
            yield return StartHostInGame();
            yield return StartFastMatch();
            var rigged = HidingSpot.All.First(s => s.AreaId == Area.City && Match.ItemIn(s.Id) < 0 && Match.GadgetIn(s.Id) == GadgetKind.None);
            Match.ServerAddTrap(GadgetKind.ExplodingCigar, Area.City, rigged.Position, rigged.Id);
            yield return Search(rigged);
            yield return WaitForEffect(TrapEffect.Smoking);
            yield return WaitForEffect(TrapEffect.BlownUp);   // stood still
        }

        // ---------- Counters ----------

        [UnityTest]
        public IEnumerator UmbrellaTakesTheHit()
        {
            yield return StartHostInGame();
            yield return StartFastMatch();
            yield return Give(GadgetKind.SpareUmbrella);
            Match.ServerAddTrap(GadgetKind.Tripwire, Area.City, OpenRoad);
            yield return StandAt(OpenRoad, Area.City);
            yield return WaitFor(() => Match.TrapCount == 0, "the tripwire to spring");
            Assert.That(Match.EffectOn(Mission), Is.EqualTo(TrapEffect.None));
            Assert.That(Match.GadgetOf(Mission), Is.EqualTo(GadgetKind.None), "The umbrella is used up");
        }

        [UnityTest]
        public IEnumerator MagnifyingGlassSpotsTrapsAndTheKitDisarmsThem()
        {
            yield return StartHostInGame();
            yield return StartFastMatch();
            Vector2 trapAt = OpenRoad + Vector2.right * 4f;
            int id = Match.ServerAddTrap(GadgetKind.StinkBomb, Area.City, trapAt);
            Match.ServerAddTrap(GadgetKind.OilCan, Area.City, OpenRoad + Vector2.right * 40f);   // too far to see

            yield return StandAt(OpenRoad, Area.City);
            Assert.That(Traps.VisibleTraps().Any(), Is.False, "Rivals' traps are invisible");
            yield return Give(GadgetKind.MagnifyingGlass);
            Assert.That(Match.ServerTryUseGadget(Mission, out var error), Is.True, error);
            yield return WaitFor(() => Traps.VisibleTraps().Any(), "the magnifying glass to show the trap");
            Assert.That(Traps.VisibleTraps().Single().id, Is.EqualTo(id), "Only traps nearby");
            Assert.That(Match.GadgetOf(Mission), Is.EqualTo(GadgetKind.None), "The glass is used up");

            // The kit senses it up close, disarms it, and the trap is yours.
            yield return Give(GadgetKind.DefusingKit);
            yield return StandAt(trapAt + Vector2.left * 1.1f, Area.City);
            Assert.That(Match.ServerTryDisarm(Mission, id, out error), Is.True, error);
            yield return WaitFor(() => Match.GadgetOf(Mission) == GadgetKind.StinkBomb, "the disarm");
            Assert.That(Match.Traps.Any(t => t.id == id), Is.False);
            Assert.That(Match.EffectOn(Mission), Is.EqualTo(TrapEffect.None));
        }

        [UnityTest]
        public IEnumerator EndingTheMatchClearsTraps()
        {
            yield return StartHostInGame();
            yield return StartFastMatch();
            Match.ServerAddTrap(GadgetKind.FakeParcel, Area.City, OpenRoad);
            Match.ServerAddTrap(GadgetKind.GluePot, Area.City, OpenRoad + Vector2.left * 5f);
            yield return Give(GadgetKind.Tripwire);
            Match.ServerReturnToLobby();
            yield return WaitFor(() => Traps.Gadget == GadgetKind.None && LootBag.All.Count == 0, "everything to be cleared");
            Assert.That(Match.TrapCount, Is.EqualTo(0));
            Assert.That(Match.SpotsWithGadgets, Is.Empty);
        }
    }
}
