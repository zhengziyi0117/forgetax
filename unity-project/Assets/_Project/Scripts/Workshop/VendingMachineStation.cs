using UnityEngine;
using UnityEngine.UI;
using ForgeTax.Core;

namespace ForgeTax.Workshop
{
    /// <summary>
    /// Controls the industrial Relic Vending Machine: physical sword insertion slot,
    /// digital 00 sword-coin counter, up to 7 relic display bays (top row slots 0..3,
    /// bottom row slots 4..6, including late-game extra shelves / credit shelf),
    /// gold reroll readout, and 3D shelf hit volumes that hide when a slot is not stocked.
    /// </summary>
    public sealed class VendingMachineStation : MonoBehaviour
    {
        public const int MaxShopSlots = 7;

        public Text swordCoinCounterText;
        public Text rerollPriceText;
        public Text[] bayTitleTexts;
        public Text[] bayDescTexts;
        public GameObject[] bayRoots;
        public GameObject[] shopSlotHitVolumes;
        public WorkshopInteractable[] shopSlotInteractables;
        public Text ghostCornerStatusText;

        /// <summary>1=Break, 2=Damage, 3=Hold, 4=Success, 5=Great; null when not rolled.</summary>
        private static string FateOutcomeName(int outcome)
        {
            switch (outcome)
            {
                case 1: return "破坏";
                case 2: return "损伤";
                case 3: return "维持";
                case 4: return "成功";
                case 5: return "大成功";
                default: return null;
            }
        }

        private static void SetActiveSafe(GameObject[] arr, int i, bool active)
        {
            if (arr != null && i < arr.Length && arr[i] != null && arr[i].activeSelf != active)
            {
                arr[i].SetActive(active);
            }
        }

        public void Refresh(ForgeEngine engine)
        {
            if (engine == null) return;

            if (swordCoinCounterText != null)
            {
                swordCoinCounterText.text = engine.State.VendingSwordCoins.ToString("00");
            }

            if (rerollPriceText != null)
            {
                rerollPriceText.text = $"金币刷新：{engine.GetRerollCost()} G";
            }

            int count = engine.State.ShopRelics != null ? engine.State.ShopRelics.Count : 0;
            int slots = Mathf.Max(
                bayTitleTexts != null ? bayTitleTexts.Length : 0,
                Mathf.Max(bayRoots != null ? bayRoots.Length : 0, shopSlotHitVolumes != null ? shopSlotHitVolumes.Length : 0));
            slots = Mathf.Min(slots, MaxShopSlots);

            for (int i = 0; i < slots; i++)
            {
                bool stocked = i < count;
                SetActiveSafe(bayRoots, i, stocked);
                SetActiveSafe(shopSlotHitVolumes, i, stocked);
                if (!stocked) continue;

                var slot = engine.State.ShopRelics[i];
                var def = ForgeData.GetRelic(slot.RelicId);
                if (def == null) continue;

                if (bayTitleTexts != null && i < bayTitleTexts.Length && bayTitleTexts[i] != null)
                {
                    bayTitleTexts[i].text = slot.Bought
                        ? $"[{i + 1}] {def.Name}\n(已售罄)"
                        : $"[{i + 1}] {def.Name}\n{def.CostSwords} 剑币";
                }

                if (bayDescTexts != null && i < bayDescTexts.Length && bayDescTexts[i] != null)
                {
                    // 削命之刃: the shop slot shows which result it will remove.
                    if (slot.RelicId == "fate_carving_knife" && !slot.Bought)
                    {
                        string shown = FateOutcomeName(slot.DisplayedFateOutcome);
                        bayDescTexts[i].text = shown != null ? $"{def.ShortDesc}\n展示结果：{shown}" : def.ShortDesc;
                    }
                    else
                    {
                        bayDescTexts[i].text = def.ShortDesc;
                    }
                }

                if (shopSlotInteractables != null && i < shopSlotInteractables.Length && shopSlotInteractables[i] != null)
                {
                    WorkshopInteractable wi = shopSlotInteractables[i];
                    wi.kind = InteractableKind.VendingSlot;
                    wi.slotIndex = i;
                    wi.displayName = def.Name;
                    wi.actionHint = slot.Bought
                        ? $"货架 {i + 1}：{def.Name}（已售罄）"
                        : $"点击购买货架 {i + 1}：{def.Name} · {def.CostSwords} 剑币";
                }
            }

            if (ghostCornerStatusText != null)
            {
                ghostCornerStatusText.text = engine.State.GhostMerchant.Active
                    ? "幽灵商人已到访！\n（仅收金币 · 悔恨的发条 / 裂开的龙鳞 / 冷却的星屑）"
                    : $"幽灵商人下次到访：第 {((engine.State.Day / 3) + 1) * 3} 天";
            }
        }
    }
}
