using Spy.Missions;
using UnityEngine;

namespace Spy.MiniGames
{
    /// <summary>
    /// Which mini-game an action plays. <see cref="Auto"/> (a mission step's default) picks one from the step's verb;
    /// <see cref="None"/> is a plain timed action with a progress bar.
    /// </summary>
    public enum MiniGameKind : byte { Auto, None, Rummage, Lockpick, SafeDial, Wires, Assemble, SteadyHand, Getaway }

    /// <summary>One frame of mini-game input: a direction tapped, the direction held, and Use tapped.</summary>
    public struct MiniGameInput
    {
        /// <summary>A direction pressed this frame (one of the four, or zero).</summary>
        public Vector2Int Pressed;
        /// <summary>The direction held (keys or stick), each axis −1…1.</summary>
        public Vector2 Held;
        /// <summary>Use pressed this frame.</summary>
        public bool Use;

        public static MiniGameInput Press(Vector2Int direction) => new() { Pressed = direction };
        public static MiniGameInput Hold(Vector2 direction) => new() { Held = Vector2.ClampMagnitude(direction, 1f) };
        public static MiniGameInput Tap => new() { Use = true };
    }

    /// <summary>
    /// A short skill game standing in for a timed action (searching a hiding spot, a mission step). Pure logic driven by
    /// <see cref="Tick"/> with simulated or real input, so it can be tested without a screen; <see cref="Draw"/> paints it
    /// with IMGUI inside a panel. The game only decides when you're done: the host still checks you're in place and
    /// carrying what you need (see <see cref="MatchManager"/>).
    ///
    /// Mistakes never fail the action. They cost time (a short fumble when your inputs are ignored) and add to
    /// <see cref="Mistakes"/>.
    /// </summary>
    public abstract class MiniGame
    {
        protected readonly System.Random Rng;
        /// <summary>How big the job is (more pins, wires, numbers…), 1–5.</summary>
        protected readonly int Size;
        protected float Lockout;
        string _flash;
        float _flashUntil;

        public float Elapsed { get; private set; }
        public int Mistakes { get; private set; }
        public bool Done { get; protected set; }
        public abstract float Progress { get; }
        public abstract string Title { get; }
        public abstract string Instructions { get; }
        /// <summary>Feedback for a moment after a mistake ("Clatter!"), or null.</summary>
        public string Flash => Elapsed < _flashUntil ? _flash : null;
        public bool Fumbling => Lockout > 0;

        protected MiniGame(int seed, int size)
        {
            Rng = new System.Random(seed);
            Size = Mathf.Clamp(size, 1, 5);
        }

        public void Tick(float dt, MiniGameInput input)
        {
            if (Done) return;
            Elapsed += dt;
            if (Lockout > 0)
            {
                Lockout -= dt;
                input = new MiniGameInput { Held = input.Held };   // fumbling: taps are ignored
            }
            Step(dt, input);
        }

        protected abstract void Step(float dt, MiniGameInput input);

        /// <summary>What a perfect player would do right now (tests, and the autoplay switch).</summary>
        public abstract MiniGameInput AutoInput();

        /// <summary>Paints the game inside <paramref name="r"/> (IMGUI, already scaled).</summary>
        public abstract void Draw(Rect r);

        protected void Fumble(string what, float seconds = 0.45f)
        {
            Mistakes++;
            Lockout = seconds;
            Say(what);
        }

        protected void Say(string what, float seconds = 0.8f)
        {
            _flash = what;
            _flashUntil = Elapsed + seconds;
        }

        // ---------- Choosing a game ----------

        public static MiniGame Create(MiniGameKind kind, int seed, int size) => kind switch
        {
            MiniGameKind.Rummage => new Rummage(seed, size),
            MiniGameKind.Lockpick => new Lockpick(seed, size),
            MiniGameKind.SafeDial => new SafeDial(seed, size),
            MiniGameKind.Wires => new Wires(seed, size),
            MiniGameKind.Assemble => new Assemble(seed, size),
            MiniGameKind.SteadyHand => new SteadyHand(seed, size),
            MiniGameKind.Getaway => new Getaway(seed, size),
            _ => null,
        };

        /// <summary>Every playable kind (not Auto or None).</summary>
        public static readonly MiniGameKind[] Playable =
        {
            MiniGameKind.Rummage, MiniGameKind.Lockpick, MiniGameKind.SafeDial, MiniGameKind.Wires,
            MiniGameKind.Assemble, MiniGameKind.SteadyHand, MiniGameKind.Getaway,
        };

        /// <summary>Searching a hiding spot.</summary>
        public const MiniGameKind ForSearch = MiniGameKind.Rummage;
        public const int SearchSize = 3;

        /// <summary>The game for a mission step: its own setting, else one that suits the verb, else one for its kind.</summary>
        public static MiniGameKind ForStep(MissionStep step)
        {
            if (step == null) return MiniGameKind.None;
            if (step.game != MiniGameKind.Auto) return step.game;
            if (step.kind == StepKind.Extract) return MiniGameKind.Getaway;
            string v = (step.verb ?? "").ToLowerInvariant();
            if (v.Contains("safe")) return MiniGameKind.SafeDial;
            if (v.Contains("lock") || v.Contains("swap")) return MiniGameKind.Lockpick;
            if (v.Contains("wire") || v.Contains("power") || v.Contains("splice") || v.Contains("bug")) return MiniGameKind.Wires;
            if (v.Contains("shot") || v.Contains("lift") || v.Contains("plant")) return MiniGameKind.SteadyHand;
            return step.kind == StepKind.Prepare ? MiniGameKind.Assemble : MiniGameKind.SteadyHand;
        }

        /// <summary>Longer steps are bigger jobs: 2 s → 1, 6 s → 3, 10 s → 5.</summary>
        public static int SizeForStep(MissionStep step) => step == null ? 1 : Mathf.Clamp(Mathf.CeilToInt(step.seconds / 2f), 1, 5);

        // ---------- Painting helpers ----------

        protected static readonly Vector2Int[] Directions = { Vector2Int.up, Vector2Int.right, Vector2Int.down, Vector2Int.left };

        protected static string Arrow(Vector2Int d) =>
            d == Vector2Int.up ? "↑" : d == Vector2Int.down ? "↓" : d == Vector2Int.left ? "←" : d == Vector2Int.right ? "→" : "·";

        protected static void Fill(Rect r, Color c)
        {
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = old;
        }

        protected static void Frame(Rect r, Color c, float w = 2f)
        {
            Fill(new Rect(r.x, r.y, r.width, w), c);
            Fill(new Rect(r.x, r.yMax - w, r.width, w), c);
            Fill(new Rect(r.x, r.y, w, r.height), c);
            Fill(new Rect(r.xMax - w, r.y, w, r.height), c);
        }

        protected static void Dot(Vector2 centre, float radius, Color c) =>
            Fill(new Rect(centre.x - radius, centre.y - radius, radius * 2, radius * 2), c);

        /// <summary>A line drawn as a row of dots (IMGUI has no lines).</summary>
        protected static void Line(Vector2 a, Vector2 b, Color c, float width = 3f)
        {
            int n = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(a, b) / (width * 0.8f)));
            for (int i = 0; i <= n; i++) Dot(Vector2.Lerp(a, b, i / (float)n), width / 2f, c);
        }

        static GUIStyle _text;
        protected static GUIStyle Text => _text ??= new GUIStyle(GUI.skin.label)
            { richText = true, alignment = TextAnchor.MiddleCenter, wordWrap = false };

        protected static void Label(Rect r, string text, int size = 14, string colour = "#ffffff") =>
            GUI.Label(r, $"<size={size}><color={colour}>{text}</color></size>", Text);

        protected static readonly Color Panel = new(0.12f, 0.13f, 0.16f, 0.95f);
        protected static readonly Color Good = new(0.45f, 0.85f, 0.45f);
        protected static readonly Color Bad = new(0.95f, 0.4f, 0.35f);
        protected static readonly Color Gold = new(1f, 0.85f, 0.3f);
    }
}
