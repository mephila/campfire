using System;
using BepInEx;
using BepInEx.Unity.IL2CPP;
using BepInEx.Unity.IL2CPP.Utils;
using Cozy;
using UnityEngine;

namespace CozyMenu
{
    [BepInPlugin("mephila.cozymenu", "cozymenu", "2.0.0")]
    public class Mod : BasePlugin
    {
        internal static Menu Menu;

        public override void Load()
        {
            var settings = new SettingsFile(Config, "cozymenu");
            Menu = new Menu(settings, new Log(Log), new HarmonyLib.Harmony("mephila.cozymenu"));
            settings.Save();
            var runner = AddComponent<CozyMenuRunner>();
            MonoBehaviourExtensions.StartCoroutine(runner, Menu.AfterUpdates());
        }
    }

    public class CozyMenuRunner : MonoBehaviour
    {
        public CozyMenuRunner(IntPtr p) : base(p) { }

        void Update() { Mod.Menu?.Update(); }
        void OnGUI() { Mod.Menu?.Gui(); }
        void OnApplicationQuit() { Mod.Menu?.Quit(); }
    }
}
