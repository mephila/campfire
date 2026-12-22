global using Il2Cpp;
using MelonLoader;

namespace Cozy
{
    class Log
    {
        readonly MelonLogger.Instance _log;

        public Log(MelonLogger.Instance log) { _log = log; }

        public void Msg(string text) { _log.Msg(text); }
        public void Warning(string text) { _log.Warning(text); }
        public void Error(object error) { _log.Error(error); }
    }

    class Setting<T>
    {
        readonly MelonPreferences_Entry<T> _entry;

        public Setting(MelonPreferences_Entry<T> entry) { _entry = entry; }

        public T Value
        {
            get { return _entry.Value; }
            set { _entry.Value = value; }
        }
    }

    class SettingsFile
    {
        readonly MelonPreferences_Category _cat;

        public SettingsFile(string name) { _cat = MelonPreferences.CreateCategory(name); }

        public Setting<T> Add<T>(string key, T value, string name, string about)
        {
            return new Setting<T>(_cat.CreateEntry(key, value, name, about));
        }

        public void Save() { _cat.SaveToFile(false); }
    }
}
