using System;
using UnityEngine;

namespace CozyMenu
{
    public class Panel
    {
        public const float Width = 280f;
        public const float TitleHeight = 30f;
        const float Pad = 12f;

        static readonly Color Back = new Color(0.10f, 0.11f, 0.13f, 0.96f);
        static readonly Color Bar = new Color(0.14f, 0.15f, 0.18f, 1f);
        static readonly Color Line = new Color(0.24f, 0.25f, 0.29f, 1f);
        static readonly Color Hover = new Color(0.30f, 0.31f, 0.36f, 1f);
        static readonly Color Accent = new Color(1f, 0.54f, 0.24f, 1f);
        static readonly Color Ink = new Color(0.92f, 0.92f, 0.94f, 1f);
        static readonly Color Dim = new Color(0.62f, 0.63f, 0.68f, 1f);

        public float Scale { get; private set; } = 1f;
        public float Used { get { return (_cy - _wy) / Scale; } }

        Vector2 _mouse;
        bool _down;
        bool _pressed;
        int _drag = -1;
        int _id;
        Vector2 _grab;

        float _wx, _wy, _cy;

        Font _font;
        bool _fontTried;
        GUIStyle _box;
        GUIStyle _left, _right, _center;
        float _styled = -1f;
        bool _measure = true;

        string _focus;
        readonly System.Text.StringBuilder _typed = new System.Text.StringBuilder();

        internal bool Typing { get { return _focus != null; } }

        internal void Unfocus()
        {
            _focus = null;
            _typed.Length = 0;
        }

        internal void Feed(Event e)
        {
            var type = e.type;
            if (e.isMouse || type == EventType.Repaint) _mouse = e.mousePosition;
            if (type == EventType.MouseDown && e.button == 0) { _down = true; _pressed = true; }
            if (type == EventType.MouseUp && e.button == 0) _down = false;

            if (_focus == null || type != EventType.KeyDown) return;
            var key = e.keyCode;
            if (key == KeyCode.Return || key == KeyCode.KeypadEnter) { Unfocus(); return; }
            if (key == KeyCode.Backspace) { _typed.Append('\b'); return; }
            if (key == KeyCode.V && (e.control || e.command))
            {
                try { _typed.Append(GUIUtility.systemCopyBuffer ?? ""); } catch { }
                return;
            }
            char c = e.character;
            if (c != '\0' && !char.IsControl(c)) _typed.Append(c);
        }

        internal void EndFrame() { _pressed = false; }

        internal void Reset()
        {
            _drag = -1;
            _down = false;
            _pressed = false;
            Unfocus();
        }

        internal void Begin()
        {
            _id = 0;
            Scale = Mathf.Max(1f, Screen.height / 1080f);
            if (Mathf.Approximately(_styled, Scale) && _left != null) return;
            _styled = Scale;
            if (!_fontTried)
            {
                _fontTried = true;
                try { _font = Font.CreateDynamicFontFromOSFont(new[] { "Segoe UI", "Tahoma", "Arial", "DejaVu Sans", "Liberation Sans" }, 14); } catch { _font = null; }
            }
            if (_box == null)
            {
                _box = new GUIStyle();
                _box.border = new RectOffset(0, 0, 0, 0);
                _box.padding = new RectOffset(0, 0, 0, 0);
                _box.margin = new RectOffset(0, 0, 0, 0);
                _box.normal.background = Texture2D.whiteTexture;
            }
            _left = TextStyle(TextAnchor.MiddleLeft, Ink);
            _right = TextStyle(TextAnchor.MiddleRight, Dim);
            _center = TextStyle(TextAnchor.MiddleCenter, Ink);
        }

        GUIStyle TextStyle(TextAnchor anchor, Color colour)
        {
            var s = new GUIStyle();
            if (_font != null) s.font = _font;
            s.fontSize = Mathf.RoundToInt(13f * Scale);
            s.alignment = anchor;
            s.padding = new RectOffset(0, 0, 0, 0);
            s.margin = new RectOffset(0, 0, 0, 0);
            s.wordWrap = false;
            s.clipping = TextClipping.Overflow;
            s.richText = false;
            s.normal.textColor = colour;
            return s;
        }

        void Label(Rect r, string text, GUIStyle style)
        {
            style.Draw(r, new GUIContent(text), false, false, false, false);
        }

        float Measure(string text)
        {
            if (_measure)
            {
                try { return _left.CalcSize(new GUIContent(text)).x; }
                catch { _measure = false; }
            }
            return text.Length * 7f * Scale;
        }

        void Fill(Rect r, Color c)
        {
            var was = GUI.color;
            GUI.color = c;
            _box.Draw(r, GUIContent.none, false, false, false, false);
            GUI.color = was;
        }

        internal bool DragWindow(Rect title, ref float x, ref float y, float w, float h)
        {
            if (_pressed && title.Contains(_mouse)) { _drag = -2; _grab = _mouse - new Vector2(x, y); }
            if (_drag != -2) return false;
            if (!_down) { _drag = -1; return false; }
            x = Mathf.Clamp(_mouse.x - _grab.x, 0f, Mathf.Max(0f, Screen.width - w));
            y = Mathf.Clamp(_mouse.y - _grab.y, 0f, Mathf.Max(0f, Screen.height - h));
            return true;
        }

        internal void Frame(Rect r, string title)
        {
            Fill(new Rect(r.x - 1, r.y - 1, r.width + 2, r.height + 2), Line);
            Fill(r, Back);
            Fill(new Rect(r.x, r.y, r.width, TitleHeight * Scale), Bar);
            Fill(new Rect(r.x, r.y, r.width, 2 * Scale), Accent);
            Label(new Rect(r.x + Pad * Scale, r.y + 2 * Scale, r.width - Pad * 2 * Scale, (TitleHeight - 2) * Scale), title, _left);
            _wx = r.x;
            _wy = r.y;
        }

        internal void At(float x, float y)
        {
            _wx = x;
            _cy = y;
        }

        Rect Row(float h)
        {
            var r = new Rect(_wx + Pad * Scale, _cy, (Width - Pad * 2) * Scale, h * Scale);
            _cy += h * Scale;
            return r;
        }

        Rect Wide(Rect r)
        {
            float g = 6f * Scale;
            return new Rect(r.x - g, r.y, r.width + g * 2, r.height);
        }

        bool Over(Rect r) { return r.Contains(_mouse); }

        bool Clicked(Rect r) { return _pressed && _drag == -1 && Over(r); }

        public void Gap(float h)
        {
            _cy += h * Scale;
        }

        internal bool Header(string title, bool folded)
        {
            var r = Row(24);
            Fill(new Rect(r.x, r.y + r.height - 1 * Scale, r.width, 1 * Scale), Line);
            Label(r, title, _left);
            Label(r, folded ? "+" : "-", _right);
            Gap(4f);
            return Clicked(Wide(r));
        }

        public bool Toggle(string label, bool value)
        {
            var r = Row(24);
            var hit = Wide(r);
            if (Over(hit)) Fill(hit, Bar);
            float b = 16f * Scale;
            var box = new Rect(r.x, r.y + (r.height - b) / 2f, b, b);
            Fill(box, Line);
            if (value) Fill(new Rect(box.x + 3 * Scale, box.y + 3 * Scale, b - 6 * Scale, b - 6 * Scale), Accent);
            Label(new Rect(r.x + b + 8 * Scale, r.y, r.width - b - 8 * Scale, r.height), label, _left);
            return Clicked(hit) ? !value : value;
        }

        public bool Button(string label)
        {
            var r = Row(24);
            r.height -= 2 * Scale;
            Fill(r, Over(r) ? Hover : Line);
            Label(r, label, _center);
            Gap(4f);
            return Clicked(r);
        }

        public int Buttons(string[] labels, int active)
        {
            int clicked = -1;
            float g = 4f * Scale;
            float full = (Width - Pad * 2) * Scale;
            var need = new float[labels.Length];
            for (int i = 0; i < labels.Length; i++)
                need[i] = Measure(labels[i]) + 18f * Scale;
            int start = 0;
            while (start < labels.Length)
            {
                int end = start;
                float used = 0f;
                while (end < labels.Length)
                {
                    float next = used + (end > start ? g : 0f) + need[end];
                    if (end > start && next > full) break;
                    used = next;
                    end++;
                }
                var r = Row(24);
                r.height -= 2 * Scale;
                int n = end - start;
                float extra = Mathf.Max(0f, (r.width - used) / n);
                float bx = r.x;
                for (int i = start; i < end; i++)
                {
                    float bw = i == end - 1 ? r.xMax - bx : need[i] + extra;
                    var b = new Rect(bx, r.y, bw, r.height);
                    bx += bw + g;
                    Fill(b, i == active ? Accent : Over(b) ? Hover : Line);
                    Label(b, labels[i], _center);
                    if (Clicked(b)) clicked = i;
                }
                Gap(4f);
                start = end;
            }
            Gap(2f);
            return clicked;
        }

        public int Choice(string[] labels, int index)
        {
            int c = Buttons(labels, index);
            return c >= 0 ? c : index;
        }

        public string Text(string key, string label, string value, int max)
        {
            value = value ?? "";
            Label(Row(20), label, _left);
            var r = Row(24);
            r.height -= 2 * Scale;
            bool focused = _focus == key;
            if (_pressed && _drag == -1)
            {
                if (Over(r)) { _focus = key; _typed.Length = 0; focused = true; }
                else if (focused) { Unfocus(); focused = false; }
            }
            if (focused && _typed.Length > 0)
            {
                var sb = new System.Text.StringBuilder(value);
                foreach (char ch in _typed.ToString())
                {
                    if (ch == '\b') { if (sb.Length > 0) sb.Length--; }
                    else if (ch != '\r' && ch != '\n' && sb.Length < max) sb.Append(ch);
                }
                _typed.Length = 0;
                value = sb.ToString();
            }
            Fill(r, focused ? Hover : Line);
            if (focused) Fill(new Rect(r.x, r.yMax - 2 * Scale, r.width, 2 * Scale), Accent);
            string shown = value;
            bool caret = focused && ((int)(Time.realtimeSinceStartup * 2f) & 1) == 0;
            var inner = new Rect(r.x + 6 * Scale, r.y, r.width - 12 * Scale, r.height);
            while (shown.Length > 0 && Measure(shown + "|") > inner.width) shown = shown.Substring(1);
            Label(inner, shown + (caret ? "|" : ""), _left);
            Gap(4f);
            return value;
        }

        public float Slider(string label, float value, float min, float max, Func<float, string> show, bool log = false)
        {
            int id = ++_id;
            var top = Row(20);
            Label(top, label, _left);
            Label(top, show != null ? show(value) : value.ToString("0.##"), _right);
            var r = Row(18);
            var track = new Rect(r.x, r.y + 5 * Scale, r.width, 6 * Scale);
            float t = ToT(value, min, max, log);
            if (Clicked(Wide(r))) _drag = id;
            if (_drag == id)
            {
                if (_down)
                {
                    t = Mathf.Clamp01((_mouse.x - track.x) / track.width);
                    value = FromT(t, min, max, log);
                }
                else _drag = -1;
            }
            Fill(track, Line);
            Fill(new Rect(track.x, track.y, track.width * t, track.height), Accent);
            float kx = track.x + track.width * t;
            Fill(new Rect(kx - 5 * Scale, track.y - 4 * Scale, 10 * Scale, track.height + 8 * Scale), Ink);
            Gap(4f);
            return value;
        }

        static float ToT(float v, float min, float max, bool log)
        {
            v = Mathf.Clamp(v, min, max);
            if (log && min > 0f) return Mathf.Log(v / min) / Mathf.Log(max / min);
            return Mathf.InverseLerp(min, max, v);
        }

        static float FromT(float t, float min, float max, bool log)
        {
            if (log && min > 0f) return min * Mathf.Pow(max / min, Mathf.Clamp01(t));
            return Mathf.Lerp(min, max, t);
        }
    }
}
