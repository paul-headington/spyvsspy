using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Spy.Appearance;
using Spy.Map;
using Spy.Networking;
using Spy.NPC;
using UnityEngine;
using UnityEngine.TestTools;

namespace Spy.Tests
{
    /// <summary>M5 start: pedestrians walking the city's pavements on a route graph.</summary>
    public class NpcTests : HostTestBase
    {
        [UnityTest]
        public IEnumerator TwentyPedestriansSpawnAsTownsfolk()
        {
            yield return StartHostInGame();
            yield return WaitFor(() => NpcAgent.All.Count >= 20, "the pedestrians to spawn");
            Assert.That(NpcAgent.All.Count, Is.EqualTo(20));

            foreach (var npc in NpcAgent.All)
            {
                var look = npc.GetComponent<CharacterAppearance>();
                Assert.That(look, Is.Not.Null, $"{npc.name} has no appearance");
                Assert.That(look.Body.sprite, Is.Not.Null, $"{npc.name} is invisible");
                Assert.That(npc.GetComponentInChildren<Collider2D>(), Is.Null, $"{npc.name} would block players");
                Assert.That(npc.GetComponent<AreaMember>().CurrentArea, Is.EqualTo(Area.City));
                Assert.That(npc.NetworkObject.IsPlayerObject, Is.False);
            }
            // Pedestrians don't count when players are dealt looks, and don't get the own-player ring.
            Assert.That(HostPlayer.transform.Find("OwnRing").GetComponent<SpriteRenderer>().enabled, Is.True);
        }

        [UnityTest]
        public IEnumerator RouteGraphIsConnectedAndClear()
        {
            yield return StartHostInGame();
            var g = WaypointGraph.Instance;
            Assert.That(g, Is.Not.Null, "No route graph in the Game scene");
            Assert.That(g.Count, Is.GreaterThan(80));
            Assert.That(g.Nodes.Count(n => n.spot == WaypointGraph.Spot.Window), Is.GreaterThan(30), "Too few shop windows");
            Assert.That(g.Nodes.Count(n => n.spot == WaypointGraph.Spot.Hangout), Is.GreaterThanOrEqualTo(6));

            // Everywhere reachable from everywhere.
            var seen = new HashSet<int> { 0 };
            var queue = new Queue<int>(seen);
            while (queue.Count > 0)
                foreach (var nb in g.Neighbours(queue.Dequeue()))
                    if (seen.Add(nb)) queue.Enqueue(nb);
            Assert.That(seen.Count, Is.EqualTo(g.Count), "Some route points can't be reached");

            // Every edge walkable: nothing solid along it (buildings, walls, trees, the fountain, alley props).
            HostPlayer.GetComponent<Collider2D>().enabled = false;
            foreach (var e in g.Edges)
            {
                Vector2 a = g.Position(e.x), b = g.Position(e.y);
                Assert.That(Area.FindAt(a), Is.EqualTo(Area.City), $"Route point {a} is outside the city");
                int steps = Mathf.CeilToInt(Vector2.Distance(a, b) / 0.25f);
                for (int i = 0; i <= steps; i++)
                {
                    var p = Vector2.Lerp(a, b, i / (float)steps);
                    var hit = Physics2D.OverlapCircle(p, 0.3f);
                    Assert.That(hit, Is.Null, $"Route {a} → {b} is blocked at {p} by {(hit != null ? hit.name : "")}");
                }
            }

            var path = g.FindPath(0, g.Count - 1);
            Assert.That(path, Is.Not.Null);
            Assert.That(path.First(), Is.EqualTo(0));
            Assert.That(path.Last(), Is.EqualTo(g.Count - 1));
            for (int i = 1; i < path.Count; i++)
                Assert.That(g.Neighbours(path[i - 1]), Does.Contain(path[i]), "A* path skips along a non-edge");
        }

        [UnityTest]
        public IEnumerator PedestriansWalkTheirRoutes()
        {
            yield return StartHostInGame();
            yield return WaitFor(() => NpcAgent.All.Count >= 20, "the pedestrians to spawn");
            foreach (var npc in NpcAgent.All) npc.SetSpeed(12f);
            var start = NpcAgent.All.ToDictionary(n => n, n => (Vector2)n.transform.position);

            float end = Time.time + 8f;
            while (Time.time < end)
            {
                foreach (var npc in NpcAgent.All)
                {
                    var hit = Physics2D.OverlapPoint(npc.transform.position);
                    Assert.That(hit == null || hit.transform.root == HostPlayer.transform, Is.True,
                        $"{npc.name} walked into {(hit != null ? hit.name : "")} at {npc.transform.position}");
                }
                yield return null;
            }

            int moved = NpcAgent.All.Count(n => Vector2.Distance(start[n], n.transform.position) > 2f);
            int trips = NpcAgent.All.Sum(n => n.TripsCompleted);
            Assert.That(moved, Is.GreaterThanOrEqualTo(15), "Most pedestrians should have walked somewhere");
            Assert.That(trips, Is.GreaterThanOrEqualTo(10), "Pedestrians should arrive and pick new destinations");
        }
    }
}
