using Cozy;
using MelonLoader;

[assembly: MelonInfo(typeof(CozyUnlock.Mod), "cozyunlock", "2.0.0", "mephila")]
[assembly: MelonGame("Kitbash Games", "Cozy Campfire Club")]

namespace CozyUnlock
{
    public class Mod : MelonMod
    {
        Unlock _unlock;

        public override void OnInitializeMelon()
        {
            _unlock = new Unlock(new SettingsFile("cozyunlock"), new Log(LoggerInstance), HarmonyInstance);
        }

        public override void OnUpdate() { _unlock?.Update(); }
    }
}
