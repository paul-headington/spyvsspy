using NUnit.Framework;
using Spy.Appearance;
using UnityEngine;

namespace Spy.Tests
{
    public class CharacterFacingTests
    {
        [TestCase(0f, -3f, Facing.Front)]
        [TestCase(0f, 3f, Facing.Back)]
        [TestCase(3f, 0f, Facing.Right)]
        [TestCase(-3f, 0f, Facing.Left)]
        public void FacesTheWayItMoves(float x, float y, Facing expected) =>
            Assert.That(CharacterFacing.From(new Vector2(x, y), Facing.Front), Is.EqualTo(expected));

        [Test]
        public void StandingStillKeepsTheLastFacing()
        {
            Assert.That(CharacterFacing.From(Vector2.zero, Facing.Left), Is.EqualTo(Facing.Left));
            Assert.That(CharacterFacing.From(new Vector2(0.1f, 0.1f), Facing.Back), Is.EqualTo(Facing.Back));
        }

        [Test]
        public void DiagonalWalkingDoesNotFlicker()
        {
            // An exact diagonal keeps whichever view it already shows.
            var diagonal = new Vector2(2f, 2f);
            Assert.That(CharacterFacing.From(diagonal, Facing.Right), Is.EqualTo(Facing.Right));
            Assert.That(CharacterFacing.From(diagonal, Facing.Back), Is.EqualTo(Facing.Back));
        }
    }
}
