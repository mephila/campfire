using System;
using HarmonyLib;
using Il2Cpp;
using MelonLoader;
using UnityEngine;

[assembly: MelonInfo(typeof(CozyUnlock.Mod), "cozyunlock", "2.0.0", "mephila")]
[assembly: MelonGame("Kitbash Games", "Cozy Campfire Club")]

namespace CozyUnlock
{
    public class Mod : MelonMod
    {
        MelonPreferences_Entry<bool> _fullGame;
        MelonPreferences_Entry<bool> _levels;
        MelonPreferences_Entry<bool> _cosmetics;
        MelonPreferences_Entry<bool> _money;
        MelonPreferences_Entry<int> _amount;

        static Mod _self;
        float _next;
        int _opened, _unlocked, _owned;
        bool _moneyOk;

        public override void OnInitializeMelon()
        {
            _self = this;
            var cat = MelonPreferences.CreateCategory("cozyunlock");
            _fullGame = cat.CreateEntry("full_game_items", true, "full game items", "opens everything marked full game only: cosmetics, species, tools, furniture, attachments, recipes, ingredients and critters");
            _levels = cat.CreateEntry("skip_level_requirements", true, "skip level requirements", "unlocks items that normally need a higher level");
            _cosmetics = cat.CreateEntry("own_all_cosmetics", true, "own all cosmetics", "owns every cosmetic without buying it");
            _money = cat.CreateEntry("keep_money_topped_up", true, "keep money topped up", "tops money back up to the amount below");
            _amount = cat.CreateEntry("money_amount", 999999999, "money amount", "money to keep");
            try
            {
                var load = AccessTools.Method(typeof(CosmeticsHandler.SaveData), "Load");
                if (load == null) LoggerInstance.Warning("no CosmeticsHandler.SaveData.Load");
                else HarmonyInstance.Patch(load, prefix: new HarmonyMethod(typeof(Mod), nameof(BeforeCosmeticsLoad)));
            }
            catch (Exception e) { LoggerInstance.Error(e); }
            LoggerInstance.Msg("cozyunlock loaded");
        }

        static void BeforeCosmeticsLoad()
        {
            if (_self == null) return;
            _self.LoggerInstance.Msg("cosmetics save loading, unlocking first");
            try { _self.Apply(); }
            catch (Exception e) { _self.LoggerInstance.Error(e); }
        }

        public override void OnUpdate()
        {
            float now = Time.realtimeSinceStartup;
            if (now < _next) return;
            _next = now + 0.5f;
            try { Apply(); }
            catch (Exception e)
            {
                LoggerInstance.Error(e);
                _next = now + 10f;
            }
        }

        void Apply()
        {
            int opened = 0, unlocked = 0, owned = 0;
            bool full = _fullGame.Value, levels = _levels.Value;

            var cosmetics = BaseDataManager<CosmeticDatabase, CosmeticData>.Instance;
            if (cosmetics != null && cosmetics.DatabaseList != null)
                for (int i = 0; i < cosmetics.DatabaseList.Count; i++)
                {
                    var d = cosmetics.DatabaseList[i];
                    if (d == null) continue;
                    if (full && d.FullGameOnly) { d.FullGameOnly = false; opened++; }
                    if (levels && !d.IsUnlockFlagSet) { d.UnlockMe(); unlocked++; }
                    if (_cosmetics.Value && !d.IsOwned) { d.IsOwned = true; owned++; }
                }

            var tools = BaseDataManager<ToolDatabase, ToolData>.Instance;
            if (tools != null && tools.DatabaseList != null)
                for (int i = 0; i < tools.DatabaseList.Count; i++)
                {
                    var d = tools.DatabaseList[i];
                    if (d == null) continue;
                    if (full && d.FullGameOnly) { d.FullGameOnly = false; opened++; }
                    if (levels && !d.IsUnlockFlagSet) { d.UnlockMe(); unlocked++; }
                }

            var recipes = BaseDataManager<RecipeDatabase, RecipeData>.Instance;
            if (recipes != null && recipes.DatabaseList != null)
                for (int i = 0; i < recipes.DatabaseList.Count; i++)
                {
                    var d = recipes.DatabaseList[i];
                    if (d == null) continue;
                    if (full && d.FullGameOnly) { d.FullGameOnly = false; opened++; }
                    if (levels && !d.IsUnlockFlagSet) { d.UnlockMe(false); unlocked++; }
                }

            var furniture = BaseDataManager<FurnitureDatabase, FurnitureData>.Instance;
            if (furniture != null && furniture.DatabaseList != null)
                for (int i = 0; i < furniture.DatabaseList.Count; i++)
                {
                    var d = furniture.DatabaseList[i];
                    if (d == null) continue;
                    if (full && d.FullGameOnly) { d.FullGameOnly = false; opened++; }
                    if (levels && !d.IsUnlockFlagSet) { d.UnlockMe(); unlocked++; }
                }

            var attachments = BaseDataManager<FurnitureAttachmentDatabase, FurnitureAttachmentData>.Instance;
            if (attachments != null && attachments.DatabaseList != null)
                for (int i = 0; i < attachments.DatabaseList.Count; i++)
                {
                    var d = attachments.DatabaseList[i];
                    if (d == null) continue;
                    if (full && d.FullGameOnly) { d.FullGameOnly = false; opened++; }
                    if (levels && !d.IsUnlockFlagSet) { d.UnlockMe(); unlocked++; }
                }

            var ingredients = BaseDataManager<IngredientDatabase, IngredientData>.Instance;
            if (ingredients != null && ingredients.DatabaseList != null)
                for (int i = 0; i < ingredients.DatabaseList.Count; i++)
                {
                    var d = ingredients.DatabaseList[i];
                    if (d == null) continue;
                    if (full && d.FullGameOnly) { d.FullGameOnly = false; opened++; }
                    if (levels && !d.IsUnlockFlagSet) { d.UnlockMe(); unlocked++; }
                }

            var critters = BaseDataManager<CritterDatabase, CritterData>.Instance;
            if (full && critters != null && critters.DatabaseList != null)
                for (int i = 0; i < critters.DatabaseList.Count; i++)
                {
                    var d = critters.DatabaseList[i];
                    if (d != null && d.FullGameOnly) { d.FullGameOnly = false; opened++; }
                }

            if (opened > 0 || unlocked > 0 || owned > 0)
            {
                _opened += opened;
                _unlocked += unlocked;
                _owned += owned;
                LoggerInstance.Msg("opened " + opened + " full game items, unlocked " + unlocked + " level locked items, owned " + owned + " cosmetics (totals " + _opened + ", " + _unlocked + ", " + _owned + ")");
            }

            if (_money.Value) TopUp();
        }

        void TopUp()
        {
            if (!Singleton<PlayerInventory>.InstanceFound()) return;
            var inv = Singleton<PlayerInventory>.Instance;
            if (inv == null) return;
            int want = Mathf.Clamp(_amount.Value, 0, 999999999);
            int have = inv.Currency;
            if (have < want)
            {
                inv.AddCurrency(want - have);
                if (!_moneyOk) LoggerInstance.Msg("money topped up to " + inv.Currency);
                _moneyOk = true;
            }
        }
    }
}
