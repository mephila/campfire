using System;
using System.Collections.Generic;
using Il2Cpp;
using MelonLoader;
using UnityEngine;

namespace CozyMenu
{
    class Name
    {
        const int MaxChars = 32;
        const float Interval = 0.25f;
        const float MinInterval = 0.1f;
        const float SpawnHold = 8f;
        const float JoinHold = 4f;
        const float WaitCap = 90f;
        const char Filler = '·';

        const int Typing = 0, Middle = 1;
        static readonly string[] Animations = { "typing", "open from middle" };

        readonly MelonPreferences_Entry<string> _text;
        readonly MelonPreferences_Entry<bool> _animated;
        readonly MelonPreferences_Entry<int> _animation;
        readonly MelonPreferences_Entry<float> _step;
        readonly MelonPreferences_Entry<float> _hold;
        readonly MelonPreferences_Entry<bool> _plainJoin;

        PlayerObject _seen;
        string _original;
        string _applied = "";
        float _next;
        float _spawnAt;
        float _holdUntil;
        float _nextScan;
        readonly HashSet<IntPtr> _known = new HashSet<IntPtr>();
        readonly Dictionary<IntPtr, KeyValuePair<PlayerObject, float>> _arriving = new Dictionary<IntPtr, KeyValuePair<PlayerObject, float>>();

        string _live;
        int _animLive = -1;
        float _cycleStart;

        public Name(MelonPreferences_Category cat)
        {
            _text = cat.CreateEntry("name", "", "name", "shown name, empty uses the steam name");
            _animated = cat.CreateEntry("animated_name", false, "animated name", "animates the name");
            _animation = cat.CreateEntry("animation", 0, "animation", "0 typing, 1 open from middle");
            _step = cat.CreateEntry("letter_every", 0.18f, "letter every", "seconds per animation step");
            _hold = cat.CreateEntry("hold_whole_word", 2.5f, "hold whole word", "seconds the whole name stays up");
            _plainJoin = cat.CreateEntry("plain_name_on_joins", true, "plain name on joins", "keeps the name plain while joining and while other players join");
        }

        bool Active
        {
            get { return (_text.Value ?? "").Trim().Length > 0 || _animated.Value; }
        }

        public void Draw(Panel p)
        {
            _text.Value = p.Text("name.text", "name", _text.Value, MaxChars);
            _animated.Value = p.Toggle("animated name", _animated.Value);
            if (_animated.Value)
            {
                _animation.Value = p.Choice(Animations, Mathf.Clamp(_animation.Value, 0, 1));
                _step.Value = p.Slider("letter every", Mathf.Clamp(_step.Value, MinInterval, 0.6f), MinInterval, 0.6f, v => Mathf.RoundToInt(v * 1000f) + " ms");
                _hold.Value = p.Slider("hold whole word", Mathf.Clamp(_hold.Value, 0.5f, 8f), 0.5f, 8f, v => v.ToString("0.0") + "s");
            }
            if (Active) _plainJoin.Value = p.Toggle("plain name on joins", _plainJoin.Value);
        }

        static string Live(PlayerObject p)
        {
            try { return p.PlayerName.ToString(); } catch { return null; }
        }

        static string Clip(string s, int max)
        {
            if (string.IsNullOrEmpty(s) || max <= 0) return "";
            return s.Length <= max ? s : s.Substring(0, max);
        }

        static bool Same(PlayerObject a, PlayerObject b)
        {
            if (a == null || b == null) return a == null && b == null;
            return a.Pointer == b.Pointer;
        }

        public void PutBack()
        {
            var p = _seen;
            string orig = _original;
            _original = null;
            _applied = "";
            if (p == null || orig == null) return;
            try { if (p.Object != null && p.HasStateAuthority && Live(p) != orig) p.PlayerName = orig; } catch { }
        }

        public void Update()
        {
            if (!Active)
            {
                if (_original != null) PutBack();
                return;
            }

            var p = PlayerTracker.MyPlayer;
            if (p == null || p.Object == null) { _seen = null; _original = null; return; }
            if (!p.HasStateAuthority) return;

            float now = Time.realtimeSinceStartup;
            if (!Same(p, _seen) || _original == null)
            {
                _seen = p;
                _original = Live(p) ?? "";
                _applied = "";
                _next = 0f;
                _spawnAt = now;
                _holdUntil = 0f;
                _nextScan = 0f;
                _known.Clear();
                _arriving.Clear();
                _live = null;
                _animLive = -1;
            }

            bool hold = Holding(p, now);
            if (now < _next) return;

            string want = hold ? Clip(Base, MaxChars) : Build();
            if (want.Length == 0) want = _original;
            if (want.Length == 0) return;
            if (want == _applied && want == Live(p)) return;

            float gap = _animated.Value ? Mathf.Min(Interval, _step.Value) : Interval;
            _next = now + Mathf.Max(MinInterval, gap);
            p.PlayerName = want;
            _applied = want;
        }

        string Base
        {
            get
            {
                string t = (_text.Value ?? "").Trim();
                return t.Length > 0 ? t : _original ?? "";
            }
        }

        bool Holding(PlayerObject me, float now)
        {
            if (!_plainJoin.Value) { _arriving.Clear(); return false; }
            if (me.SpawnedCharacter == null) _spawnAt = now;

            if (now >= _nextScan)
            {
                _nextScan = now + 0.5f;
                var players = PlayerTracker.Players;
                var seen = new HashSet<IntPtr>();
                if (players != null)
                    for (int i = 0; i < players.Count; i++)
                    {
                        var o = players[i];
                        if (o == null || Same(o, me)) continue;
                        seen.Add(o.Pointer);
                        if (_known.Add(o.Pointer)) _arriving[o.Pointer] = new KeyValuePair<PlayerObject, float>(o, now);
                    }
                _known.IntersectWith(seen);
            }

            if (_arriving.Count > 0)
            {
                var done = new List<IntPtr>();
                foreach (var kv in _arriving)
                {
                    var o = kv.Value.Key;
                    if (o == null || now - kv.Value.Value > WaitCap) { done.Add(kv.Key); continue; }
                    bool spawned;
                    try { spawned = o.SpawnedCharacter != null; } catch { done.Add(kv.Key); continue; }
                    if (spawned) { _holdUntil = Mathf.Max(_holdUntil, now + JoinHold); done.Add(kv.Key); }
                }
                foreach (var k in done) _arriving.Remove(k);
            }

            return _arriving.Count > 0 || now < _holdUntil || now < _spawnAt + SpawnHold;
        }

        string Build()
        {
            string name = Clip(Base, MaxChars);
            if (!_animated.Value || name.Length < 2) return name;

            int a = Mathf.Clamp(_animation.Value, 0, 1);
            if (_live == null || _animLive < 0) { _live = name; _animLive = a; Restart(); }
            else if ((name != _live || a != _animLive) && AtLowPoint(_live))
            {
                _live = name;
                _animLive = a;
                Restart();
            }
            return _animLive == Middle ? Reveal(_live) : Typed(_live);
        }

        float Clock { get { return Time.realtimeSinceStartup - _cycleStart; } }

        void Restart() { _cycleStart = Time.realtimeSinceStartup; }

        float Step { get { return Mathf.Max(MinInterval, _step.Value); } }

        float Hold { get { return Mathf.Clamp(_hold.Value, 0.5f, 8f); } }

        int Phase(int steps, out bool empty)
        {
            float step = Step;
            float up = steps * step;
            float down = steps * step;
            float cycle = up + Hold + down + 0.4f;
            float t = Clock % cycle;
            int at;
            if (t < up) at = 1 + (int)(t / step);
            else if (t < up + Hold) at = steps;
            else if (t < up + Hold + down) at = steps - 1 - (int)((t - up - Hold) / step);
            else at = 0;
            at = Mathf.Clamp(at, 0, steps);
            empty = at <= 0;
            return at;
        }

        bool AtLowPoint(string full)
        {
            int n = full.Length;
            if (n < 2) return true;
            bool empty;
            if (_animLive == Middle)
            {
                int mid = n / 2;
                Phase(Mathf.Max(mid, n - 1 - mid) + 1, out empty);
            }
            else Phase(n, out empty);
            return empty;
        }

        string Typed(string full)
        {
            bool empty;
            int at = Phase(full.Length, out empty);
            return full.Substring(0, Mathf.Max(1, at));
        }

        string Reveal(string full)
        {
            int n = full.Length;
            int mid = n / 2;
            bool empty;
            int open = Phase(Mathf.Max(mid, n - 1 - mid) + 1, out empty);
            var buf = new char[n];
            for (int i = 0; i < n; i++) buf[i] = !empty && Mathf.Abs(i - mid) < open ? full[i] : Filler;
            return new string(buf);
        }
    }
}
