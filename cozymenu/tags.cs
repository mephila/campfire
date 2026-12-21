using Il2Cpp;

namespace CozyMenu
{
    class LiveTags
    {
        public void Update()
        {
            var players = PlayerTracker.Players;
            if (players == null) return;
            var me = PlayerTracker.MyPlayer;
            for (int i = 0; i < players.Count; i++)
            {
                try
                {
                    var p = players[i];
                    if (p == null || (me != null && p.Pointer == me.Pointer)) continue;
                    var c = p.SpawnedCharacter;
                    if (c == null || c.HoverPopup == null) continue;
                    var label = c.HoverPopup.PlayerName;
                    if (label == null || !label.enabled) continue;
                    string want = p.DisplayName;
                    if (label.text != want) label.text = want;
                }
                catch { }
            }
        }
    }
}
