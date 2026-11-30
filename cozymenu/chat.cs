using System.Collections.Generic;
using System.Reflection;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace CozyMenu
{
    class LiveChat
    {
        const float Every = 0.1f;

        static readonly FieldInfo FText = typeof(ChatPopupEntry).GetField("chatText", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        static PropertyInfo _text;

        class Line
        {
            public PlayerObject From;
            public string Head;
            public string Rest;
            public string Shown;
        }

        static readonly Dictionary<ChatPopupEntry, Line> Lines = new Dictionary<ChatPopupEntry, Line>();
        static readonly List<ChatPopupEntry> Dead = new List<ChatPopupEntry>();
        static PlayerObject _from;
        float _next;

        public LiveChat(Harmony harmony, ManualLogSource log)
        {
            var display = AccessTools.Method(typeof(ChatManager), "DisplayMessage");
            var add = AccessTools.Method(typeof(UI.ChatPopup), "AddMessage", new[] { typeof(string), typeof(bool) });
            if (display == null || add == null || FText == null)
            {
                log.LogWarning("no ChatManager.DisplayMessage or ChatPopup.AddMessage");
                return;
            }
            harmony.Patch(display, prefix: new HarmonyMethod(typeof(LiveChat), nameof(BeforeDisplay)), postfix: new HarmonyMethod(typeof(LiveChat), nameof(AfterDisplay)));
            harmony.Patch(add, postfix: new HarmonyMethod(typeof(LiveChat), nameof(AfterAdd)));
        }

        static void BeforeDisplay(PlayerObject fromPlayer) { _from = fromPlayer; }

        static void AfterDisplay() { _from = null; }

        static void AfterAdd(string message, ChatPopupEntry __result)
        {
            var from = _from;
            if (from == null || __result == null || string.IsNullOrEmpty(message)) return;
            try
            {
                string name = from.PlayerName.ToString();
                string marker = ">" + name + ":</color>";
                if (!message.StartsWith("<color=#")) return;
                int i = message.IndexOf(marker, System.StringComparison.Ordinal);
                if (i < 0) return;
                Lines[__result] = new Line
                {
                    From = from,
                    Head = message.Substring(0, i + 1),
                    Rest = message.Substring(i + marker.Length),
                    Shown = name
                };
            }
            catch { }
        }

        public void Update()
        {
            float now = Time.realtimeSinceStartup;
            if (now < _next || Lines.Count == 0) return;
            _next = now + Every;

            Dead.Clear();
            foreach (var kv in Lines)
            {
                if (kv.Key == null) { Dead.Add(kv.Key); continue; }
                var line = kv.Value;
                string name;
                try
                {
                    if (line.From == null || line.From.Object == null) { Dead.Add(kv.Key); continue; }
                    name = line.From.PlayerName.ToString();
                }
                catch { Dead.Add(kv.Key); continue; }
                if (name == line.Shown) continue;
                try
                {
                    var label = FText.GetValue(kv.Key);
                    if (label == null) { Dead.Add(kv.Key); continue; }
                    if (_text == null) _text = label.GetType().GetProperty("text");
                    if (_text == null) return;
                    _text.SetValue(label, line.Head + name + ":</color>" + line.Rest, null);
                    line.Shown = name;
                }
                catch { Dead.Add(kv.Key); }
            }
            foreach (var d in Dead) Lines.Remove(d);
        }
    }
}
