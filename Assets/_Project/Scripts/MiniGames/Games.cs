using System;
using System.Linq;
using UnityEngine;

namespace Spy.MiniGames
{
    /// <summary>Searching: a 3×3 heap of clutter. Lift whatever twitches; lifting the wrong thing makes a racket.</summary>
    public sealed class Rummage : MiniGame
    {
        const int Cols = 3, Rows = 3;
        static readonly string[] Junk = { "▤", "▥", "▦", "▧", "▨", "▩" };
        readonly bool[] _target = new bool[Cols * Rows], _lifted = new bool[Cols * Rows];
        readonly int[] _look = new int[Cols * Rows];
        readonly int _count;
        int _found;
        Vector2Int _cursor = new(1, 1);

        public Rummage(int seed, int size) : base(seed, size)
        {
            _count = Mathf.Clamp(size, 2, 4);
            foreach (var c in Enumerable.Range(0, Cols * Rows).OrderBy(_ => Rng.Next()).Take(_count)) _target[c] = true;
            for (int i = 0; i < _look.Length; i++) _look[i] = Rng.Next(Junk.Length);
        }

        public override float Progress => _found / (float)_count;
        public override string Title => "Rummage";
        public override string Instructions => "Arrows: move    E: lift anything that twitches";

        static int Index(Vector2Int c) => c.y * Cols + c.x;

        protected override void Step(float dt, MiniGameInput input)
        {
            if (input.Pressed != Vector2Int.zero)
                _cursor = new Vector2Int(Mathf.Clamp(_cursor.x + input.Pressed.x, 0, Cols - 1),
                                         Mathf.Clamp(_cursor.y - input.Pressed.y, 0, Rows - 1));
            if (!input.Use) return;
            int i = Index(_cursor);
            if (_lifted[i]) return;
            _lifted[i] = true;
            if (!_target[i]) { Fumble("Clatter!"); return; }
            _found++;
            if (_found == _count) Done = true;
        }

        public override MiniGameInput AutoInput()
        {
            if (Fumbling) return default;
            int best = -1, bestD = int.MaxValue;
            for (int i = 0; i < _target.Length; i++)
            {
                if (!_target[i] || _lifted[i]) continue;
                int d = Mathf.Abs(i % Cols - _cursor.x) + Mathf.Abs(i / Cols - _cursor.y);
                if (d < bestD) { bestD = d; best = i; }
            }
            if (best < 0) return default;
            var c = new Vector2Int(best % Cols, best / Cols);
            if (c == _cursor) return MiniGameInput.Tap;
            if (c.x != _cursor.x) return MiniGameInput.Press(new Vector2Int(Math.Sign(c.x - _cursor.x), 0));
            return MiniGameInput.Press(new Vector2Int(0, c.y < _cursor.y ? 1 : -1));
        }

        public override void Draw(Rect r)
        {
            float cell = Mathf.Min(r.width / Cols, r.height / Rows) - 6;
            float x0 = r.center.x - (cell + 6) * Cols / 2f, y0 = r.center.y - (cell + 6) * Rows / 2f;
            for (int y = 0; y < Rows; y++)
            for (int x = 0; x < Cols; x++)
            {
                int i = y * Cols + x;
                var box = new Rect(x0 + x * (cell + 6) + 3, y0 + y * (cell + 6) + 3, cell, cell);
                // Something under there twitches now and then.
                bool twitch = _target[i] && !_lifted[i] && Mathf.Sin(Elapsed * 2.6f + i * 1.7f) > 0.2f;
                if (twitch) box.x += Mathf.Sin(Elapsed * 40f + i) * 3f;
                Fill(box, _lifted[i] ? new Color(0.2f, 0.2f, 0.22f) : new Color(0.42f, 0.33f, 0.24f));
                string what = !_lifted[i] ? Junk[_look[i]] : _target[i] ? "✔" : "–";
                Label(box, what, (int)(cell * 0.5f), _lifted[i] && _target[i] ? "#ffe28a" : "#e8dccb");
                if (new Vector2Int(x, y) == _cursor) Frame(box, Gold, 3);
            }
        }
    }

    /// <summary>Locks: a pick sweeps along the keyway; press Use as it passes the sweet spot to set each pin.</summary>
    public sealed class Lockpick : MiniGame
    {
        readonly int _pins;
        int _set;
        float _pos, _dir = 1f, _zone, _width;

        public Lockpick(int seed, int size) : base(seed, size)
        {
            _pins = Mathf.Clamp(size + 1, 3, 5);
            NewZone();
        }

        void NewZone()
        {
            _width = 0.2f - 0.02f * _set;
            _zone = 0.15f + (float)Rng.NextDouble() * 0.7f;
        }

        float Speed => 0.8f + 0.2f * _set;
        bool InZone => Mathf.Abs(_pos - _zone) <= _width / 2f;

        public override float Progress => _set / (float)_pins;
        public override string Title => "Pick the lock";
        public override string Instructions => "E: set the pin as the pick crosses the green";

        protected override void Step(float dt, MiniGameInput input)
        {
            _pos += _dir * Speed * dt;
            if (_pos > 1f) { _pos = 2f - _pos; _dir = -1f; }
            if (_pos < 0f) { _pos = -_pos; _dir = 1f; }
            if (!input.Use) return;
            if (!InZone) { Fumble("The pick slips"); return; }
            _set++;
            Say("Click!", 0.4f);
            if (_set == _pins) Done = true; else NewZone();
        }

        public override MiniGameInput AutoInput() =>
            !Fumbling && Mathf.Abs(_pos - _zone) <= _width * 0.2f ? MiniGameInput.Tap : default;

        public override void Draw(Rect r)
        {
            // The pins, set ones raised.
            float pw = 26, gap = 14, total = _pins * pw + (_pins - 1) * gap;
            for (int i = 0; i < _pins; i++)
            {
                bool set = i < _set;
                var pin = new Rect(r.center.x - total / 2 + i * (pw + gap), r.y + (set ? 6 : 30), pw, 56);
                Fill(pin, set ? Gold : new Color(0.55f, 0.55f, 0.6f));
                if (i == _set) Frame(pin, Color.white, 2);
            }
            Fill(new Rect(r.x + 20, r.y + 90, r.width - 40, 4), new Color(0.3f, 0.3f, 0.34f)); // shear line
            // The keyway.
            var bar = new Rect(r.x + 20, r.y + 120, r.width - 40, 30);
            Fill(bar, new Color(0.08f, 0.08f, 0.1f));
            if (!Done) Fill(new Rect(bar.x + (_zone - _width / 2) * bar.width, bar.y, _width * bar.width, bar.height), Good);
            Fill(new Rect(bar.x + _pos * bar.width - 3, bar.y - 6, 6, bar.height + 12), Color.white);
        }
    }

    /// <summary>The safe: turn the dial and listen. The tumblers get louder as you near each number; stop on it.</summary>
    public sealed class SafeDial : MiniGame
    {
        const int Numbers = 40;
        const float TurnSpeed = 7f, Tolerance = 0.7f, HoldSeconds = 0.5f;
        readonly int[] _combo;
        int _found;
        float _dial, _hold;

        public SafeDial(int seed, int size) : base(seed, size)
        {
            _combo = new int[Mathf.Clamp(size - 2, 2, 3)];
            int prev = 0;
            for (int i = 0; i < _combo.Length; i++) prev = _combo[i] = (prev + 8 + Rng.Next(Numbers - 16)) % Numbers;
        }

        /// <summary>How far the next number is, the short way round (−20…20).</summary>
        float Offset => Done ? 0f : Mathf.Repeat(_combo[_found] - _dial + Numbers / 2f, Numbers) - Numbers / 2f;
        /// <summary>0 (silent) … 1 (right on it).</summary>
        public float Loudness => 1f - Mathf.Abs(Offset) / (Numbers / 2f);

        public override float Progress => (_found + Mathf.Clamp01(_hold / HoldSeconds)) / _combo.Length;
        public override string Title => "Crack the safe";
        public override string Instructions => "← →: turn the dial slowly    Stop where it's loudest";

        protected override void Step(float dt, MiniGameInput input)
        {
            _dial = Mathf.Repeat(_dial + input.Held.x * TurnSpeed * dt, Numbers);
            bool still = Mathf.Abs(input.Held.x) < 0.15f;
            if (Mathf.Abs(Offset) > Tolerance || !still) { _hold = 0; return; }
            _hold += dt;
            if (_hold < HoldSeconds) return;
            _hold = 0;
            _found++;
            Say("Clunk!", 0.6f);
            if (_found == _combo.Length) Done = true;
        }

        public override MiniGameInput AutoInput()
        {
            float d = Offset;
            if (Mathf.Abs(d) < 0.25f) return default;
            return MiniGameInput.Hold(new Vector2(Mathf.Sign(d) * Mathf.Clamp(Mathf.Abs(d) / 3f, 0.2f, 1f), 0));
        }

        public override void Draw(Rect r)
        {
            // The dial: the number under the marker and its neighbours.
            var face = new Rect(r.center.x - 150, r.y + 10, 300, 70);
            Fill(face, new Color(0.25f, 0.27f, 0.3f));
            for (int k = -3; k <= 3; k++)
            {
                float n = Mathf.Round(_dial) + k;
                float x = face.center.x + (n - _dial) * 40f;
                if (x < face.x + 10 || x > face.xMax - 10) continue;
                int shown = (int)Mathf.Repeat(n, Numbers);
                Label(new Rect(x - 20, face.y + 22, 40, 30), shown.ToString(), k == 0 ? 22 : 16, k == 0 ? "#ffffff" : "#9aa0a8");
            }
            Fill(new Rect(face.center.x - 2, face.y, 4, 16), Gold);
            // The stethoscope.
            var meter = new Rect(r.x + 40, r.y + 100, r.width - 80, 18);
            Fill(meter, new Color(0.08f, 0.08f, 0.1f));
            float loud = Mathf.Pow(Loudness, 3f);
            Fill(new Rect(meter.x, meter.y, meter.width * loud, meter.height), Color.Lerp(new Color(0.3f, 0.4f, 0.6f), Good, loud));
            Label(new Rect(meter.x, meter.yMax + 2, meter.width, 24),
                Mathf.Abs(Offset) <= Tolerance ? "click… click… hold it there" : "listening…", 13, "#cfd6de");
            // Numbers found so far.
            for (int i = 0; i < _combo.Length; i++)
                Label(new Rect(r.center.x - _combo.Length * 25 + i * 50, r.y + 146, 50, 26),
                    i < _found ? _combo[i].ToString() : "?", 18, i < _found ? "#ffe28a" : "#6c7078");
        }
    }

    /// <summary>Wiring: connect each loose wire on the left to the terminal of the same colour on the right.</summary>
    public sealed class Wires : MiniGame
    {
        static readonly Color[] Colours =
        {
            new(0.9f, 0.25f, 0.2f), new(0.25f, 0.5f, 0.95f), new(0.95f, 0.85f, 0.2f), new(0.3f, 0.8f, 0.35f), new(0.92f, 0.92f, 0.92f),
        };
        readonly int[] _left, _right;
        int _current, _select;

        public Wires(int seed, int size) : base(seed, size)
        {
            int n = Mathf.Clamp(size + 1, 3, 5);
            _left = Enumerable.Range(0, n).OrderBy(_ => Rng.Next()).ToArray();
            _right = Enumerable.Range(0, n).OrderBy(_ => Rng.Next()).ToArray();
            _select = n / 2;
        }

        public override float Progress => _current / (float)_left.Length;
        public override string Title => "Wire it up";
        public override string Instructions => "↑ ↓: pick a terminal    E: connect the flashing wire";

        protected override void Step(float dt, MiniGameInput input)
        {
            if (input.Pressed.y != 0) _select = Mathf.Clamp(_select - input.Pressed.y, 0, _right.Length - 1);
            if (!input.Use) return;
            if (_right[_select] != _left[_current]) { Fumble("Bzzt!", 0.6f); return; }
            _current++;
            if (_current == _left.Length) Done = true;
        }

        public override MiniGameInput AutoInput()
        {
            if (Fumbling || Done) return default;
            int target = Array.IndexOf(_right, _left[_current]);
            if (target == _select) return MiniGameInput.Tap;
            return MiniGameInput.Press(new Vector2Int(0, target < _select ? 1 : -1));
        }

        public override void Draw(Rect r)
        {
            int n = _left.Length;
            float row = Mathf.Min(34f, (r.height - 10) / n);
            float top = r.center.y - row * n / 2f;
            Vector2 L(int i) => new(r.x + 70, top + row * i + row / 2);
            Vector2 R(int i) => new(r.xMax - 70, top + row * i + row / 2);
            for (int i = 0; i < _current; i++)
                Line(L(i), R(Array.IndexOf(_right, _left[i])), Colours[_left[i]], 4f);
            if (!Done) Line(L(_current), Vector2.Lerp(L(_current), R(_select), 0.35f), Colours[_left[_current]] * new Color(1, 1, 1, 0.6f), 3f);
            for (int i = 0; i < n; i++)
            {
                bool flashing = i == _current && Mathf.Repeat(Elapsed, 0.6f) < 0.35f;
                Dot(L(i), flashing ? 11 : 8, Colours[_left[i]]);
                Fill(new Rect(r.x + 20, L(i).y - 3, 50, 6), Colours[_left[i]] * new Color(0.7f, 0.7f, 0.7f, 1));
                var t = new Rect(R(i).x - 10, R(i).y - 10, 20, 20);
                Fill(t, Colours[_right[i]]);
                Fill(new Rect(R(i).x + 10, R(i).y - 3, 50, 6), new Color(0.4f, 0.4f, 0.45f));
                if (i == _select && !Done) Frame(new Rect(t.x - 4, t.y - 4, t.width + 8, t.height + 8), Color.white, 2);
            }
        }
    }

    /// <summary>Putting something together: press each part's direction in order. A wrong part doesn't fit.</summary>
    public sealed class Assemble : MiniGame
    {
        readonly Vector2Int[] _seq;
        int _at;

        public Assemble(int seed, int size) : base(seed, size)
        {
            _seq = new Vector2Int[Mathf.Clamp(size * 2, 4, 8)];
            for (int i = 0; i < _seq.Length; i++) _seq[i] = Directions[Rng.Next(Directions.Length)];
        }

        public override float Progress => _at / (float)_seq.Length;
        public override string Title => "Put it together";
        public override string Instructions => "Arrows: fit each part in the order shown";

        protected override void Step(float dt, MiniGameInput input)
        {
            if (input.Pressed == Vector2Int.zero) return;
            if (input.Pressed != _seq[_at]) { Fumble("Doesn't fit"); return; }
            _at++;
            if (_at == _seq.Length) Done = true;
        }

        public override MiniGameInput AutoInput() => Fumbling || Done ? default : MiniGameInput.Press(_seq[_at]);

        public override void Draw(Rect r)
        {
            float box = Mathf.Min(50f, (r.width - 20) / _seq.Length - 8);
            float total = _seq.Length * (box + 8) - 8;
            for (int i = 0; i < _seq.Length; i++)
            {
                var b = new Rect(r.center.x - total / 2 + i * (box + 8), r.center.y - box / 2 - 10, box, box);
                Fill(b, i < _at ? new Color(0.25f, 0.45f, 0.28f) : new Color(0.25f, 0.27f, 0.3f));
                Label(b, Arrow(_seq[i]), (int)(box * 0.6f), i < _at ? "#bff5c0" : i == _at ? "#ffe28a" : "#cfd6de");
                if (i == _at) Frame(b, Gold, 3);
            }
        }
    }

    /// <summary>A steady hand: your aim drifts; push against it to keep it on the mark until the bar fills.</summary>
    public sealed class SteadyHand : MiniGame
    {
        const float Target = 0.3f, Strength = 0.45f, Control = 1.2f;
        readonly float _need, _a, _b;
        Vector2 _pos;
        float _held;

        public SteadyHand(int seed, int size) : base(seed, size)
        {
            _need = 1.2f + 0.4f * Size;
            _a = (float)Rng.NextDouble() * 6.28f;
            _b = (float)Rng.NextDouble() * 6.28f;
            float angle = (float)Rng.NextDouble() * 6.28f;
            _pos = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * 0.6f;
        }

        Vector2 Drift => new Vector2(
            Mathf.Sin(Elapsed * 1.3f + _a) + 0.5f * Mathf.Sin(Elapsed * 3.1f + _b),
            Mathf.Cos(Elapsed * 1.1f + _b) + 0.5f * Mathf.Sin(Elapsed * 2.3f + _a)) * Strength;

        bool OnTarget => _pos.magnitude <= Target;

        public override float Progress => Mathf.Clamp01(_held / _need);
        public override string Title => "Steady…";
        public override string Instructions => "Arrows / stick: keep the sight on the mark";

        protected override void Step(float dt, MiniGameInput input)
        {
            _pos += (Drift + input.Held * Control) * dt;
            if (_pos.magnitude > 1f) _pos = _pos.normalized;
            _held = OnTarget ? _held + dt : Mathf.Max(0f, _held - dt * 0.5f);
            if (_held >= _need) Done = true;
        }

        public override MiniGameInput AutoInput() => MiniGameInput.Hold(-_pos * 6f - Drift / Control);

        public override void Draw(Rect r)
        {
            float radius = Mathf.Min(r.width, r.height) / 2f - 6;
            var c = r.center;
            Fill(new Rect(c.x - radius, c.y - radius, radius * 2, radius * 2), new Color(0.16f, 0.2f, 0.18f));
            var mark = new Rect(c.x - radius * Target, c.y - radius * Target, radius * Target * 2, radius * Target * 2);
            Frame(mark, OnTarget ? Good : Bad, 3);
            Label(mark, "✕", (int)(radius * 0.4f), "#ff8a80");
            var aim = c + new Vector2(_pos.x, -_pos.y) * radius;
            Fill(new Rect(aim.x - 14, aim.y - 1, 28, 2), Color.white);
            Fill(new Rect(aim.x - 1, aim.y - 14, 2, 28), Color.white);
            Frame(new Rect(aim.x - 9, aim.y - 9, 18, 18), Color.white, 2);
        }
    }

    /// <summary>Getting away: stroll, don't run. Step (Use) in time with the beat; rushing draws attention.</summary>
    public sealed class Getaway : MiniGame
    {
        const float Beat = 0.75f, Window = 0.14f;
        readonly int _need;
        int _steps, _lastBeat = -1;

        public Getaway(int seed, int size) : base(seed, size) => _need = Mathf.Clamp(size + 2, 3, 5);

        int BeatIndex => Mathf.RoundToInt(Elapsed / Beat);
        float OffBeat => Elapsed - BeatIndex * Beat;

        public override float Progress => _steps / (float)_need;
        public override string Title => "Slip away";
        public override string Instructions => "E: step as the ring closes. Nice and casual.";

        protected override void Step(float dt, MiniGameInput input)
        {
            if (!input.Use) return;
            if (BeatIndex == 0 || BeatIndex == _lastBeat || Mathf.Abs(OffBeat) > Window) { Fumble("Too hasty!", 0.3f); return; }
            _lastBeat = BeatIndex;
            _steps++;
            if (_steps == _need) Done = true;
        }

        public override MiniGameInput AutoInput() =>
            !Fumbling && BeatIndex > 0 && BeatIndex != _lastBeat && Mathf.Abs(OffBeat) < 0.06f ? MiniGameInput.Tap : default;

        public override void Draw(Rect r)
        {
            // A ring closing on the beat.
            float phase = Mathf.Repeat(Elapsed / Beat, 1f);
            var c = new Vector2(r.center.x, r.y + 60);
            Label(new Rect(c.x - 60, c.y - 60, 120, 120), "○", (int)Mathf.Lerp(110, 30, phase), "#cfd6de");
            Label(new Rect(c.x - 30, c.y - 30, 60, 60), "●", 30, Mathf.Abs(OffBeat) <= Window ? "#7fe08a" : "#6c7078");
            // Footsteps so far.
            for (int i = 0; i < _need; i++)
                Label(new Rect(r.center.x - _need * 20 + i * 40, r.y + 130, 40, 30), "◆", 18, i < _steps ? "#ffe28a" : "#4a4e56");
        }
    }
}
