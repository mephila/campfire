using System.Collections.Generic;
using Il2Cpp;
using MelonLoader;
using UnityEngine;

namespace CozyMenu
{
    class Size
    {
        const float Min = 0.2f;
        const float Max = 15f;
        static readonly float[] Presets = { 0.25f, 0.5f, 1f, 2f, 5f, 10f };
        static readonly string[] PresetLabels = { "0.25x", "0.5x", "1x", "2x", "5x", "10x" };

        readonly MelonPreferences_Entry<bool> _on;
        readonly MelonPreferences_Entry<float> _size;
        readonly MelonPreferences_Entry<float> _anim;

        PlayerCharacterStatusEffects _sized;
        readonly Dictionary<System.IntPtr, float> _wrote = new Dictionary<System.IntPtr, float>();

        public Size(MelonPreferences_Category cat)
        {
            _on = cat.CreateEntry("custom_size", false, "custom size", "uses the size below");
            _size = cat.CreateEntry("size", 3f, "size", "player size");
            _anim = cat.CreateEntry("keep_animation_speed", 1f, "keep animation speed", "scales walk animations with size");
        }

        public void Draw(Panel p)
        {
            _on.Value = p.Toggle("custom size", _on.Value);
            _size.Value = Round(p.Slider("size", Mathf.Clamp(_size.Value, Min, Max), Min, Max, v => v.ToString("0.0#") + "x", true));
            int active = -1;
            for (int i = 0; i < Presets.Length; i++)
                if (_on.Value && Mathf.Abs(_size.Value - Presets[i]) < 0.001f) active = i;
            int picked = p.Buttons(PresetLabels, active);
            if (picked >= 0) { _size.Value = Presets[picked]; _on.Value = true; }
            _anim.Value = p.Slider("keep animation speed", Mathf.Clamp01(_anim.Value), 0f, 1f, v => (v * 100f).ToString("0") + "%");
        }

        static float Round(float v)
        {
            return v < 1f ? Mathf.Round(v * 100f) / 100f : Mathf.Round(v * 20f) / 20f;
        }

        public void Update()
        {
            var mine = PlayerTracker.MyPlayer;
            var me = mine != null ? mine.SpawnedCharacter : null;
            var fx = me != null ? me.StatusEffects : null;
            if (_on.Value && fx != null)
            {
                if (_sized == null || _sized.Pointer != fx.Pointer) { Unsize(); _sized = fx; }
                float want = Mathf.Clamp(_size.Value, Min, Max);
                if (fx.CharacterSizeMult != want) fx.CharacterSizeMult = want;
            }
            else Unsize();
        }

        public void Unsize()
        {
            var fx = _sized;
            _sized = null;
            if (fx == null) return;
            try { fx.RecalculateStatusEffects(); } catch { }
        }

        public void AfterUpdates()
        {
            float fix = Mathf.Clamp01(_anim.Value);
            if (fix <= 0.001f) return;
            if (_wrote.Count > 64) _wrote.Clear();
            int hash = AnimationHashManager.MoveAnimSpeedMult;
            var players = PlayerTracker.Players;
            if (players == null) return;
            for (int i = 0; i < players.Count; i++)
            {
                var p = players[i];
                if (p == null) continue;
                var c = p.SpawnedCharacter;
                if (c == null || c.Animation == null) continue;
                float s = c.CurrentModelScale;
                if (s <= 0.01f || Mathf.Abs(s - 1f) < 0.01f) continue;
                var a = c.Animation.mAnimator;
                if (a == null || !a.isActiveAndEnabled) continue;
                float v = a.GetFloat(hash);
                float last;
                if (_wrote.TryGetValue(a.Pointer, out last) && Mathf.Approximately(last, v)) continue;
                float nv = v * Mathf.Pow(s, fix);
                a.SetFloat(hash, nv);
                _wrote[a.Pointer] = nv;
            }
        }
    }
}
