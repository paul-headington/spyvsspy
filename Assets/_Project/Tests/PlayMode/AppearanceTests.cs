using System.Collections;
using NUnit.Framework;
using Spy.Appearance;
using UnityEngine;
using UnityEngine.TestTools;

namespace Spy.Tests
{
    /// <summary>Spies look like townsfolk: a dealt look, facing the way they walk, with a ring only you can see.</summary>
    public class AppearanceTests : HostTestBase
    {
        [UnityTest]
        public IEnumerator HostPlayerIsATownspersonStandingOnTheirFeet()
        {
            yield return StartHostInGame();
            var look = HostPlayer.GetComponent<CharacterAppearance>();
            Assert.That(look, Is.Not.Null, "Player has no CharacterAppearance");
            Assert.That(look.Library, Is.Not.Null);
            Assert.That(look.Library.Count, Is.GreaterThanOrEqualTo(6), "Too few townsfolk looks");
            foreach (var l in look.Library.looks)
                Assert.That(l.front != null && l.side != null && l.back != null, Is.True, $"{l.name} is missing a view");

            Assert.That(look.Body.sprite, Is.EqualTo(look.Library.Get(look.LookIndex.Value).front));
            Assert.That(look.Body.color, Is.EqualTo(Color.white), "The body shouldn't be tinted with a player colour");

            // Feet at the bottom of the 0.4-radius collider; about 1.7 tiles tall (doors are 2.2).
            var bounds = look.Body.sprite.bounds;
            Assert.That(bounds.size.y, Is.InRange(1.5f, 1.9f), "Character height in tiles");
            Assert.That(look.Body.transform.localPosition.y, Is.EqualTo(-0.4f).Within(0.01f));

            var ring = HostPlayer.transform.Find("OwnRing").GetComponent<SpriteRenderer>();
            Assert.That(ring.enabled, Is.True, "Your own player should have its ring");
        }

        [UnityTest]
        public IEnumerator FacesTheWayItWalks()
        {
            yield return StartHostInGame();
            var look = HostPlayer.GetComponent<CharacterAppearance>();
            var library = look.Library.Get(look.LookIndex.Value);
            Vector2 start = HostPlayer.transform.position;

            yield return Walk(start, Vector2.left);
            Assert.That(look.Facing, Is.EqualTo(Facing.Left));
            Assert.That(look.Body.sprite, Is.EqualTo(library.side));
            Assert.That(look.Body.flipX, Is.True, "Side views face right, so walking left mirrors them");

            yield return Walk(HostPlayer.transform.position, Vector2.up);
            Assert.That(look.Facing, Is.EqualTo(Facing.Back));
            Assert.That(look.Body.sprite, Is.EqualTo(library.back));

            yield return Walk(HostPlayer.transform.position, Vector2.down);
            Assert.That(look.Facing, Is.EqualTo(Facing.Front));
            Assert.That(look.Body.sprite, Is.EqualTo(library.front));
        }

        /// <summary>Moves the host a little each frame for half a second, like walking.</summary>
        IEnumerator Walk(Vector2 from, Vector2 direction)
        {
            var rb = HostPlayer.GetComponent<Rigidbody2D>();
            var col = HostPlayer.GetComponent<Collider2D>();
            col.enabled = false;
            float t = 0;
            while (t < 0.5f)
            {
                t += Time.deltaTime;
                var p = from + direction * (3f * t);
                rb.position = p;
                HostPlayer.transform.position = p;
                yield return null;
            }
            col.enabled = true;
        }
    }
}
