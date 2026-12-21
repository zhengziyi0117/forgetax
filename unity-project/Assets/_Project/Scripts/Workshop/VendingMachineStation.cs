using UnityEngine;
using UnityEngine.UI;
using ForgeTax.Core;

namespace ForgeTax.Workshop
{
    /// <summary>
    /// Controls the industrial Relic Vending Machine: physical sword insertion slot,
    /// digital 00 sword-coin counter, 3 relic display bays, and gold reroll readout.
    /// </summary>
    public sealed class VendingMachineStation : MonoBehaviour
    {
        public Text swordCoinCounterText;
        public Text rerollPriceText;
        public Text[] bayTitleTexts;
        public Text[] bayDescTexts;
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

            for (int i = 0; i < 3; i++)
            {
                if (bayTitleTexts == null || i >= bayTitleTexts.Length || bayTitleTexts[i] == null) continue;
                if (i >= engine.State.ShopRelics.Count)
                {
                    bayTitleTexts[i].text = "空货架";
                    if (bayDescTexts != null && i < bayDescTexts.Length && bayDescTexts[i] != null) bayDescTexts[i].text = "";
                    continue;
                }

                var slot = engine.State.ShopRelics[i];
                var def = ForgeData.GetRelic(slot.RelicId);
                if (def == null) continue;

                if (slot.Bought)
                {
                    bayTitleTexts[i].text = $"[{i + 1}] {def.Name} (已售罄)";
                }
                else
                {
                    bayTitleTexts[i].text = $"[{i + 1}] {def.Name}  ·  {def.CostSwords} 剑币";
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
            }

            if (ghostCornerStatusText != null)
            {
                ghostCornerStatusText.text = engine.State.GhostMerchant.Active
                    ? "幽灵商人已到访！\n（仅收金币 · 悔恨发条/龙鳞/星屑）"
                    : $"幽灵商人下次到访：第 {((engine.State.Day / 3) + 1) * 3} 天";
            }
        }
    }
}
