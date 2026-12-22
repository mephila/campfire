using Cozy;
using MelonLoader;

[assembly: MelonInfo(typeof(CozyMenu.Mod), "cozymenu", "2.0.0", "mephila")]
[assembly: MelonGame("Kitbash Games", "Cozy Campfire Club")]

namespace CozyMenu
{
    public class Mod : MelonMod
    {
        Menu _menu;

        public override void OnInitializeMelon()
        {
            _menu = new Menu(new SettingsFile("cozymenu"), new Log(LoggerInstance), HarmonyInstance);
            MelonCoroutines.Start(_menu.AfterUpdates());
        }

        public override void OnUpdate() { _menu?.Update(); }
        public override void OnGUI() { _menu?.Gui(); }
        public override void OnApplicationQuit() { _menu?.Quit(); }
    }
}
