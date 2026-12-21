using System;
using System.Collections.Generic;
using HarmonyLib;
using Il2Cpp;
using MelonLoader;
using UnityEngine;

namespace CozyMenu
{
    class LiveChat
    {
        const float Every = 0.1f;
        const string Close = "</noparse>:</color>";

        class Line
        {
            public ChatPopupEntry Entry;
            public PlayerObject From;
            public string First;
            public string Shown;
        }

        static readonly Dictionary<IntPtr, Line> Lines = new Dictionary<IntPtr, Line>();
        static readonly List<IntPtr> Dead = new List<IntPtr>();
        float _next;

        public LiveChat(HarmonyLib.Harmony harmony, MelonLogger.Instance log)
        {
            var display = AccessTools.Method(typeof(ChatManager), "DisplayMessage");
            if (display == null)
            {
                log.Warning("no ChatManager.DisplayMessage");
                return;
            }
            harmony.Patch(display, postfix: new HarmonyMethod(typeof(LiveChat), nameof(AfterDisplay)));
        }

        static void AfterDisplay(ChatManager.ChatSender sender, ChatPopupEntry __result)
        {
            try
            {
                if (sender == null || __result == null || sender.Player == null) return;
                string name = sender.Player.DisplayName;
                Lines[__result.Pointer] = new Line { Entry = __result, From = sender.Player, First = name, Shown = name };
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
                var line = kv.Value;
                try
                {
                    if (line.Entry == null || line.From == null || line.From.Object == null) { Dead.Add(kv.Key); continue; }
                    var label = line.Entry.chatText;
                    if (label == null) { Dead.Add(kv.Key); continue; }
                    string name = line.From.DisplayName;
                    string text = label.text ?? "";
                    string at = Find(text, line.Shown) ?? Find(text, line.First);
                    if (at == null) continue;
                    if (at == name) { line.Shown = name; continue; }
                    int i = text.IndexOf("<noparse>" + at + Close, StringComparison.Ordinal);
                    label.text = text.Substring(0, i) + "<noparse>" + name + Close + text.Substring(i + 9 + at.Length + Close.Length);
                    line.Shown = name;
                }
                catch { Dead.Add(kv.Key); }
            }
            foreach (var d in Dead) Lines.Remove(d);
        }

        static string Find(string text, string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            return text.IndexOf("<noparse>" + name + Close, StringComparison.Ordinal) >= 0 ? name : null;
        }
    }
}
