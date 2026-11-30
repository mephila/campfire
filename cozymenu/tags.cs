using System.Reflection;

namespace CozyMenu
{
    class LiveTags
    {
        static readonly FieldInfo FLabel = typeof(UI.PlayerHoverPopup).GetField("PlayerName", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        static PropertyInfo _text;
        static PropertyInfo _enabled;

        public void Update()
        {
            if (FLabel == null) return;
            var me = PlayerTracker.MyPlayer;
            foreach (var p in PlayerTracker.Players)
            {
                try
                {
                    if (p == null || ReferenceEquals(p, me)) continue;
                    var c = p.SpawnedCharacter;
                    if (c == null || c.HoverPopup == null) continue;
                    var label = FLabel.GetValue(c.HoverPopup);
                    if (label == null) continue;
                    if (_text == null) _text = label.GetType().GetProperty("text");
                    if (_enabled == null) _enabled = label.GetType().GetProperty("enabled");
                    if (_text == null || _enabled == null) return;
                    if (!(bool)_enabled.GetValue(label, null)) continue;
                    string want = p.PlayerName.ToString();
                    if ((string)_text.GetValue(label, null) != want) _text.SetValue(label, want, null);
                }
                catch { }
            }
        }
    }
}
