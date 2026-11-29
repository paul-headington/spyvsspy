using System.Linq;
using NUnit.Framework;
using Spy.MiniGames;
using Spy.Missions;
using UnityEditor;

namespace Spy.Tests
{
    /// <summary>The mini-games that stand in for searching and mission steps, played with simulated input.</summary>
    public class MiniGameTests
    {
        const float Dt = 1f / 60f;

        static MissionCatalog Catalog =>
            AssetDatabase.LoadAssetAtPath<MissionCatalog>("Assets/_Project/ScriptableObjects/MissionCatalog.asset");

        static float PlayPerfectly(MiniGame game, float limit = 60f)
        {
            while (!game.Done && game.Elapsed < limit) game.Tick(Dt, game.AutoInput());
            return game.Elapsed;
        }

        [Test]
        public void EveryGameCanBeWonCleanly([ValueSource(nameof(Kinds))] MiniGameKind kind)
        {
            for (int size = 1; size <= 5; size++)
            for (int seed = 1; seed <= 6; seed++)
            {
                var game = MiniGame.Create(kind, seed, size);
                Assert.That(game, Is.Not.Null, kind.ToString());
                float took = PlayPerfectly(game);
                Assert.That(game.Done, Is.True, $"{kind} size {size} seed {seed} not finished after {took:0.0}s");
                Assert.That(game.Progress, Is.EqualTo(1f).Within(0.001f));
                Assert.That(game.Mistakes, Is.Zero, $"{kind}: a perfect player made a mistake");
                Assert.That(took, Is.LessThan(20f), $"{kind} size {size} takes too long ({took:0.0}s)");
            }
        }

        static MiniGameKind[] Kinds => MiniGame.Playable;

        [Test]
        public void BiggerJobsTakeLonger()
        {
            foreach (var kind in Kinds.Where(k => k != MiniGameKind.Rummage))
            {
                float Avg(int size) => Enumerable.Range(1, 6).Average(seed => PlayPerfectly(MiniGame.Create(kind, seed, size)));
                Assert.That(Avg(5), Is.GreaterThanOrEqualTo(Avg(1)), kind.ToString());
            }
        }

        [Test]
        public void DoingNothingNeverFinishes()
        {
            // The steady hand is left out: its drift can wander over the mark by itself, it just won't stay there.
            foreach (var kind in Kinds.Where(k => k != MiniGameKind.SteadyHand))
            {
                var game = MiniGame.Create(kind, 3, 3);
                for (int i = 0; i < 60 * 30; i++) game.Tick(Dt, default);
                Assert.That(game.Done, Is.False, kind.ToString());
                Assert.That(game.Progress, Is.Zero, kind.ToString());
            }
        }

        [Test]
        public void ATapAtTheWrongMomentIsAMistakeAndAFumble()
        {
            foreach (var kind in new[] { MiniGameKind.Rummage, MiniGameKind.Lockpick, MiniGameKind.Wires, MiniGameKind.Getaway })
            {
                bool tested = false;
                for (int seed = 1; seed <= 50 && !tested; seed++)
                {
                    var game = MiniGame.Create(kind, seed, 3);
                    // Press Use straight away, unless that happens to be right (the cursor's already on the spot).
                    if (game.AutoInput().Use) continue;
                    game.Tick(Dt, MiniGameInput.Tap);
                    Assert.That(game.Mistakes, Is.EqualTo(1), $"{kind} seed {seed}");
                    Assert.That(game.Fumbling, Is.True, $"{kind}: a mistake should cost a moment");
                    Assert.That(game.Flash, Is.Not.Null.And.Not.Empty, $"{kind}: a mistake should say so");
                    Assert.That(game.Done, Is.False);
                    tested = true;
                }
                Assert.That(tested, Is.True, $"No moment to make a mistake in {kind}");
            }
        }

        [Test]
        public void AWrongPartDoesntFit()
        {
            var game = MiniGame.Create(MiniGameKind.Assemble, 4, 3);
            var right = game.AutoInput().Pressed;
            game.Tick(Dt, MiniGameInput.Press(right * -1));
            Assert.That(game.Mistakes, Is.EqualTo(1));
            Assert.That(game.Progress, Is.Zero);
            for (int i = 0; i < 40; i++) game.Tick(Dt, default);   // the fumble passes
            game.Tick(Dt, MiniGameInput.Press(right));
            Assert.That(game.Progress, Is.GreaterThan(0f));
        }

        [Test]
        public void EveryStepHasAGameThatSuitsIt()
        {
            var steps = Catalog.missions.SelectMany(m => m.steps).ToList();
            foreach (var step in steps)
            {
                var kind = MiniGame.ForStep(step);
                Assert.That(MiniGame.Playable, Does.Contain(kind), step.verb);
                Assert.That(MiniGame.SizeForStep(step), Is.InRange(1, 5));
            }
            MiniGameKind For(string verb) => MiniGame.ForStep(steps.First(s => s.verb == verb));
            Assert.That(For("Pick the lock"), Is.EqualTo(MiniGameKind.Lockpick));
            Assert.That(For("Crack the safe"), Is.EqualTo(MiniGameKind.SafeDial));
            Assert.That(For("Wire up the bomb"), Is.EqualTo(MiniGameKind.Wires));
            Assert.That(For("Cut the power"), Is.EqualTo(MiniGameKind.Wires));
            Assert.That(For("Assemble the rifle"), Is.EqualTo(MiniGameKind.Assemble));
            Assert.That(For("Take the shot"), Is.EqualTo(MiniGameKind.SteadyHand));
            Assert.That(For("Lift the diamond"), Is.EqualTo(MiniGameKind.SteadyHand));
            Assert.That(For("Get away"), Is.EqualTo(MiniGameKind.Getaway));
            // A step can choose its own.
            Assert.That(MiniGame.ForStep(new MissionStep { verb = "Pick the lock", game = MiniGameKind.Wires }), Is.EqualTo(MiniGameKind.Wires));
        }
    }
}
