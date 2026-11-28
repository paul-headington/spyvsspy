using System.Collections;
using System.Linq;
using NUnit.Framework;
using Spy.Map;
using UnityEngine;
using UnityEngine.TestTools;

namespace Spy.Tests
{
    /// <summary>
    /// Packed city blocks: building sprites stand on solid footprints covering their whole artwork,
    /// sort with players, alleys are dressed, and buildings fade when the player is behind them.
    /// </summary>
    public class BuildingArtTests : HostTestBase
    {
        [UnityTest]
        public IEnumerator EveryBuildingIsSolidUnderItsWholeArtwork()
        {
            yield return StartHostInGame();
            HostPlayer.GetComponent<Collider2D>().enabled = false;

            var buildings = Object.FindObjectsByType<BuildingArt>();
            Assert.That(buildings.Count(b => b.name.StartsWith("Enterable")), Is.EqualTo(4)); // Café, Office, Museum, Townhouse
            Assert.That(buildings.Length, Is.GreaterThanOrEqualTo(30), "Blocks should be packed with buildings");

            // Street-front buildings: back-row buildings deliberately overhang the road to the north (see below).
            foreach (var b in buildings.Where(b => b.name.StartsWith("Shop") || b.name.StartsWith("Enterable")))
            {
                var sr = b.GetComponent<SpriteRenderer>();
                var visible = b.VisibleBounds;

                // One world scale for all buildings: nothing absurdly small or large.
                Assert.That(visible.width, Is.InRange(3f, 18f), $"{b.name} is {visible.width:F2} wide");
                Assert.That(visible.height, Is.InRange(4f, 18f), $"{b.name} is {visible.height:F2} tall");
                Assert.That(visible.yMin, Is.EqualTo(b.transform.position.y).Within(0.01f), $"{b.name} doesn't stand on its pivot");
                Assert.That(sr.sortingOrder, Is.EqualTo(0));
                Assert.That(sr.spriteSortPoint, Is.EqualTo(SpriteSortPoint.Pivot));

                // Solid at the front, the middle and near the top of the artwork: nowhere to hide behind it.
                Vector2 basePos = b.transform.position;
                foreach (float t in new[] { 0.05f, 0.5f, 0.9f })
                {
                    var p = basePos + Vector2.up * Mathf.Min(visible.height * t, 13.5f);
                    Assert.That(Physics2D.OverlapPoint(p), Is.Not.Null, $"{b.name} isn't solid at {t:P0} of its height");
                }
            }

            Assert.That(HostPlayer.GetComponentInChildren<SpriteRenderer>().sortingOrder, Is.EqualTo(0),
                "Players must share the buildings' sorting order so Y-sorting applies");

            // No two identical street-front buildings side by side.
            var front = buildings.Where(b => b.name.StartsWith("Shop") || b.name.StartsWith("Enterable"))
                .OrderBy(b => b.transform.position.y).ThenBy(b => b.transform.position.x).ToList();
            for (int i = 1; i < front.Count; i++)
            {
                var a = front[i - 1].GetComponent<SpriteRenderer>();
                var b = front[i].GetComponent<SpriteRenderer>();
                bool neighbours = Mathf.Approximately(a.transform.position.y, b.transform.position.y) &&
                                  b.transform.position.x - a.transform.position.x < 9f &&
                                  Physics2D.OverlapPoint(((Vector2)a.transform.position + (Vector2)b.transform.position) / 2f + Vector2.up * 0.5f) != null;
                if (neighbours) Assert.That(a.sprite, Is.Not.EqualTo(b.sprite), $"{a.name} and {b.name} are identical neighbours");
            }
        }

        [UnityTest]
        public IEnumerator AlleysAreDressedAndWashingLinesHangOverhead()
        {
            yield return StartHostInGame();
            var decor = GameObject.Find("Decorations");
            Assert.That(decor, Is.Not.Null);

            var names = decor.GetComponentsInChildren<SpriteRenderer>().Select(r => r.name).ToList();
            foreach (var prop in new[] { "dumpster", "trash", "boxes", "cat", "washing-line" })
                Assert.That(names.Any(n => n.StartsWith(prop)), Is.True, $"No {prop} placed");

            foreach (var line in decor.GetComponentsInChildren<SpriteRenderer>().Where(r => r.name.StartsWith("washing-line")))
            {
                Assert.That(line.sortingOrder, Is.GreaterThan(0), "Washing lines must draw above players");
                Assert.That(line.GetComponent<Collider2D>(), Is.Null, "Washing lines must not block movement");
            }

            foreach (var dumpster in decor.GetComponentsInChildren<SpriteRenderer>().Where(r => r.name.StartsWith("dumpster")))
                Assert.That(dumpster.GetComponent<Collider2D>(), Is.Not.Null, "Dumpsters should be solid");
        }

        [UnityTest]
        public IEnumerator BlocksAreFilledWithWholeRearBuildings()
        {
            yield return StartHostInGame();
            var art = GameObject.Find("BuildingArt").GetComponentsInChildren<SpriteRenderer>();
            int Count(string prefix) => art.Count(r => r.name.StartsWith(prefix));

            const int blocks = 10;
            int alleys = GameObject.Find("Decorations").GetComponentsInChildren<SpriteRenderer>().Count(r => r.name.StartsWith("dumpster"));

            // Each block is split into runs of buildings by its alleys; every run gets low roofs, a middle row and a back row.
            Assert.That(Count("Roof ("), Is.EqualTo(blocks + alleys));
            Assert.That(Count("Middle:"), Is.GreaterThanOrEqualTo(blocks + alleys), "Every run needs a middle row");
            Assert.That(Count("Rear:"), Is.GreaterThanOrEqualTo(blocks + alleys), "Every run needs a back row");
            Assert.That(art.Where(r => r.name.StartsWith("Middle:") || r.name.StartsWith("Rear:")).Select(r => r.sprite.name).Distinct().Count(),
                Is.GreaterThanOrEqualTo(6), "Rear buildings should vary");

            // Rows stand in order front to back: every middle-row building in front of the back row behind it.
            foreach (var mid in art.Where(r => r.name.StartsWith("Middle:")))
                Assert.That(mid.transform.position.y, Is.GreaterThan(art.Where(r => r.name.StartsWith("Shop") || r.name.StartsWith("Enterable")).Min(r => r.transform.position.y)));

            foreach (var rear in art.Where(r => r.name.StartsWith("Rear:") || r.name.StartsWith("Middle:")))
                Assert.That(rear.sortingOrder, Is.EqualTo(0), "Rear buildings Y-sort behind the street front");
            foreach (var roof in art.Where(r => r.name.StartsWith("Roof (")))
                Assert.That(roof.sortingOrder, Is.LessThan(0), "Low roofs must draw under buildings and players");
            foreach (var trim in art.Where(r => r.name.StartsWith("Rear") || r.name.StartsWith("Middle") || r.name.StartsWith("Roof") || r.name.StartsWith("Alley")))
                Assert.That(trim.GetComponent<Collider2D>(), Is.Null, $"{trim.name} must not add collision");
        }

        [UnityTest]
        public IEnumerator EveryAlleyHasAWalkableLaneEndToEnd()
        {
            yield return StartHostInGame();
            HostPlayer.GetComponent<Collider2D>().enabled = false;

            var decor = GameObject.Find("Decorations").transform;
            var lines = decor.GetComponentsInChildren<SpriteRenderer>().Where(r => r.name.StartsWith("washing-line")).ToList();
            var dumpsters = decor.GetComponentsInChildren<SpriteRenderer>().Where(r => r.name.StartsWith("dumpster")).ToList();
            Assert.That(dumpsters.Count, Is.GreaterThan(0));

            const float playerRadius = 0.42f;
            foreach (var dumpster in dumpsters)
            {
                // Each alley has one dumpster 3.5 tiles in from its south end; its washing lines mark the centre.
                float baseY = dumpster.transform.position.y - 3.5f;
                // Alleys in different blocks can line up vertically, so match by full distance, not just x.
                float centre = lines.OrderBy(l => Vector2.Distance(l.transform.position, dumpster.transform.position)).First().transform.position.x;

                // From the south pavement to the north pavement, every row must have room for a player somewhere.
                for (float y = baseY - 1f; y <= baseY + 15f; y += 0.25f)
                {
                    bool open = false;
                    for (float x = centre - 1.15f; x <= centre + 1.15f && !open; x += 0.05f)
                        open = Physics2D.OverlapCircle(new Vector2(x, y), playerRadius) == null;
                    Assert.That(open, Is.True, $"Alley at x={centre:F1} is blocked at y={y:F2}");
                }
            }
        }

        [UnityTest]
        public IEnumerator AlleysAreThreePlayersWide()
        {
            yield return StartHostInGame();
            const float playerWidth = 0.8f;
            HostPlayer.GetComponent<Collider2D>().enabled = false;

            var floors = GameObject.Find("BuildingArt").GetComponentsInChildren<SpriteRenderer>().Where(r => r.name.StartsWith("AlleyFloor")).ToList();
            Assert.That(floors, Is.Not.Empty);
            foreach (var floor in floors)
            {
                // Measure the gap between the buildings on either side, a little way up the alley.
                var probe = new Vector2(floor.transform.position.x, floor.transform.position.y + 1.5f);
                float left = probe.x, right = probe.x;
                while (Physics2D.OverlapPoint(new Vector2(left - 0.01f, probe.y)) == null && probe.x - left < 5f) left -= 0.01f;
                while (Physics2D.OverlapPoint(new Vector2(right + 0.01f, probe.y)) == null && right - probe.x < 5f) right += 0.01f;
                Assert.That(right - left, Is.EqualTo(playerWidth * 3f).Within(0.05f), $"{floor.name} is {right - left:F2} wide");
            }
        }

        [UnityTest]
        public IEnumerator BackRowOverhangsTheNorthRoadAndFadesOverPlayers()
        {
            yield return StartHostInGame();
            HostPlayer.GetComponent<Collider2D>().enabled = false;

            var rears = Object.FindObjectsByType<BuildingArt>().Where(b => b.name.StartsWith("Rear:")).ToList();
            Assert.That(rears, Is.Not.Empty);

            // Find a back-row building whose roof hangs over walkable road, and stand under it.
            BuildingArt overhanging = null;
            Vector2 underRoof = default;
            foreach (var rear in rears)
            {
                var v = rear.VisibleBounds;
                Assert.That(v.yMax, Is.LessThanOrEqualTo(Area.Get(Area.City).Bounds.yMax + 5.1f), $"{rear.name} overhangs too far");
                for (float y = v.yMax - 0.6f; y > rear.transform.position.y && overhanging == null; y -= 0.25f)
                {
                    var p = new Vector2(v.center.x, y);
                    if (Physics2D.OverlapCircle(p, 0.4f) == null) { overhanging = rear; underRoof = p; }
                }
                if (overhanging != null) break;
            }
            Assert.That(overhanging, Is.Not.Null, "No back-row building overhangs walkable space");

            yield return MoveHostTo(underRoof);
            yield return new WaitForSeconds(0.6f);
            Assert.That(overhanging.Alpha, Is.LessThan(0.5f), $"{overhanging.name} didn't fade over the player");
        }

        [UnityTest]
        public IEnumerator BuildingFadesWhileLocalPlayerIsBehindIt()
        {
            yield return StartHostInGame();
            var cafe = Object.FindObjectsByType<BuildingArt>().Single(b => b.name.Contains("Café"));
            Vector2 baseCentre = cafe.transform.position;

            // Packed buildings are solid all the way up, so this can only happen via overhangs or glitches;
            // place the player there directly (collision off) to check the fade still protects visibility.
            HostPlayer.GetComponent<Collider2D>().enabled = false;
            yield return MoveHostTo(baseCentre + new Vector2(0, cafe.VisibleBounds.height * 0.6f));
            yield return new WaitForSeconds(0.6f);
            Assert.That(cafe.Alpha, Is.LessThan(0.5f), "Building didn't fade with the player behind it");

            yield return MoveHostTo(baseCentre + new Vector2(0, -1.5f));
            yield return new WaitForSeconds(0.6f);
            Assert.That(cafe.Alpha, Is.EqualTo(1f).Within(0.01f), "Building didn't return to solid");
        }
    }
}
