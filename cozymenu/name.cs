using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using BepInEx.Configuration;
using UnityEngine;

namespace CozyMenu
{
    class Name
    {
        const int MaxChars = 32;
        const int TagChars = 6;
        const float Interval = 0.25f;
        const float MinInterval = 0.1f;
        const float SpawnHold = 8f;
        const float JoinHold = 4f;
        const float WaitCap = 90f;
        const string Close = "</color>";
        const string Blank = " ";
        const char Filler = '~';

        const int Off = 0, One = 1, Fade = 2, Gradient = 3, Rainbow = 4, Letters = 5;
        static readonly string[] Modes = { "off", "one colour", "two colour fade", "gradient", "rainbow", "rainbow letters" };

        const int Typing = 0, Middle = 1;
        static readonly string[] Animations = { "typing", "open from middle" };

        readonly ConfigEntry<string> _text;
        readonly ConfigEntry<bool> _animated;
        readonly ConfigEntry<int> _animation;
        readonly ConfigEntry<float> _step;
        readonly ConfigEntry<float> _hold;

        readonly ConfigEntry<int> _mode;
        readonly ConfigEntry<Color> _a;
        readonly ConfigEntry<Color> _b;
        readonly ConfigEntry<bool> _move;
        readonly ConfigEntry<float> _speed;
        readonly ConfigEntry<bool> _chat;
        readonly ConfigEntry<bool> _plainJoin;

        PlayerObject _seen;
        string _original;
        string _applied = "";
        float _next;
        float _spawnAt;
        float _holdUntil;
        float _nextScan;
        readonly HashSet<PlayerObject> _known = new HashSet<PlayerObject>();
        readonly Dictionary<PlayerObject, float> _arriving = new Dictionary<PlayerObject, float>();

        string _live;
        int _animLive = -1;
        float _cycleStart;

        public Name(ConfigFile cfg)
        {
            _text = cfg.Bind("name", "name", "", "shown name, empty uses the steam name");
            _animated = cfg.Bind("name", "animated name", false, "animates the name");
            _animation = cfg.Bind("name", "animation", 0, new ConfigDescription("0 typing, 1 open from middle", new AcceptableValueRange<int>(0, 1)));
            _step = cfg.Bind("name", "letter every", 0.18f, new ConfigDescription("seconds per animation step", new AcceptableValueRange<float>(MinInterval, 0.6f)));
            _hold = cfg.Bind("name", "hold whole word", 2.5f, new ConfigDescription("seconds the whole name stays up", new AcceptableValueRange<float>(0.5f, 8f)));

            _mode = cfg.Bind("name colour", "mode", 0, new ConfigDescription("0 off, 1 one colour, 2 two colour fade, 3 gradient, 4 rainbow, 5 rainbow letters", new AcceptableValueRange<int>(0, 5)));
            _a = cfg.Bind("name colour", "colour", (Color)new Color32(255, 143, 203, 255), "the one colour, and the first colour of fade and gradient");
            _b = cfg.Bind("name colour", "second colour", (Color)new Color32(111, 182, 255, 255), "second colour of fade and gradient");
            _move = cfg.Bind("name colour", "moving gradient", false, "the gradient slides along the name");
            _speed = cfg.Bind("name colour", "speed", 0.5f, new ConfigDescription("speed of the moving modes", new AcceptableValueRange<float>(0.05f, 2f)));
            _chat = cfg.Bind("name colour", "chat follows colour", false, "chat messages use the name colour");
            _plainJoin = cfg.Bind("name colour", "plain name on joins", true, "keeps the name plain while joining and while other players join");
        }

        bool Active
        {
            get { return _text.Value.Trim().Length > 0 || _animated.Value || _mode.Value != Off; }
        }

        bool ColourMoves
        {
            get
            {
                int m = _mode.Value;
                return m == Fade || m == Rainbow || m == Letters || (m == Gradient && _move.Value);
            }
        }

        public void DrawName(Panel p)
        {
            _text.Value = p.Text("name.text", "name", _text.Value, MaxChars);
            _animated.Value = p.Toggle("animated name", _animated.Value);
            if (_animated.Value)
            {
                _animation.Value = p.Choice(Animations, _animation.Value);
                _step.Value = p.Slider("letter every", _step.Value, MinInterval, 0.6f, v => Mathf.RoundToInt(v * 1000f) + " ms");
                _hold.Value = p.Slider("hold whole word", _hold.Value, 0.5f, 8f, v => v.ToString("0.0") + "s");
            }
        }

        public void DrawColour(Panel p)
        {
            _mode.Value = p.Choice(Modes, _mode.Value);
            int m = _mode.Value;
            if (m == One) _a.Value = p.Colour("colour", _a.Value);
            if (m == Fade || m == Gradient)
            {
                _a.Value = p.Colour("first colour", _a.Value);
                _b.Value = p.Colour("second colour", _b.Value);
            }
            if (m == Gradient) _move.Value = p.Toggle("moving gradient", _move.Value);
            if (ColourMoves) _speed.Value = p.Slider("speed", _speed.Value, 0.05f, 2f, v => v.ToString("0.00") + "x");
            if (m == One || m == Fade || m == Rainbow) _chat.Value = p.Toggle("chat follows colour", _chat.Value);
            if (Active) _plainJoin.Value = p.Toggle("plain name on joins", _plainJoin.Value);
        }

        static string Live(PlayerObject p)
        {
            try { return p.PlayerName.ToString(); } catch { return null; }
        }

        static string Strip(string s)
        {
            return string.IsNullOrEmpty(s) ? "" : Regex.Replace(s, "<[^>]*>", "");
        }

        static string Clip(string s, int max)
        {
            if (string.IsNullOrEmpty(s) || max <= 0) return "";
            return s.Length <= max ? s : s.Substring(0, max);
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
            if (!ReferenceEquals(p, _seen) || _original == null)
            {
                _seen = p;
                _original = Strip(Live(p) ?? "");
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
            if (ColourMoves) gap = Mathf.Min(gap, MinInterval);
            _next = now + Mathf.Max(MinInterval, gap);
            p.PlayerName = want;
            _applied = want;
        }

        string Base
        {
            get
            {
                string t = _text.Value.Trim();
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
                _known.RemoveWhere(x => x == null);
                foreach (var o in PlayerTracker.Players)
                {
                    if (o == null || ReferenceEquals(o, me)) continue;
                    if (_known.Add(o)) _arriving[o] = now;
                }
            }

            if (_arriving.Count > 0)
            {
                var done = new List<PlayerObject>();
                foreach (var kv in _arriving)
                {
                    var o = kv.Key;
                    if (o == null || now - kv.Value > WaitCap) { done.Add(o); continue; }
                    if (o.SpawnedCharacter != null) { _holdUntil = Mathf.Max(_holdUntil, now + JoinHold); done.Add(o); }
                }
                foreach (var o in done) _arriving.Remove(o);
            }

            return _arriving.Count > 0 || now < _holdUntil || now < _spawnAt + SpawnHold;
        }

        int ColourCost
        {
            get
            {
                int m = _mode.Value;
                if (m == Off) return 0;
                return _chat.Value && (m == One || m == Fade || m == Rainbow) ? TagChars * 2 : TagChars;
            }
        }

        string Build()
        {
            string name = Clip(Base, MaxChars);
            string body = name;

            if (_animated.Value)
            {
                int a = _animation.Value;
                string target = Clip(name, Mathf.Max(1, MaxChars - ColourCost));
                if (_live == null || _animLive < 0) { _live = target; _animLive = a; Restart(); }
                else if ((target != _live || a != _animLive) && AtLowPoint(_live))
                {
                    _live = target;
                    _animLive = a;
                    Restart();
                }
                body = _animLive == Middle ? Reveal(_live) : Typed(_live);
            }

            body = Clip(body, MaxChars);
            if (body.Length == 0) return Blank;
            return Colourise(body);
        }

        float Clock { get { return Time.realtimeSinceStartup - _cycleStart; } }

        void Restart() { _cycleStart = Time.realtimeSinceStartup; }

        float Step { get { return Mathf.Max(MinInterval, _step.Value); } }

        int Phase(int steps, out bool empty)
        {
            float step = Step;
            float up = steps * step;
            float down = steps * step;
            float cycle = up + _hold.Value + down + 0.4f;
            float t = Clock % cycle;
            int at;
            if (t < up) at = 1 + (int)(t / step);
            else if (t < up + _hold.Value) at = steps;
            else if (t < up + _hold.Value + down) at = steps - 1 - (int)((t - up - _hold.Value) / step);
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
            int n = full.Length;
            if (n < 2) return full;
            bool empty;
            return full.Substring(0, Phase(n, out empty));
        }

        string Reveal(string full)
        {
            int n = full.Length;
            if (n < 2) return full;
            int mid = n / 2;
            bool empty;
            int open = Phase(Mathf.Max(mid, n - 1 - mid) + 1, out empty);
            if (empty) return new string(Filler, n);
            var buf = new char[n];
            for (int i = 0; i < n; i++) buf[i] = Mathf.Abs(i - mid) < open ? full[i] : Filler;
            return new string(buf);
        }

        float Hue { get { return Time.realtimeSinceStartup * _speed.Value; } }

        static string Hex(Color c)
        {
            const string d = "0123456789abcdef";
            return "<#" + d[Mathf.Clamp(Mathf.RoundToInt(c.r * 15f), 0, 15)] + d[Mathf.Clamp(Mathf.RoundToInt(c.g * 15f), 0, 15)] + d[Mathf.Clamp(Mathf.RoundToInt(c.b * 15f), 0, 15)] + ">";
        }

        string Colourise(string plain)
        {
            if (plain == Blank) return plain;
            switch (_mode.Value)
            {
                case One: return Wrap(plain, _a.Value);
                case Fade: return Wrap(plain, Color.Lerp(_a.Value, _b.Value, Mathf.PingPong(Hue * 2f, 1f)));
                case Gradient: return Graded(plain);
                case Rainbow: return Wrap(plain, Color.HSVToRGB(Mathf.Repeat(Hue, 1f), 0.6f, 1f));
                case Letters: return Rainbowed(plain);
                default: return plain;
            }
        }

        string Wrap(string plain, Color c)
        {
            string tag = Hex(c);
            if (_chat.Value)
            {
                int space = MaxChars - tag.Length * 2;
                return tag + tag + (plain.Length > space ? plain.Substring(0, space) : plain);
            }
            if (plain.Length + tag.Length + Close.Length <= MaxChars) return tag + plain + Close;
            int room = MaxChars - tag.Length;
            return tag + (plain.Length > room ? plain.Substring(0, room) : plain);
        }

        string Graded(string plain)
        {
            int n = plain.Length;
            int k = Mathf.Min(n, (MaxChars - n) / TagChars);
            if (k < 1)
            {
                int room = MaxChars - TagChars;
                return Hex(_a.Value) + (n > room ? plain.Substring(0, room) : plain);
            }
            var sb = new StringBuilder();
            for (int i = 0; i < k; i++)
            {
                int from = i * n / k;
                int to = (i + 1) * n / k;
                float t = k == 1 ? 0f : i / (k - 1f);
                if (_move.Value) t = Mathf.PingPong(t + Hue * 2f, 1f);
                sb.Append(Hex(Color.Lerp(_a.Value, _b.Value, t))).Append(plain, from, to - from);
            }
            return sb.ToString();
        }

        string Rainbowed(string plain)
        {
            var sb = new StringBuilder();
            float off = Hue;
            int i = 0;
            for (; i < plain.Length; i++)
            {
                char ch = plain[i];
                if (char.IsWhiteSpace(ch))
                {
                    if (sb.Length + 1 > MaxChars) break;
                    sb.Append(ch);
                    continue;
                }
                var c = Color.HSVToRGB(Mathf.Repeat(off + i * 0.09f, 1f), 0.6f, 1f);
                if (sb.Length + TagChars + 1 > MaxChars) break;
                sb.Append(Hex(c)).Append(ch);
            }
            for (; i < plain.Length && sb.Length < MaxChars; i++) sb.Append(plain[i]);
            return sb.ToString();
        }
    }
}
