using UnityEngine;
using UnityEngine.UI;
using ForgeTax.Core;

namespace ForgeTax.Workshop
{
    /// <summary>
    /// Controls the 3D World-Space Paper Calendar mounted on the workshop wall:
    /// 24-day grid with red X marks for passed days, blue merchant scale marker every 3 days,
    /// and current day highlight.
    /// </summary>
    public sealed class DiegeticCalendarBoard : MonoBehaviour
    {
        public Text titleText;
        public Image[] dayCellBackgrounds;
        public Text[] dayCellTexts;

        public void Refresh(ForgeEngine engine)
        {
            if (engine == null) return;
            int currentDay = engine.State.Day;

            if (titleText != null)
            {
                long target = ForgeData.GetTributeTarget(currentDay);
                titleText.text = $"巨龙契约日历  ·  第 {currentDay} 天  (今日贡额 {ForgeData.FormatGold(target)} G)";
            }

            int count = dayCellTexts != null ? dayCellTexts.Length : 0;
            for (int i = 0; i < count; i++)
            {
                int dayNum = i + 1;
                bool isGhostDay = (dayNum % 3 == 0);
                bool isBossDay = (dayNum == ForgeData.ContractDays);

                if (dayCellTexts[i] != null)
                {
                    if (dayNum < currentDay)
                    {
                        dayCellTexts[i].text = $"{dayNum}\n<color=#dc2626>✕</color>";
                    }
                    else if (isBossDay)
                    {
                        dayCellTexts[i].text = $"{dayNum}\n<color=#facc15>龙</color>";
                    }
                    else if (isGhostDay)
                    {
                        dayCellTexts[i].text = $"{dayNum}\n<color=#38bdf8>商</color>";
                    }
                    else
                    {
                        dayCellTexts[i].text = dayNum.ToString();
                    }
                }

                if (dayCellBackgrounds != null && i < dayCellBackgrounds.Length && dayCellBackgrounds[i] != null)
                {
                    if (dayNum == currentDay)
                    {
                        dayCellBackgrounds[i].color = new Color(0.95f, 0.72f, 0.18f, 0.95f);
                    }
                    else if (dayNum < currentDay)
                    {
                        dayCellBackgrounds[i].color = new Color(0.68f, 0.62f, 0.54f, 0.85f);
                    }
                    else if (isGhostDay)
                    {
                        dayCellBackgrounds[i].color = new Color(0.76f, 0.84f, 0.92f, 0.90f);
                    }
                    else
                    {
                        dayCellBackgrounds[i].color = new Color(0.88f, 0.83f, 0.74f, 0.92f);
                    }
                }
            }
        }
    }
}
