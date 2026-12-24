using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using ForgeTax.Core;
using ForgeTax.Workshop;

namespace ForgeTax.UI
{
    /// <summary>
    /// Centralized Simplified Chinese UI copy for ForgeTax workshop surfaces.
    /// Also applies one-shot runtime overrides to serialized scene Text labels so
    /// WorkshopMain.unity stays untouched.
    /// </summary>
    public static class ForgeUiText
    {
        // ---- Station / place names ----
        public const string Altar = "贡台";
        public const string AltarSouth = "南墙贡台";
        public const string Bell = "纳贡金钟";
        public const string BellAction = "敲钟";
        public const string Shop = "遗物售卖机";
        public const string WestSwordRack = "西墙剑架";
        public const string WestRelicShelf = "西墙遗物架";
        public const string GhostMerchant = "幽灵商人";
        public const string Anvil = "铁砧";
        public const string Furnace = "熔炉";

        // ---- Location labels (overlay) ----
        public const string LocWestSwordRack = "西墙剑架";
        public const string LocAnvil = "铁砧";
        public const string LocAltar = "贡台";
        public const string LocFloor = "地上";
        public const string LocInHand = "手中";

        // ---- Generic ----
        public const string SwordFallbackName = "剑";
        public const string GoldUnit = "G";
        public const string SwordCoin = "剑币";
        public const string AudioMenu = "音乐与音效";
        public const string Frenzy = "入神";
        public const string FrenzyForge = "入神·连续锻造！";
        public const string CalendarTributeMark = "贡";
        public const string ViewGoods = "查看商品";

        // ---- Track B title / codex / HUD ----
        public const string GameTitle = "铁匠造剑铺";
        public const string GameSubtitle = "锻造神兵 · 纳贡巨龙";
        public const string ContinueGame = "继续游戏";
        public const string NewGame = "开始新局";
        public const string NewGameConfirm = "开始新局将重置当前进度，剑图鉴会完整保留，是否继续？";
        public const string SwordCodex = "剑图鉴";
        public const string CodexTitle = "打造剑图鉴";
        public const string RelicCodex = "遗物图鉴";
        public const string RelicCodexTitle = "遗物与商货图鉴";
        public const string Settings = "工坊设置";
        public const string SettingsTitle = "工坊设置";
        public const string CodexBack = "返回";
        public const string CodexDragHint = "拖动旋转 3D 模型";
        public const string PickUpFloorSword = "捡起剑";
        public const string ReturnToMainMenu = "返回主界面";
        public const string OpenRelics = "遗物";

        // ---- v25 Track B relic / vending / ghost ----
        public const string RelicSlotsLabel = "遗物槽";
        public const string RelicSlotsFullHint = "购入需替换";
        public const string EquippedRelicsTitle = "已装备遗物";
        public const string ViewRelicDrawer = "查看遗物栏";
        public const string BrowseAllShelves = "查看全部货架";
        public const string OpenVendingQuickInsert = "打开售卖机（可快捷投剑）";
        public const string InsertHeldSwordCoin = "投手中剑换币（+1币）";
        public const string InsertSpareSword = "投入剑";
        public const string SoldOut = "已售罄";
        public const string ReplaceSelectTitle = "选择替换旧遗物";
        public const string WillBeReplaced = "将被替换";
        public const string ConfirmReplace = "确认替换";
        public const string Cancel = "取消";
        public const string FreeRerollVoucher = "免费刷新";
        public const string AdFreeReroll = "广告免费刷新";
        public const string GoldReroll = "金币刷新";
        public const string GhostShopTitle = "幽灵商人";
        public const string GhostShopSubtitle = "仅收金币";
        public const string UnderworldDiscount = "冥界常客牌折扣";
        public const string StockLeft = "余";
        public const string Close = "关闭";
        public const string EmptySlot = "空槽";
        public const string ConfirmHighLevelInsert = "确认投入高强化剑";

        // ---- Outcomes ----
        public const string OutcomeDestroy = "破坏";
        public const string OutcomeDamage = "损伤";
        public const string OutcomeMaintain = "维持";
        public const string OutcomeSuccess = "成功";
        public const string OutcomeGreat = "大成功";
        public const string GreatSuccessLabel = "大成功 ×2.5";
        public const string DropToFloor = "丢到地上";

        public static string FormatSwordCoins(int coins)
        {
            return coins.ToString("00");
        }

        public static string FormatRelicSlots(int used, int max, bool fullNeedsReplace)
        {
            if (fullNeedsReplace)
                return $"{RelicSlotsLabel} {used} / {max}（{RelicSlotsFullHint}）";
            return $"{RelicSlotsLabel} {used} / {max}";
        }

        public static string FormatBuyAffordable(int cost)
        {
            return $"兑换（{cost} {SwordCoin}）";
        }

        public static string FormatBuyReplace(int cost)
        {
            return $"替换兑换（{cost} {SwordCoin}）";
        }

        public static string FormatBuyShort(int shortfall)
        {
            return $"差 {shortfall} {SwordCoin}";
        }

        public static string FormatRedeemNamed(string relicName, int cost)
        {
            return $"兑换 {relicName}（{cost}币）";
        }

        public static string FormatInsertSpare(int spareCount, int lowestLevel)
        {
            return $"{InsertSpareSword} +1币（余 {spareCount} 把，最低 +{lowestLevel}）";
        }

        public static string FormatGoldReroll(int cost)
        {
            return $"{GoldReroll}（{cost} G）";
        }

        public static string FormatRefreshContext(int cost, bool freeVoucher)
        {
            return freeVoucher ? FreeRerollVoucher : $"刷新（{cost} G）";
        }

        public static string FormatConfirmDiscard(string oldRelicName)
        {
            return $"{ConfirmReplace}（丢弃 {oldRelicName}）";
        }

        public static string FormatVendingHover(string name, string rarity, string effect, int cost, int have, bool bought)
        {
            if (bought) return $"{name} · {SoldOut}";
            string price = $"{cost} {SwordCoin}（持有 {have}）";
            if (have < cost)
                price += $"，还差 {cost - have} {SwordCoin}";
            return $"{name} · {rarity} · {effect} · {price}";
        }

        public static string FormatEquippedHover(string name, string rarity, string effect, int slotIndex, int maxSlots)
        {
            return $"{name} · {rarity} · {effect} · 槽位 #{slotIndex + 1}/{maxSlots}";
        }

        public static string FormatGhostOffer(long listPrice, long payPrice, int stock, bool discounted)
        {
            string price = discounted && payPrice != listPrice
                ? $"{ForgeData.FormatGold(listPrice)}折{ForgeData.FormatGold(payPrice)} G"
                : $"{ForgeData.FormatGold(payPrice)} G";
            return $"{price} · {StockLeft} {stock}";
        }

        private static bool _sceneOverridesApplied;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            _sceneOverridesApplied = false;
        }

        public static string FormatGoldWithUnit(long value)
        {
            return FormatGoldCompact(value) + " " + GoldUnit;
        }

        /// <summary>
        /// Compact gold for top-bar / menu: keeps 6-digit commas, uses 万 / 亿 past 1,000,000.
        /// </summary>
        public static string FormatGoldCompact(long value)
        {
            if (value >= 100_000_000L)
                return (value / 100_000_000.0).ToString("0.##") + "亿";
            if (value >= 1_000_000L)
                return (value / 10_000.0).ToString("0.#") + "万";
            return value.ToString("N0");
        }

        public static string FormatSecondsLeft(float seconds)
        {
            int n = Mathf.Max(0, Mathf.CeilToInt(seconds));
            return $"剩余 {n} 秒";
        }

        /// <summary>
        /// One-shot pass that rewrites known static scene labels by object name / exact text,
        /// without modifying WorkshopMain.unity on disk.
        /// </summary>
        public static void ApplySceneStaticTextOverrides()
        {
            if (_sceneOverridesApplied) return;
            _sceneOverridesApplied = true;

            var byName = new Dictionary<string, string>
            {
                // Calendar tribute legend cells
                { "TributeScale", CalendarTributeMark },
            };

            var byExactText = new Dictionary<string, string>
            {
                { "龙鳞护符 (免碎保级)", "裂开的龙鳞（免碎保级）" },
                { "悔恨发条 (回溯)", "悔恨的发条（回溯）" },
                { "幽灵商摊（仅收金币）", "幽灵商人（仅收金币）" },
                { "关闭商摊", "关闭" },
                { "音效 / BGM：开", AudioMenu + "：开" },
                { "音效 / BGM：关", AudioMenu + "：关" },
                { "遗物售卖机（仅收实体剑 · 不收金币）", "遗物售卖机（仅收剑 · 不收金币）" },
                { "遗物售货机（仅收实体剑 · 不收金币）", "遗物售卖机（仅收剑 · 不收金币）" },
                { "剑胚碎裂挽回", "剑碎裂挽回" },
                { "第 1 天免费初始遗物台（点击 3D 底座拿取）", "第 1 天 · 西墙遗物架（点击底座拿取）" },
                { "第 1 天 · 遗物展示架（选 1 件）", "第 1 天 · 西墙遗物架（选 1 件）" },
                { "粗铁剑胚", "粗铁剑" },
                { "+192 G  ·  2.5x", "+192 G  ·  " + GreatSuccessLabel },
                { "拿起铁剑", "拿起剑" },
            };

            // Parent-scoped ModalTitle rewrites (multiple ModalTitle objects exist).
            var modalTitleByParent = new Dictionary<string, string>
            {
                { "ShatterRescueModal", "剑碎裂挽回" },
                { "GhostMerchantModal", "幽灵商人（仅收金币）" },
            };

            Text[] texts = Object.FindObjectsOfType<Text>(true);
            if (texts == null) return;

            for (int i = 0; i < texts.Length; i++)
            {
                Text t = texts[i];
                if (t == null) continue;
                string objName = t.gameObject.name;
                string current = t.text ?? string.Empty;

                if (byName.TryGetValue(objName, out string named) && current != named)
                {
                    t.text = named;
                    continue;
                }

                if (objName == "ModalTitle" && t.transform.parent != null)
                {
                    string parentName = t.transform.parent.name;
                    if (modalTitleByParent.TryGetValue(parentName, out string modalTitle))
                    {
                        t.text = modalTitle;
                        continue;
                    }
                }

                // Button Label under known parents
                if (objName == "Label" && t.transform.parent != null)
                {
                    string parent = t.transform.parent.name;
                    if (parent == "RescueScaleBtn")
                    {
                        t.text = "裂开的龙鳞（免碎保级）";
                        continue;
                    }
                    if (parent == "RescueClockBtn")
                    {
                        t.text = "悔恨的发条（回溯）";
                        continue;
                    }
                    if (parent == "MenuAudioToggleBtn")
                    {
                        bool muted = MinimalHudController.AudioMuted;
                        t.text = muted ? AudioMenu + "：关" : AudioMenu + "：开";
                        continue;
                    }
                    if (parent == "CloseGhostBtn")
                    {
                        t.text = "关闭";
                        continue;
                    }
                    if (parent == "SecondaryActionBtn" && current.Contains("铁剑"))
                    {
                        t.text = current.Replace("铁剑", "剑");
                        continue;
                    }
                }

                if (objName == "Header" && current.Contains("售货机"))
                {
                    t.text = "遗物售卖机（仅收剑 · 不收金币）";
                    continue;
                }

                if (byExactText.TryGetValue(current, out string replaced))
                {
                    t.text = replaced;
                }
            }

            // Also fix interactable displayName/actionHint baked into the scene.
            WorkshopInteractable[] interactables = Object.FindObjectsOfType<WorkshopInteractable>(true);
            if (interactables == null) return;
            for (int i = 0; i < interactables.Length; i++)
            {
                WorkshopInteractable wi = interactables[i];
                if (wi == null) continue;
                wi.displayName = PolishInteractableName(wi.displayName);
                wi.actionHint = PolishInteractableHint(wi.actionHint);
            }
        }

        private static string PolishInteractableName(string name)
        {
            if (string.IsNullOrEmpty(name)) return name;
            return name
                .Replace("巨龙祭坛", Altar)
                .Replace("龙祭坛", Altar)
                .Replace("纳贡铜钟", Bell)
                .Replace("幽灵商摊", GhostMerchant)
                .Replace("铁砧剑胚", Anvil)
                .Replace("工坊剑架", WestSwordRack)
                .Replace("西南剑架", WestSwordRack)
                .Replace("剑架铁剑", "剑架剑")
                .Replace("初始遗物台", WestRelicShelf);
        }

        private static string PolishInteractableHint(string hint)
        {
            if (string.IsNullOrEmpty(hint)) return hint;
            return hint
                .Replace("点击预热当前剑胚", "点击预热当前剑")
                .Replace("点击放上或取回纳贡剑", "点击放上或取回纳贡剑")
                .Replace("点击敲钟向巨龙交税", "点击敲钟向巨龙纳贡")
                .Replace("点击查看幽灵商摊", "点击查看幽灵商人")
                .Replace("拿起或放回铁剑", "拿起或放回剑")
                .Replace("拿起铁剑", "拿起剑")
                .Replace("实体剑", "剑");
        }
    }
}
