using System.Collections.Generic;
using BepInEx.Configuration;
using BepInEx.Logging;

namespace Cozy
{
    class Log
    {
        readonly ManualLogSource _log;

        public Log(ManualLogSource log) { _log = log; }

        public void Msg(string text) { _log.LogInfo(text); }
        public void Warning(string text) { _log.LogWarning(text); }
        public void Error(object error) { _log.LogError(error); }
    }

    class Setting<T>
    {
        readonly ConfigEntry<T> _entry;

        public Setting(ConfigEntry<T> entry) { _entry = entry; }

        public T Value
        {
            get { return _entry.Value; }
            set { if (!EqualityComparer<T>.Default.Equals(_entry.Value, value)) _entry.Value = value; }
        }
    }

    class SettingsFile
    {
        readonly ConfigFile _file;
        readonly string _section;

        public SettingsFile(ConfigFile file, string name)
        {
            _file = file;
            _section = name;
            _file.SaveOnConfigSet = false;
        }

        public Setting<T> Add<T>(string key, T value, string name, string about)
        {
            return new Setting<T>(_file.Bind(_section, key, value, about));
        }

        public void Save() { _file.Save(); }
    }
}
