using System.Collections;
using NUnit.Framework;
using Spy.Core;
using Spy.Map;
using Spy.Networking;
using Spy.Player;
using UnityEngine;
using UnityEngine.TestTools;

namespace Spy.Tests
{
    /// <summary>Entering and leaving a building through linked doors, as validated by the host.</summary>
    public class DoorTests : HostTestBase
    {
        const int CafeStreetDoor = 10, CafeInsideDoor = 11;
        const int CafeArea = 1;

        [UnityTest]
        public IEnumerator EnterAndLeaveCafe()
        {
            yield return StartHostInGame();
            var travel = HostPlayer.GetComponent<PlayerTravel>();
            var member = HostPlayer.GetComponent<AreaMember>();
            var street = Door.Get(CafeStreetDoor);
            var inside = Door.Get(CafeInsideDoor);
            Assert.That(street, Is.Not.Null, "Café street door missing");
            Assert.That(inside, Is.Not.Null, "Café inside door missing");
            Assert.That(street.Target, Is.EqualTo(inside));
            Assert.That(inside.Target, Is.EqualTo(street));

            // From the plaza spawn the door is out of range.
            Assert.That(travel.ServerTryUseDoor(CafeStreetDoor, out var error), Is.False);
            Assert.That(error, Does.Contain("Too far"));

            // Stand on the pavement just outside the Café door and go in.
            yield return MoveHostTo(street.Position + Vector2.down);
            Assert.That(Door.Nearest(HostPlayer.transform.position, Area.City), Is.EqualTo(street));
            Assert.That(travel.ServerTryUseDoor(CafeStreetDoor, out error), Is.True, error);
            Assert.That(member.CurrentArea, Is.EqualTo(CafeArea));

            yield return WaitFor(() => !member.InTransit, "arrival inside the Café");
            Vector2 pos = HostPlayer.transform.position;
            Assert.That(Vector2.Distance(pos, inside.ArrivalPoint), Is.LessThan(0.1f), "Not at the interior door");
            Assert.That(Area.FindAt(pos), Is.EqualTo(CafeArea));

            var cam = Camera.main.GetComponent<CameraFollow>();
            Assert.That(cam.Bounds, Is.EqualTo(Area.Get(CafeArea).Bounds), "Camera not locked to the Café");
            Assert.That(Area.Get(CafeArea).Bounds.Contains(Camera.main.transform.position), Is.True);

            // The street door can't be used from inside.
            yield return new WaitForSeconds(0.5f);
            Assert.That(travel.ServerTryUseDoor(CafeStreetDoor, out error), Is.False);

            // Leave again.
            Assert.That(travel.ServerTryUseDoor(CafeInsideDoor, out error), Is.True, error);
            yield return WaitFor(() => !member.InTransit, "arrival back on the street");
            Assert.That(member.CurrentArea, Is.EqualTo(Area.City));
            Assert.That(Vector2.Distance(HostPlayer.transform.position, street.ArrivalPoint), Is.LessThan(0.1f));
            Assert.That(cam.Bounds, Is.EqualTo(Area.Get(Area.City).Bounds));
        }

        [UnityTest]
        public IEnumerator EveryDoorIsLinkedBothWaysWithArrivalsInsideTheirAreas()
        {
            yield return StartHostInGame();
            Assert.That(Door.All.Count, Is.EqualTo(8), "Expected 4 buildings × 2 doors");

            foreach (var door in Door.All)
            {
                Assert.That(door.Target, Is.Not.Null, $"Door {door.Id} has no target");
                Assert.That(door.Target.Target, Is.EqualTo(door), $"Door {door.Id} isn't linked back");
                Assert.That(door.Target.AreaId, Is.Not.EqualTo(door.AreaId), $"Door {door.Id} leads to its own area");
                Assert.That(Area.FindAt(door.ArrivalPoint), Is.EqualTo(door.AreaId), $"Door {door.Id} arrival is outside its area");

                // Arrival points must be walkable (not inside a wall).
                Assert.That(Physics2D.OverlapCircle(door.ArrivalPoint, 0.35f), Is.Null, $"Door {door.Id} arrival point is blocked");
            }
        }
    }
}
