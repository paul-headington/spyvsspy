using System.Collections;
using NUnit.Framework;
using Spy.Map;
using Spy.Networking;
using Spy.Player;
using UnityEngine;
using UnityEngine.TestTools;

namespace Spy.Tests
{
    /// <summary>
    /// Host's player spawns in the city with a name and colour, and walls block movement.
    /// Positions come from the scene's doors and areas, so the tests survive layout changes.
    /// </summary>
    public class HostSpawnTests : HostTestBase
    {
        [UnityTest]
        public IEnumerator HostSpawnsInCityWithNameAndColour()
        {
            yield return StartHostInGame();
            yield return WaitFor(() => HostPlayer.GetComponent<PlayerIdentity>().DisplayName.Value.Length > 0, "name to sync");

            Assert.That(HostPlayer.IsOwner, Is.True);
            var id = HostPlayer.GetComponent<PlayerIdentity>();
            Assert.That(id.ColorIndex.Value, Is.EqualTo(0), "First player should get the first colour");
            Assert.That(PlayerIdentity.All.Count, Is.EqualTo(1));

            Assert.That(Area.Get(Area.City), Is.Not.Null, "City area missing from the Game scene");
            Assert.That(HostPlayer.GetComponent<AreaMember>().CurrentArea, Is.EqualTo(Area.City));
            Assert.That(Area.Get(Area.City).Bounds.Contains(HostPlayer.transform.position), Is.True, "Spawned outside the city");
        }

        [UnityTest]
        public IEnumerator EverySpawnPointIsOnOpenGround()
        {
            yield return StartHostInGame();
            HostPlayer.GetComponent<Collider2D>().enabled = false; // don't count the player itself

            for (int i = 0; i < Spy.Core.GameInfo.MaxPlayers; i++)
            {
                var p = PlayerSpawnPoint.Get(i);
                Assert.That(Area.FindAt(p), Is.EqualTo(Area.City), $"Spawn {i} is outside the city");
                Assert.That(Physics2D.OverlapCircle(p, 0.45f), Is.Null, $"Spawn {i} at {p} overlaps a wall");
            }
        }

        [UnityTest]
        public IEnumerator BuildingFrontWallBlocksMovement()
        {
            yield return StartHostInGame();

            // Start on the street south of the Café, beside its door, and walk north into the front wall.
            var door = Door.Get(10);
            Vector2 start = door.Position + new Vector2(2.5f, -4f);
            yield return MoveHostTo(start);
            yield return Push(Vector2.up, 200);

            float y = HostPlayer.transform.position.y;
            Assert.That(y, Is.GreaterThan(start.y + 2f), "Player was blocked before reaching the building");
            Assert.That(y, Is.LessThan(door.Position.y - 0.5f), "Player walked through the building's front wall");
        }

        [UnityTest]
        public IEnumerator CityFenceBlocksMovement()
        {
            yield return StartHostInGame();

            // Along the southern road, walk west into the city fence.
            var city = Area.Get(Area.City).Bounds;
            yield return MoveHostTo(new Vector2(city.center.x, city.yMin + 3f));
            yield return Push(Vector2.left, 400);

            float x = HostPlayer.transform.position.x;
            Assert.That(x, Is.LessThan(city.xMin + 2f), "Player was blocked before the fence");
            Assert.That(x, Is.GreaterThan(city.xMin + 0.5f), "Player walked through the fence");
        }

        IEnumerator Push(Vector2 direction, int steps)
        {
            var rb = HostPlayer.GetComponent<Rigidbody2D>();
            for (int i = 0; i < steps; i++)
            {
                rb.linearVelocity = direction * 20f;
                yield return new WaitForFixedUpdate();
            }
            rb.linearVelocity = Vector2.zero;
        }
    }
}
