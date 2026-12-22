using System;
using BepInEx;
using BepInEx.Unity.IL2CPP;
using Cozy;
using UnityEngine;

namespace CozyUnlock
{
    [BepInPlugin("mephila.cozyunlock", "cozyunlock", "2.0.0")]
    public class Mod : BasePlugin
    {
        internal static Unlock Unlock;

        public override void Load()
        {
            var settings = new SettingsFile(Config, "cozyunlock");
            Unlock = new Unlock(settings, new Log(Log), new HarmonyLib.Harmony("mephila.cozyunlock"));
            settings.Save();
            AddComponent<CozyUnlockRunner>();
        }
    }

    public class CozyUnlockRunner : MonoBehaviour
    {
        public CozyUnlockRunner(IntPtr p) : base(p) { }

        void Update() { Mod.Unlock?.Update(); }
    }
}
