using UnityEngine;
using UnityEngine.UI;
using ForgeTax.Core;
using ForgeTax.UI;

namespace ForgeTax.Workshop
{
    /// <summary>
    /// Controls the 3D World-Space Paper Calendar mounted on the north workshop wall:
    /// 7-column x 4-row grid for the 24-day ForgeTax contract (Row 1: 1..7, Row 2: 8..14,
    /// Row 3: 15..21, Row 4: 22..24), START marker above Day 1, procedural texture red X
    /// overlays on past days, red circle indicator on the current day, blue balance-scale
    /// icons on merchant days (3, 6, ..., 21), and crimson dragon endgame mark on Day 24.
    /// Uses procedural Texture2D sprites rather than Unicode glyphs.
    /// </summary>
    public sealed class DiegeticCalendarBoard : MonoBehaviour
    {
        public const int CalendarColumns = 7;
        public const int CalendarRows = 4;
        public const int TotalCalendarDays = ForgeData.ContractDays; // 24

        [Header("Calendar Header & Start Tag")]
        public Text titleText;
        public Text startLabelText;

        [Header("24-Day 7x4 Grid Cells (Days 1..24)")]
        public Image[] dayCellBackgrounds;
        public Text[] dayCellTexts;
        public Image[] pastDayCrossImages;
        public Image[] currentDayCircleImages;
        public Image[] tributeIconImages;

        [Header("Legacy Text Overlay Slots (disabled when Image overlays exist)")]
        public Text[] pastDayCrossTexts;
        public Text[] tributeScaleTexts;

        private int _lastRenderedDay = -1;

        private static Sprite _redCrossSprite;
        private static Sprite _redCircleSprite;
        private static Sprite _tributeScaleSprite;
        private static Sprite _dragonMarkSprite;

        public static Sprite GetRedCrossSprite()
        {
            if (_redCrossSprite != null) return _redCrossSprite;
            const int S = 64;
            var tex = new Texture2D(S, S, TextureFormat.RGBA32, false)
            {
                name = "Cal_RedCross_Tex",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
            };
            var px = new Color32[S * S];
            for (int y = 0; y < S; y++)
            {
                for (int x = 0; x < S; x++)
                {
                    float u = (x + 0.5f) / S;
                    float v = (y + 0.5f) / S;
                    float d1 = DistToSegment(u, v, 0.16f, 0.16f, 0.84f, 0.84f);
                    float d2 = DistToSegment(u, v, 0.16f, 0.84f, 0.84f, 0.16f);
                    float d = Mathf.Min(d1, d2);
                    float alpha = Mathf.Clamp01((0.058f - d) / 0.022f);
                    px[y * S + x] = new Color32(198, 30, 26, (byte)Mathf.RoundToInt(alpha * 235f));
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            _redCrossSprite = Sprite.Create(tex, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), 64f);
            return _redCrossSprite;
        }

        public static Sprite GetRedCircleSprite()
        {
            if (_redCircleSprite != null) return _redCircleSprite;
            const int S = 64;
            var tex = new Texture2D(S, S, TextureFormat.RGBA32, false)
            {
                name = "Cal_RedCircle_Tex",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
            };
            var px = new Color32[S * S];
            for (int y = 0; y < S; y++)
            {
                for (int x = 0; x < S; x++)
                {
                    float dx = (x + 0.5f) / S - 0.5f;
                    float dy = (y + 0.5f) / S - 0.5f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float ringDist = Mathf.Abs(r - 0.41f);
                    float alpha = Mathf.Clamp01((0.044f - ringDist) / 0.018f);
                    px[y * S + x] = new Color32(196, 32, 26, (byte)Mathf.RoundToInt(alpha * 240f));
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            _redCircleSprite = Sprite.Create(tex, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), 64f);
            return _redCircleSprite;
        }

        public static Sprite GetTributeScaleSprite()
        {
            if (_tributeScaleSprite != null) return _tributeScaleSprite;
            const int S = 64;
            var tex = new Texture2D(S, S, TextureFormat.RGBA32, false)
            {
                name = "Cal_TributeScale_Tex",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
            };
            var px = new Color32[S * S];
            for (int y = 0; y < S; y++)
            {
                for (int x = 0; x < S; x++)
                {
                    float u = (x + 0.5f) / S;
                    float v = (y + 0.5f) / S;
                    // Balance scale: vertical pillar, base, horizontal beam, left & right pans
                    float d = 1f;
                    d = Mathf.Min(d, DistToSegment(u, v, 0.50f, 0.16f, 0.50f, 0.80f));
                    d = Mathf.Min(d, DistToSegment(u, v, 0.30f, 0.16f, 0.70f, 0.16f));
                    d = Mathf.Min(d, DistToSegment(u, v, 0.18f, 0.72f, 0.82f, 0.72f));
                    d = Mathf.Min(d, DistToSegment(u, v, 0.22f, 0.72f, 0.16f, 0.44f));
                    d = Mathf.Min(d, DistToSegment(u, v, 0.22f, 0.72f, 0.32f, 0.44f));
                    d = Mathf.Min(d, DistToSegment(u, v, 0.13f, 0.44f, 0.35f, 0.44f));
                    d = Mathf.Min(d, DistToSegment(u, v, 0.78f, 0.72f, 0.68f, 0.44f));
                    d = Mathf.Min(d, DistToSegment(u, v, 0.78f, 0.72f, 0.84f, 0.44f));
                    d = Mathf.Min(d, DistToSegment(u, v, 0.65f, 0.44f, 0.87f, 0.44f));
                    float alpha = Mathf.Clamp01((0.042f - d) / 0.018f);
                    px[y * S + x] = new Color32(28, 78, 210, (byte)Mathf.RoundToInt(alpha * 240f));
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            _tributeScaleSprite = Sprite.Create(tex, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), 64f);
            return _tributeScaleSprite;
        }

        public static Sprite GetDragonMarkSprite()
        {
            if (_dragonMarkSprite != null) return _dragonMarkSprite;
            const int S = 64;
            var tex = new Texture2D(S, S, TextureFormat.RGBA32, false)
            {
                name = "Cal_DragonMark_Tex",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
            };
            var px = new Color32[S * S];
            for (int y = 0; y < S; y++)
            {
                for (int x = 0; x < S; x++)
                {
                    float u = (x + 0.5f) / S;
                    float v = (y + 0.5f) / S;
                    // Bold crimson dragon-crest crown/horns emblem for Day 24 endgame
                    float d = 1f;
                    d = Mathf.Min(d, DistToSegment(u, v, 0.16f, 0.24f, 0.84f, 0.24f));
                    d = Mathf.Min(d, DistToSegment(u, v, 0.16f, 0.24f, 0.22f, 0.72f));
                    d = Mathf.Min(d, DistToSegment(u, v, 0.22f, 0.72f, 0.38f, 0.44f));
                    d = Mathf.Min(d, DistToSegment(u, v, 0.38f, 0.44f, 0.50f, 0.82f));
                    d = Mathf.Min(d, DistToSegment(u, v, 0.50f, 0.82f, 0.62f, 0.44f));
                    d = Mathf.Min(d, DistToSegment(u, v, 0.62f, 0.44f, 0.78f, 0.72f));
                    d = Mathf.Min(d, DistToSegment(u, v, 0.78f, 0.72f, 0.84f, 0.24f));
                    float alpha = Mathf.Clamp01((0.052f - d) / 0.020f);
                    px[y * S + x] = new Color32(184, 24, 24, (byte)Mathf.RoundToInt(alpha * 245f));
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            _dragonMarkSprite = Sprite.Create(tex, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), 64f);
            return _dragonMarkSprite;
        }

        private static float DistToSegment(float px, float py, float ax, float ay, float bx, float by)
        {
            float dx = bx - ax, dy = by - ay;
            float lenSq = dx * dx + dy * dy;
            float t = lenSq > 1e-6f ? Mathf.Clamp01(((px - ax) * dx + (py - ay) * dy) / lenSq) : 0f;
            float cx = ax + t * dx, cy = ay + t * dy;
            float ex = px - cx, ey = py - cy;
            return Mathf.Sqrt(ex * ex + ey * ey);
        }

        public static string FormatCellLabel(int dayNum, int currentDay)
        {
            if (dayNum < 1 || dayNum > TotalCalendarDays) return string.Empty;
            return dayNum.ToString();
        }

        private void Awake()
        {
            ForgeFontProvider.ApplyFontToHierarchy(gameObject, true);
        }

        public void ForceRefresh(ForgeEngine engine)
        {
            _lastRenderedDay = -1;
            Refresh(engine);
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
                titleText.text = currentDay <= TotalCalendarDays
                    ? $"第 {currentDay}/{TotalCalendarDays} 天 · 目标 {ForgeData.FormatGold(target)} G"
                    : $"第 {currentDay} 天（无尽）· 目标 {ForgeData.FormatGold(target)} G";
            }

            if (startLabelText != null)
            {
                startLabelText.text = "START";
            }

            Sprite crossSprite = GetRedCrossSprite();
            Sprite circleSprite = GetRedCircleSprite();
            Sprite scaleSprite = GetTributeScaleSprite();
            Sprite dragonSprite = GetDragonMarkSprite();

            int count = dayCellTexts != null ? dayCellTexts.Length : 0;
            bool hasImageCrosses = pastDayCrossImages != null && pastDayCrossImages.Length >= TotalCalendarDays;
            bool hasImageIcons = tributeIconImages != null && tributeIconImages.Length >= TotalCalendarDays;

            for (int i = 0; i < count; i++)
            {
                int dayNum = i + 1;
                bool inContract = dayNum <= TotalCalendarDays;
                bool isMerchantDay = inContract && (dayNum % 3 == 0) && dayNum < TotalCalendarDays;
                bool isDragonDay = inContract && dayNum == TotalCalendarDays;
                bool isPast = inContract && dayNum < currentDay;
                bool isCurrent = inContract && dayNum == currentDay;

                if (dayCellTexts[i] != null)
                {
                    dayCellTexts[i].text = inContract ? dayNum.ToString() : string.Empty;
                    dayCellTexts[i].color = isCurrent || isDragonDay
                        ? new Color(0.72f, 0.11f, 0.11f, 1f)
                        : new Color(0.16f, 0.13f, 0.09f, 1f);
                }

                if (pastDayCrossImages != null && i < pastDayCrossImages.Length && pastDayCrossImages[i] != null)
                {
                    pastDayCrossImages[i].sprite = crossSprite;
                    pastDayCrossImages[i].color = Color.white;
                    pastDayCrossImages[i].gameObject.SetActive(isPast);
                }

                if (pastDayCrossTexts != null && i < pastDayCrossTexts.Length && pastDayCrossTexts[i] != null)
                {
                    pastDayCrossTexts[i].gameObject.SetActive(!hasImageCrosses && isPast);
                }

                if (currentDayCircleImages != null && i < currentDayCircleImages.Length && currentDayCircleImages[i] != null)
                {
                    currentDayCircleImages[i].sprite = circleSprite;
                    currentDayCircleImages[i].color = Color.white;
                    currentDayCircleImages[i].gameObject.SetActive(isCurrent);
                }

                if (tributeIconImages != null && i < tributeIconImages.Length && tributeIconImages[i] != null)
                {
                    if (isDragonDay)
                    {
                        tributeIconImages[i].sprite = dragonSprite;
                        tributeIconImages[i].color = Color.white;
                        tributeIconImages[i].gameObject.SetActive(true);
                    }
                    else if (isMerchantDay)
                    {
                        tributeIconImages[i].sprite = scaleSprite;
                        tributeIconImages[i].color = Color.white;
                        tributeIconImages[i].gameObject.SetActive(true);
                    }
                    else
                    {
                        tributeIconImages[i].gameObject.SetActive(false);
                    }
                }

                if (tributeScaleTexts != null && i < tributeScaleTexts.Length && tributeScaleTexts[i] != null)
                {
                    tributeScaleTexts[i].gameObject.SetActive(!hasImageIcons && (isMerchantDay || isDragonDay));
                }

                if (dayCellBackgrounds != null && i < dayCellBackgrounds.Length && dayCellBackgrounds[i] != null)
                {
                    if (!inContract)
                    {
                        dayCellBackgrounds[i].color = new Color(0.86f, 0.81f, 0.72f, 0.0f);
                    }
                    else if (isDragonDay)
                    {
                        dayCellBackgrounds[i].color = isCurrent
                            ? new Color(0.95f, 0.74f, 0.62f, 0.96f)
                            : new Color(0.93f, 0.82f, 0.78f, 0.95f);
                    }
                    else if (isCurrent)
                    {
                        dayCellBackgrounds[i].color = new Color(0.95f, 0.84f, 0.56f, 0.96f);
                    }
                    else if (isPast)
                    {
                        dayCellBackgrounds[i].color = new Color(0.82f, 0.76f, 0.67f, 0.92f);
                    }
                    else if (isMerchantDay)
                    {
                        dayCellBackgrounds[i].color = new Color(0.84f, 0.88f, 0.94f, 0.95f);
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
