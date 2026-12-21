using System;
using System.Collections;
using System.Collections.Generic;
using Il2Cpp;
using MelonLoader;
using UnityEngine;

[assembly: MelonInfo(typeof(CozyMenu.Menu), "cozymenu", "2.0.0", "mephila")]
[assembly: MelonGame("Kitbash Games", "Cozy Campfire Club")]

namespace CozyMenu
{
    public class Menu : MelonMod
    {
        class Section
        {
            public string Title;
            public Action<Panel> Draw;
            public bool Folded;
        }

        readonly List<Section> _sections = new List<Section>();

        MelonPreferences_Category _cat;
        MelonPreferences_Entry<KeyCode> _key;
        MelonPreferences_Entry<float> _x;
        MelonPreferences_Entry<float> _y;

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

        public override void OnInitializeMelon()
        {
            _cat = MelonPreferences.CreateCategory("cozymenu");
            _key = _cat.CreateEntry("key", KeyCode.F6, "key", "opens and closes the menu");
            _x = _cat.CreateEntry("x", 40f, "x", "window position");
            _y = _cat.CreateEntry("y", 200f, "y", "window position");
            _size = new Size(_cat);
            _name = new Name(_cat);
            _tags = new LiveTags();
            try { _chat = new LiveChat(HarmonyInstance, LoggerInstance); } catch (Exception e) { LoggerInstance.Error(e); }
            Add("size", _size.Draw);
            Add("name", _name.Draw);
            MelonCoroutines.Start(AfterUpdates());
            LoggerInstance.Msg("press " + _key.Value.ToString().ToLowerInvariant() + " to open the menu :)");
        }

        void Add(string title, Action<Panel> draw)
        {
            _sections.Add(new Section { Title = title, Draw = draw });
        }

        IEnumerator AfterUpdates()
        {
            while (true)
            {
                yield return null;
                try { _size.AfterUpdates(); } catch { }
            }
        }

        public override void OnUpdate()
        {
            try { _size.Update(); } catch (Exception e) { LoggerInstance.Error(e); }
            try { _name.Update(); } catch (Exception e) { LoggerInstance.Error(e); }
            try { _tags.Update(); } catch (Exception e) { LoggerInstance.Error(e); }
            if (_chat != null) try { _chat.Update(); } catch (Exception e) { LoggerInstance.Error(e); }
            if (_open) Hold();
            else Release();
        }

        public override void OnApplicationQuit()
        {
            Release();
            _size.Unsize();
            _name.PutBack();
            _cat.SaveToFile(false);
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
            if (!_open) _cat.SaveToFile(false);
        }

        public override void OnGUI()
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
                catch (Exception ex) { LoggerInstance.Error(ex); Toggle(); }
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
                catch (Exception ex) { LoggerInstance.Error(sec.Title + ": " + ex); }
                p.Gap(6f);
            }

            _height = Mathf.Max(80f, p.Used + 6f);
        }
    }
}
