using System;
using System.Collections;
using System.Collections.Generic;
using Cozy;
using UnityEngine;

namespace CozyMenu
{
    class Menu
    {
        class Section
        {
            public string Title;
            public Action<Panel> Draw;
            public bool Folded;
        }

        readonly List<Section> _sections = new List<Section>();

        readonly SettingsFile _cat;
        readonly Log _log;
        readonly Setting<KeyCode> _key;
        readonly Setting<float> _x;
        readonly Setting<float> _y;

        Size _size;
        Name _name;
        LiveTags _tags;
        LiveChat _chat;

        bool _open;
        bool _keyHeld;
        bool _locked;
        bool _forced;
        float _height = 120f;

        readonly Panel _panel = new Panel();

        public Menu(SettingsFile cat, Log log, HarmonyLib.Harmony harmony)
        {
            _cat = cat;
            _log = log;
            _key = _cat.Add("key", KeyCode.F6, "key", "opens and closes the menu");
            _x = _cat.Add("x", 40f, "x", "window position");
            _y = _cat.Add("y", 200f, "y", "window position");
            _size = new Size(_cat);
            _name = new Name(_cat);
            _tags = new LiveTags();
            try { _chat = new LiveChat(harmony, log); } catch (Exception e) { _log.Error(e); }
            Add("size", _size.Draw);
            Add("name", _name.Draw);
            _log.Msg("press " + _key.Value.ToString().ToLowerInvariant() + " to open the menu :)");
        }

        void Add(string title, Action<Panel> draw)
        {
            _sections.Add(new Section { Title = title, Draw = draw });
        }

        public IEnumerator AfterUpdates()
        {
            while (true)
            {
                yield return null;
                try { _size.AfterUpdates(); } catch { }
            }
        }

        public void Update()
        {
            try { _size.Update(); } catch (Exception e) { _log.Error(e); }
            try { _name.Update(); } catch (Exception e) { _log.Error(e); }
            try { _tags.Update(); } catch (Exception e) { _log.Error(e); }
            if (_chat != null) try { _chat.Update(); } catch (Exception e) { _log.Error(e); }
            if (_open) Hold();
            else Release();
        }

        public void Quit()
        {
            Release();
            _size.Unsize();
            _name.PutBack();
            _cat.Save();
        }

        void Hold()
        {
            if (!_locked)
            {
                try { UIInputDisable.LockInput(); _locked = true; } catch { }
                try
                {
                    if (Singleton<InputManager>.InstanceFound())
                    {
                        Singleton<InputManager>.Instance.ForceCursorVisible(true);
                        _forced = true;
                    }
                }
                catch { }
            }
            if (Cursor.lockState != CursorLockMode.None) Cursor.lockState = CursorLockMode.None;
            if (!Cursor.visible) Cursor.visible = true;
        }

        void Release()
        {
            if (_locked) try { UIInputDisable.UnlockInput(); } catch { }
            _locked = false;
            if (_forced)
                try
                {
                    if (Singleton<InputManager>.InstanceFound())
                        Singleton<InputManager>.Instance.ForceCursorVisible(false);
                }
                catch { }
            _forced = false;
        }

        void Toggle()
        {
            _open = !_open;
            _panel.Reset();
            if (!_open) _cat.Save();
        }

        public void Gui()
        {
            var e = Event.current;
            if (e == null) return;
            var type = e.type;

            if (type == EventType.KeyDown && e.keyCode != KeyCode.None)
            {
                var key = e.keyCode;
                if (key == _key.Value)
                {
                    if (!_keyHeld) Toggle();
                    _keyHeld = true;
                }
                else if (key == KeyCode.Escape && _open)
                {
                    if (_panel.Typing) _panel.Unfocus();
                    else Toggle();
                }
            }
            else if (type == EventType.KeyUp && e.keyCode == _key.Value) _keyHeld = false;

            _panel.Feed(e);
            if (type != EventType.Repaint) return;

            if (_open)
            {
                GUI.depth = -900;
                try { Draw(); }
                catch (Exception ex) { _log.Error(ex); Toggle(); }
            }
            _panel.EndFrame();
        }

        void Draw()
        {
            var p = _panel;
            p.Begin();
            float s = p.Scale;
            float w = Panel.Width * s;
            float h = _height * s;

            float x = Mathf.Clamp(_x.Value, 0f, Mathf.Max(0f, Screen.width - w));
            float y = Mathf.Clamp(_y.Value, 0f, Mathf.Max(0f, Screen.height - h));
            if (p.DragWindow(new Rect(x, y, w, Panel.TitleHeight * s), ref x, ref y, w, h))
            {
                _x.Value = x;
                _y.Value = y;
            }

            p.Frame(new Rect(x, y, w, h), "cozymenu");
            p.At(x, y + (Panel.TitleHeight + 6f) * s);

            foreach (var sec in _sections)
            {
                if (p.Header(sec.Title, sec.Folded)) sec.Folded = !sec.Folded;
                if (sec.Folded) continue;
                try { sec.Draw(p); }
                catch (Exception ex) { _log.Error(sec.Title + ": " + ex); }
                p.Gap(6f);
            }

            _height = Mathf.Max(80f, p.Used + 6f);
        }
    }
}
