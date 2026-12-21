using UnityEngine;
using UnityEngine.UI;
using ForgeTax.Core;

namespace ForgeTax.Workshop
{
    /// <summary>
    /// Controls the 3D World-Space Paper Calendar mounted on the workshop wall:
    /// 7-column x 5-row grid for Days 1-30 (Row 1: 1..7, Row 2: 8..14, Row 3: 15..21,
    /// Row 4: 22..28, Row 5: 29..30), START marker on Day 1, red X marks on past days,
    /// and crisp blue balance/scale icons on every tribute day (3, 6, 9, ..., 30).
    /// </summary>
    public sealed class DiegeticCalendarBoard : MonoBehaviour
    {
        public const int CalendarColumns = 7;
        public const int CalendarRows = 5;
        public const int TotalCalendarDays = 30;

        public Text titleText;
        public Image[] dayCellBackgrounds;
        public Text[] dayCellTexts;

        public static string FormatCellLabel(int dayNum, int currentDay)
        {
            if (dayNum < 1 || dayNum > TotalCalendarDays) return string.Empty;
            bool isTributeDay = (dayNum % 3 == 0);
            bool isStartDay = (dayNum == 1);

            string topTag = isStartDay ? "<size=10><color=#b91c1c>START</color></size>\n" : string.Empty;
            string numStr = dayNum == currentDay
                ? $"<color=#b91c1c><b>({dayNum})</b></color>"
                : $"<color=#2a2218><b>{dayNum}</b></color>";
            string mark = string.Empty;
            if (dayNum < currentDay)
            {
                mark = isTributeDay
                    ? "\n<color=#dc2626>✕</color> <color=#1d4ed8>⚖</color>"
                    : "\n<color=#dc2626>✕</color>";
            }
            else if (isTributeDay)
            {
                mark = "\n<color=#1d4ed8>⚖</color>";
            }

            return topTag + numStr + mark;
        }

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
                bool inMonth = dayNum <= TotalCalendarDays;
                bool isTributeDay = inMonth && (dayNum % 3 == 0);

                if (dayCellTexts[i] != null)
                {
                    dayCellTexts[i].text = FormatCellLabel(dayNum, currentDay);
                }

                if (dayCellBackgrounds != null && i < dayCellBackgrounds.Length && dayCellBackgrounds[i] != null)
                {
                    if (!inMonth)
                    {
                        dayCellBackgrounds[i].color = new Color(0.86f, 0.81f, 0.72f, 0.0f);
                    }
                    else if (dayNum == currentDay)
                    {
                        dayCellBackgrounds[i].color = new Color(0.95f, 0.78f, 0.42f, 0.96f);
                    }
                    else if (dayNum < currentDay)
                    {
                        dayCellBackgrounds[i].color = new Color(0.80f, 0.74f, 0.64f, 0.90f);
                    }
                    else if (isTributeDay)
                    {
                        dayCellBackgrounds[i].color = new Color(0.82f, 0.86f, 0.92f, 0.92f);
                    }
                    else
                    {
                        dayCellBackgrounds[i].color = new Color(0.89f, 0.84f, 0.75f, 0.94f);
                    }
                }
            }
        }
    }
}
