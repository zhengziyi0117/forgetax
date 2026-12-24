using UnityEngine;
using UnityEngine.UI;
using ForgeTax.Core;
using ForgeTax.UI;

namespace ForgeTax.Workshop
{
    /// <summary>
    /// Controls the 3D World-Space Paper Calendar mounted on the workshop wall:
    /// 7-column x 5-row grid for Days 1-30 (Row 1: 1..7, Row 2: 8..14, Row 3: 15..21,
    /// Row 4: 22..28, Row 5: 29..30), START marker above Day 1, red X overlays on past days,
    /// current-day circle indicator, and crisp blue balance/scale icons on every tribute day (3, 6, ..., 30).
    /// </summary>
    public sealed class DiegeticCalendarBoard : MonoBehaviour
    {
        public const int CalendarColumns = 7;
        public const int CalendarRows = 5;
        public const int TotalCalendarDays = 30;

        [Header("Calendar Header & Start Tag")]
        public Text titleText;
        public Text startLabelText;

        [Header("30-Day 7x5 Grid Cells (Days 1..30)")]
        public Image[] dayCellBackgrounds;
        public Text[] dayCellTexts;
        public Text[] pastDayCrossTexts;
        public Image[] currentDayCircleImages;
        public Text[] tributeScaleTexts;

        private int _lastRenderedDay = -1;

        public static string FormatCellLabel(int dayNum, int currentDay)
        {
            if (dayNum < 1 || dayNum > TotalCalendarDays) return string.Empty;
            bool isTributeDay = (dayNum % 3 == 0);
            bool isStartDay = (dayNum == 1);

            string topTag = isStartDay ? "<size=10><color=#b91c1c>起点</color></size>\n" : string.Empty;
            string numStr = dayNum == currentDay
                ? $"<color=#b91c1c><b>({dayNum})</b></color>"
                : $"<color=#2a2218><b>{dayNum}</b></color>";
            string mark = string.Empty;
            if (dayNum < currentDay)
            {
                mark = isTributeDay
                    ? "\n<color=#dc2626>×</color> <color=#1d4ed8>商</color>"
                    : "\n<color=#dc2626>×</color>";
            }
            else if (isTributeDay)
            {
                mark = "\n<color=#1d4ed8>商</color>";
            }

            return topTag + numStr + mark;
        }

        private void Awake()
        {
            ForgeFontProvider.ApplyFontToHierarchy(gameObject, true);
        }

        public void Refresh(ForgeEngine engine)
        {
            if (engine == null) return;
            int currentDay = engine.State.Day;
            if (currentDay == _lastRenderedDay) return;
            _lastRenderedDay = currentDay;

            if (titleText != null)
            {
                long target = ForgeData.GetTributeTarget(currentDay);
                titleText.text = $"第 {currentDay} 天 · 目标 {ForgeData.FormatGold(target)} G";
            }

            if (startLabelText != null)
            {
                startLabelText.text = "起点";
            }

            bool hasDedicatedOverlays = pastDayCrossTexts != null && pastDayCrossTexts.Length >= TotalCalendarDays;
            int count = dayCellTexts != null ? dayCellTexts.Length : 0;
            for (int i = 0; i < count; i++)
            {
                int dayNum = i + 1;
                bool inMonth = dayNum <= TotalCalendarDays;
                bool isTributeDay = inMonth && (dayNum % 3 == 0);
                bool isPast = inMonth && dayNum < currentDay;
                bool isCurrent = inMonth && dayNum == currentDay;

                if (dayCellTexts[i] != null)
                {
                    if (hasDedicatedOverlays)
                    {
                        dayCellTexts[i].text = inMonth ? dayNum.ToString() : string.Empty;
                        dayCellTexts[i].color = isCurrent
                            ? new Color(0.72f, 0.11f, 0.11f, 1f)
                            : new Color(0.16f, 0.13f, 0.09f, 1f);
                    }
                    else
                    {
                        dayCellTexts[i].text = FormatCellLabel(dayNum, currentDay);
                    }
                }

                if (pastDayCrossTexts != null && i < pastDayCrossTexts.Length && pastDayCrossTexts[i] != null)
                {
                    pastDayCrossTexts[i].gameObject.SetActive(isPast);
                }

                if (currentDayCircleImages != null && i < currentDayCircleImages.Length && currentDayCircleImages[i] != null)
                {
                    currentDayCircleImages[i].gameObject.SetActive(isCurrent);
                }

                if (tributeScaleTexts != null && i < tributeScaleTexts.Length && tributeScaleTexts[i] != null)
                {
                    tributeScaleTexts[i].text = "商";
                    tributeScaleTexts[i].gameObject.SetActive(isTributeDay);
                }

                if (dayCellBackgrounds != null && i < dayCellBackgrounds.Length && dayCellBackgrounds[i] != null)
                {
                    if (!inMonth)
                    {
                        dayCellBackgrounds[i].color = new Color(0.86f, 0.81f, 0.72f, 0.0f);
                    }
                    else if (isCurrent)
                    {
                        dayCellBackgrounds[i].color = new Color(0.95f, 0.80f, 0.48f, 0.96f);
                    }
                    else if (isPast)
                    {
                        dayCellBackgrounds[i].color = new Color(0.80f, 0.74f, 0.64f, 0.90f);
                    }
                    else if (isTributeDay)
                    {
                        dayCellBackgrounds[i].color = new Color(0.83f, 0.87f, 0.93f, 0.94f);
                    }
                    else
                    {
                        dayCellBackgrounds[i].color = new Color(0.90f, 0.85f, 0.76f, 0.95f);
                    }
                }
            }
        }
    }
}
