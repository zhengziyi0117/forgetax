using System;
using System.Globalization;
using UnityEngine;
using UnityEngine.UI;
using ForgeTax.Core;

namespace ForgeTax.Workshop
{
    /// <summary>
    /// Controls the 3D World-Space full-month handwritten paper calendar mounted on the north wall,
    /// matching docs/original_refs/ref_01_anvil.jpg and ugc_01.jpg:
    /// - Single aged parchment sheet (NO grid cells, NO colored blocks, NO top header bar, NO endless text)
    /// - Real full-month page (28/29/30/31 days depending on the displayed year/month) in 7-column x 5-row layout
    ///   (Day 1 at row 0 col 0, matching ref_01_anvil.jpg and ugc_01.jpg) with faint dashed underlines under each row
    /// - Anchored to RunState.CalendarStartDate (yyyy-MM-dd persisted in save)
    /// - START: hand-drawn red START circle on the run-start date's cell (replacing its digit)
    /// - Past days (before current date on the displayed month): hand-drawn red X
    /// - Current day: hand-drawn red circle (on Day 1, the START circle itself marks the current day)
    /// - Merchant-visit balance scales under contract days 3, 6, 9, ..., 24 and continuing every 3 days in endless mode
    /// - Month rollover: flips to the new month's page when currentDate crosses into the next month
    /// All marks and handwritten digits 1..31 are procedural Texture2D sprites (WeChat-safe, zero Unicode glyphs).
    /// </summary>
    public sealed class DiegeticCalendarBoard : MonoBehaviour
    {
        public const int CalendarColumns = 7;
        public const int CalendarRows = 5;
        public const int MaxMonthDays = 31;
        public const int TotalRowDashes = CalendarColumns * CalendarRows; // 35

        [Header("Paper Sheet & 31 Full-Month Day Slots (Days 1..31)")]
        public Image paperSheetImage;
        public GameObject[] daySlotRoots;
        public Image[] dayNumberImages;
        public Image[] startCircleImages;
        public Image[] currentDayCircleImages;
        public Image[] pastDayCrossImages;
        public Image[] merchantVisitIconImages;

        private int _lastRenderedYear = -1;
        private int _lastRenderedMonth = -1;
        private int _lastRenderedDay = -1;
        private string _lastRenderedStartDate;

        private static Sprite _paperSheetSprite;
        private static Sprite _slotUnderlineSprite;
        private static Sprite _startCircleSprite;
        private static Sprite _currentDayCircleSprite;
        private static Sprite _redCrossSprite;
        private static Sprite _merchantVisitScaleSprite;
        private static Sprite[] _dayNumberSprites;

        public int DisplayedYear => _lastRenderedYear;
        public int DisplayedMonth => _lastRenderedMonth;
        public int DisplayedDaysInMonth => (_lastRenderedYear > 0 && _lastRenderedMonth > 0)
            ? DateTime.DaysInMonth(_lastRenderedYear, _lastRenderedMonth)
            : 0;

        /// <summary>
        /// Ghost merchant visits on contract days 3, 6, 9, ..., 24 and continues every 3 days in endless mode.
        /// (START = contract day 1.)
        /// </summary>
        public static bool IsMerchantVisitContractDay(int contractDay)
        {
            return contractDay >= 3 && (contractDay % 3 == 0);
        }

        /// <summary>
        /// Resolves the run's calendar start date from RunState.CalendarStartDate (yyyy-MM-dd).
        /// If missing/unparseable, derives today minus (Day - 1) and stores it back if empty.
        /// </summary>
        public static DateTime ResolveCalendarStartDate(RunState state)
        {
            if (state != null && !string.IsNullOrEmpty(state.CalendarStartDate))
            {
                if (DateTime.TryParseExact(
                        state.CalendarStartDate,
                        "yyyy-MM-dd",
                        CultureInfo.InvariantCulture,
                        DateTimeStyles.None,
                        out DateTime parsed))
                {
                    return parsed.Date;
                }
            }

            int day = state != null ? Math.Max(1, state.Day) : 1;
            DateTime fallback = DateTime.Now.Date.AddDays(-(day - 1));
            if (state != null && string.IsNullOrEmpty(state.CalendarStartDate))
            {
                state.CalendarStartDate = fallback.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            }
            return fallback;
        }

        public static Sprite GetPaperSheetSprite()
        {
            if (_paperSheetSprite != null) return _paperSheetSprite;
            const int W = 256;
            const int H = 224;
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false)
            {
                name = "Cal_PaperSheet_Tex",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
            };
            var px = new Color32[W * H];
            for (int y = 0; y < H; y++)
            {
                float v = (y + 0.5f) / H;
                for (int x = 0; x < W; x++)
                {
                    float u = (x + 0.5f) / W;
                    float r = 224f, g = 208f, b = 178f;

                    int h = ((x * 73856093) ^ (y * 19349663)) & 0xFF;
                    float grain = ((h / 255f) - 0.5f) * 9f;
                    r += grain;
                    g += grain * 0.92f;
                    b += grain * 0.80f;

                    // Vertical & horizontal fold creases matching ref_01_anvil.jpg / ugc_01.jpg
                    float dv = u - 0.46f;
                    float vCrease = Mathf.Exp(-(dv * dv) / 0.00055f);
                    float vShade = (dv < 0f ? -10f : 6f) * vCrease;
                    r += vShade; g += vShade * 0.95f; b += vShade * 0.88f;

                    float dh = v - 0.48f;
                    float hCrease = Mathf.Exp(-(dh * dh) / 0.00065f);
                    float hShade = (dh < 0f ? -6f : 4f) * hCrease;
                    r += hShade; g += hShade * 0.95f; b += hShade * 0.88f;

                    float edge = Mathf.Min(Mathf.Min(u, 1f - u), Mathf.Min(v, 1f - v));
                    if (edge < 0.065f)
                    {
                        float t = 1f - (edge / 0.065f);
                        float dark = t * t * 26f;
                        r -= dark; g -= dark * 1.05f; b -= dark * 1.12f;
                    }

                    px[y * W + x] = new Color32(
                        (byte)Mathf.Clamp(Mathf.RoundToInt(r), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt(g), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt(b), 0, 255),
                        252);
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            _paperSheetSprite = Sprite.Create(tex, new Rect(0, 0, W, H), new Vector2(0.5f, 0.5f), 64f);
            return _paperSheetSprite;
        }

        public static Sprite GetSlotUnderlineSprite()
        {
            if (_slotUnderlineSprite != null) return _slotUnderlineSprite;
            const int W = 64;
            const int H = 8;
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false)
            {
                name = "Cal_SlotUnderline_Tex",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
            };
            var px = new Color32[W * H];
            for (int y = 0; y < H; y++)
            {
                float v = (y + 0.5f) / H;
                for (int x = 0; x < W; x++)
                {
                    float u = (x + 0.5f) / W;
                    float lineY = 0.5f + 0.04f * Mathf.Sin(u * 4.5f);
                    float dy = Mathf.Abs(v - lineY);
                    float fadeX = Mathf.Clamp01(Mathf.Min(u, 1f - u) / 0.10f);
                    float alpha = Mathf.Clamp01((0.16f - dy) / 0.10f) * fadeX;
                    px[y * W + x] = new Color32(82, 66, 48, (byte)Mathf.RoundToInt(alpha * 128f));
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            _slotUnderlineSprite = Sprite.Create(tex, new Rect(0, 0, W, H), new Vector2(0.5f, 0.5f), 64f);
            return _slotUnderlineSprite;
        }

        /// <summary>
        /// Hand-drawn dark-crimson circle with hand-lettered "START" inside, replacing the run-start date's digit.
        /// </summary>
        public static Sprite GetStartCircleSprite()
        {
            if (_startCircleSprite != null) return _startCircleSprite;
            const int S = 128;
            var tex = new Texture2D(S, S, TextureFormat.RGBA32, false)
            {
                name = "Cal_StartCircle_Tex",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
            };
            var px = new Color32[S * S];
            for (int y = 0; y < S; y++)
            {
                float v = (y + 0.5f) / S;
                for (int x = 0; x < S; x++)
                {
                    float u = (x + 0.5f) / S;
                    float dx = (u - 0.50f) * 1.02f;
                    float dy = (v - 0.50f) * 1.08f;
                    float ang = Mathf.Atan2(dy, dx);
                    float targetR = 0.425f + 0.014f * Mathf.Sin(ang * 2f + 0.4f) + 0.009f * Mathf.Cos(ang * 3f - 0.7f);
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float d = Mathf.Abs(r - targetR);
                    float ld = DrawStartWordDist(u, v);

                    float ringAlpha = Mathf.Clamp01((0.026f - d) / 0.011f);
                    float textAlpha = Mathf.Clamp01((0.027f - ld) / 0.011f);
                    float alpha = Mathf.Max(ringAlpha, textAlpha);
                    px[y * S + x] = new Color32(154, 30, 24, (byte)Mathf.RoundToInt(alpha * 238f));
                }
            }
            int innerInk = 0, innerTotal = 0;
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float iu = (x + 0.5f) / S - 0.5f;
                    float iv = (y + 0.5f) / S - 0.5f;
                    if (Mathf.Sqrt(iu * iu + iv * iv) > 0.33f) continue;
                    innerTotal++;
                    if (px[y * S + x].a > 110) innerInk++;
                }
            _startWordInkFraction = innerTotal > 0 ? (float)innerInk / innerTotal : 0f;
            tex.SetPixels32(px);
            tex.Apply(false, true);
            _startCircleSprite = Sprite.Create(tex, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), 64f);
            return _startCircleSprite;
        }

        /// <summary>
        /// Hand-drawn dark-crimson circle around the current day's number (matches ugc_01.jpg cell 30).
        /// </summary>
        public static Sprite GetCurrentDayCircleSprite()
        {
            if (_currentDayCircleSprite != null) return _currentDayCircleSprite;
            const int S = 128;
            var tex = new Texture2D(S, S, TextureFormat.RGBA32, false)
            {
                name = "Cal_CurrentDayCircle_Tex",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
            };
            var px = new Color32[S * S];
            for (int y = 0; y < S; y++)
            {
                float v = (y + 0.5f) / S;
                for (int x = 0; x < S; x++)
                {
                    float u = (x + 0.5f) / S;
                    float dx = (u - 0.50f) * 1.00f;
                    float dy = (v - 0.50f) * 1.06f;
                    float ang = Mathf.Atan2(dy, dx);
                    float targetR = 0.43f + 0.016f * Mathf.Sin(ang * 2f - 0.6f) + 0.010f * Mathf.Cos(ang * 3f + 0.5f);
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float d = Mathf.Abs(r - targetR);
                    float alpha = Mathf.Clamp01((0.024f - d) / 0.012f);
                    px[y * S + x] = new Color32(158, 28, 22, (byte)Mathf.RoundToInt(alpha * 238f));
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            _currentDayCircleSprite = Sprite.Create(tex, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), 64f);
            return _currentDayCircleSprite;
        }

        public static Sprite GetRedCrossSprite()
        {
            if (_redCrossSprite != null) return _redCrossSprite;
            const int S = 96;
            var tex = new Texture2D(S, S, TextureFormat.RGBA32, false)
            {
                name = "Cal_RedCross_Tex",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
            };
            var px = new Color32[S * S];
            for (int y = 0; y < S; y++)
            {
                float v = (y + 0.5f) / S;
                for (int x = 0; x < S; x++)
                {
                    float u = (x + 0.5f) / S;
                    float d1 = Mathf.Min(
                        DistToSegment(u, v, 0.16f, 0.88f, 0.51f, 0.49f),
                        DistToSegment(u, v, 0.51f, 0.49f, 0.83f, 0.12f));
                    float d2 = Mathf.Min(
                        DistToSegment(u, v, 0.82f, 0.86f, 0.49f, 0.50f),
                        DistToSegment(u, v, 0.49f, 0.50f, 0.18f, 0.11f));
                    float d = Mathf.Min(d1, d2);
                    float alpha = Mathf.Clamp01((0.036f - d) / 0.016f);
                    px[y * S + x] = new Color32(146, 20, 16, (byte)Mathf.RoundToInt(alpha * 236f));
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            _redCrossSprite = Sprite.Create(tex, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), 64f);
            return _redCrossSprite;
        }

        /// <summary>
        /// Hand-drawn teal-blue balance-scale icon marking ghost merchant visit days (contract days 3, 6, 9, ...).
        /// </summary>
        public static Sprite GetMerchantVisitScaleSprite()
        {
            if (_merchantVisitScaleSprite != null) return _merchantVisitScaleSprite;
            const int S = 64;
            var tex = new Texture2D(S, S, TextureFormat.RGBA32, false)
            {
                name = "Cal_MerchantVisitScale_Tex",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
            };
            var px = new Color32[S * S];
            for (int y = 0; y < S; y++)
            {
                float v = (y + 0.5f) / S;
                for (int x = 0; x < S; x++)
                {
                    float u = (x + 0.5f) / S;
                    float d = 1f;
                    d = Mathf.Min(d, DistToSegment(u, v, 0.50f, 0.12f, 0.50f, 0.84f));
                    d = Mathf.Min(d, DistToSegment(u, v, 0.32f, 0.12f, 0.68f, 0.12f));
                    d = Mathf.Min(d, DistToSegment(u, v, 0.18f, 0.76f, 0.82f, 0.76f));
                    d = Mathf.Min(d, DistToSegment(u, v, 0.22f, 0.76f, 0.14f, 0.42f));
                    d = Mathf.Min(d, DistToSegment(u, v, 0.22f, 0.76f, 0.32f, 0.42f));
                    d = Mathf.Min(d, DistToSegment(u, v, 0.11f, 0.42f, 0.35f, 0.42f));
                    d = Mathf.Min(d, DistToSegment(u, v, 0.14f, 0.37f, 0.32f, 0.37f));
                    d = Mathf.Min(d, DistToSegment(u, v, 0.78f, 0.76f, 0.68f, 0.42f));
                    d = Mathf.Min(d, DistToSegment(u, v, 0.78f, 0.76f, 0.86f, 0.42f));
                    d = Mathf.Min(d, DistToSegment(u, v, 0.65f, 0.42f, 0.89f, 0.42f));
                    d = Mathf.Min(d, DistToSegment(u, v, 0.68f, 0.37f, 0.86f, 0.37f));

                    float alpha = Mathf.Clamp01((0.036f - d) / 0.016f);
                    px[y * S + x] = new Color32(24, 108, 128, (byte)Mathf.RoundToInt(alpha * 238f));
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            _merchantVisitScaleSprite = Sprite.Create(tex, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), 64f);
            return _merchantVisitScaleSprite;
        }

        /// <summary>
        /// Procedural handwritten-ink sprite for day-of-month numbers 1..31 (WeChat-safe, zero font/Unicode dependency).
        /// </summary>
        public static Sprite GetHandwrittenDayNumberSprite(int dayNumber)
        {
            if (dayNumber < 1 || dayNumber > MaxMonthDays) return null;
            if (_dayNumberSprites == null) _dayNumberSprites = new Sprite[MaxMonthDays + 1];
            if (_dayNumberSprites[dayNumber] != null) return _dayNumberSprites[dayNumber];

            const int W = 128;
            const int H = 88;
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false)
            {
                name = "Cal_DayNum_" + dayNumber + "_Tex",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
            };
            var px = new Color32[W * H];
            int inkMinX = W, inkMaxX = -1, inkMinY = H, inkMaxY = -1;
            bool twoDigit = dayNumber >= 10;
            int dTens = dayNumber / 10;
            int dOnes = dayNumber % 10;

            for (int y = 0; y < H; y++)
            {
                float v = (y + 0.5f) / H;
                for (int x = 0; x < W; x++)
                {
                    float u = (x + 0.5f) / W;
                    float dist = 1f;
                    if (!twoDigit)
                    {
                        float du = (u - 0.28f) / 0.44f;
                        float dv = (v - 0.07f) / 0.86f;
                        if (du >= -0.2f && du <= 1.2f && dv >= -0.2f && dv <= 1.2f)
                            dist = DigitDist(dOnes, du, dv);
                    }
                    else
                    {
                        float du1 = (u - 0.035f) / 0.44f;
                        float du2 = (u - 0.525f) / 0.44f;
                        float dv = (v - 0.07f) / 0.86f;
                        if (du1 >= -0.2f && du1 <= 1.2f && dv >= -0.2f && dv <= 1.2f)
                            dist = Mathf.Min(dist, DigitDist(dTens, du1, dv));
                        if (du2 >= -0.2f && du2 <= 1.2f && dv >= -0.2f && dv <= 1.2f)
                            dist = Mathf.Min(dist, DigitDist(dOnes, du2, dv));
                    }
                    // dist is in digit-local units; scale back to texture units (glyph height 0.86 of H)
                    float alpha = Mathf.Clamp01((DigitStrokeHalfWidthLocal - dist) / 0.030f);
                    px[y * W + x] = new Color32(52, 42, 32, (byte)Mathf.RoundToInt(alpha * 238f));
                    if (alpha * 238f > 110f)
                    {
                        if (x < inkMinX) inkMinX = x;
                        if (x > inkMaxX) inkMaxX = x;
                        if (y < inkMinY) inkMinY = y;
                        if (y > inkMaxY) inkMaxY = y;
                    }
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            _dayNumberInkBounds[dayNumber] = inkMaxX < 0 ? Rect.zero : new Rect(inkMinX, inkMinY, inkMaxX - inkMinX + 1, inkMaxY - inkMinY + 1);
            _dayNumberSprites[dayNumber] = Sprite.Create(tex, new Rect(0, 0, W, H), new Vector2(0.5f, 0.5f), 64f);
            return _dayNumberSprites[dayNumber];
        }

        /// <summary>Half stroke width of handwritten digits, in units of the digit texture width.</summary>
        public const float DigitStrokeHalfWidthLocal = 0.0755f;
        /// <summary>Glyph box width of one digit as a fraction of the day-number texture width (two-digit layout).</summary>
        public const float DigitGlyphBoxWidthFrac = 0.44f;
        public const int DayNumberTextureWidth = 128;
        public const int DayNumberTextureHeight = 88;

        private static readonly System.Collections.Generic.Dictionary<int, Rect> _dayNumberInkBounds = new System.Collections.Generic.Dictionary<int, Rect>();
        private static float _startWordInkFraction = -1f;

        /// <summary>
        /// Ink bounding box of a handwritten day-number sprite, in texture pixels.
        /// Used by the probe to measure digit width relative to the cell pitch.
        /// </summary>
        public static Rect GetHandwrittenDayNumberInkBounds(int dayNumber)
        {
            GetHandwrittenDayNumberSprite(dayNumber);
            return _dayNumberInkBounds.TryGetValue(dayNumber, out Rect r) ? r : Rect.zero;
        }

        /// <summary>Fraction of pixels in the inner area of the START sprite (inside the ring) that carry red ink, i.e. the START word.</summary>
        public static float MeasureStartWordInkFraction()
        {
            GetStartCircleSprite();
            return _startWordInkFraction;
        }

        /// <summary>
        /// Full stroke width of the handwritten digits, in canvas units: 2 * half width (digit-local units)
        /// * glyph box width fraction * day-number rect width.
        /// </summary>
        public static float GetDigitStrokeWidthCanvas(float dayNumberRectWidth)
        {
            return 2f * DigitStrokeHalfWidthLocal * DigitGlyphBoxWidthFrac * dayNumberRectWidth;
        }

        private static float DrawStartWordDist(float u, float v)
        {
            // Letters span u 0.15..0.85 and v 0.365..0.635 inside the ring (radius ~0.425).
            float lv = (v - 0.365f) / 0.27f;
            if (lv < -0.25f || lv > 1.25f || u < 0.08f || u > 0.92f) return 1f;
            float d = 1f;
            float step = 0.145f;
            float x0 = 0.15f;
            for (int i = 0; i < 5; i++)
            {
                float lu = (u - (x0 + i * step)) / 0.125f;
                if (lu < -0.3f || lu > 1.3f) continue;
                float ld = 1f;
                switch (i)
                {
                    case 0:
                        ld = PolyDist(lu, lv, new float[] { 0.90f, 0.88f, 0.50f, 0.98f, 0.12f, 0.82f, 0.15f, 0.56f, 0.86f, 0.44f, 0.88f, 0.16f, 0.50f, 0.02f, 0.10f, 0.14f });
                        break;
                    case 1:
                        ld = Mathf.Min(DistToSegment(lu, lv, 0.05f, 0.96f, 0.95f, 0.96f), DistToSegment(lu, lv, 0.50f, 0.96f, 0.50f, 0.04f));
                        break;
                    case 2:
                        ld = Mathf.Min(
                            Mathf.Min(DistToSegment(lu, lv, 0.10f, 0.04f, 0.50f, 0.96f), DistToSegment(lu, lv, 0.50f, 0.96f, 0.90f, 0.04f)),
                            DistToSegment(lu, lv, 0.24f, 0.38f, 0.76f, 0.38f));
                        break;
                    case 3:
                        ld = Mathf.Min(
                            DistToSegment(lu, lv, 0.14f, 0.04f, 0.14f, 0.96f),
                            Mathf.Min(
                                PolyDist(lu, lv, new float[] { 0.14f, 0.96f, 0.72f, 0.94f, 0.88f, 0.76f, 0.76f, 0.54f, 0.14f, 0.52f }),
                                DistToSegment(lu, lv, 0.48f, 0.52f, 0.88f, 0.04f)));
                        break;
                    case 4:
                        ld = Mathf.Min(DistToSegment(lu, lv, 0.05f, 0.96f, 0.95f, 0.96f), DistToSegment(lu, lv, 0.50f, 0.96f, 0.50f, 0.04f));
                        break;
                }
                d = Mathf.Min(d, ld * 0.135f);
            }
            return d;
        }

        private static float DigitDist(int digit, float u, float v)
        {
            switch (digit)
            {
                case 0:
                    return PolyDist(u, v, new float[] { 0.50f, 0.96f, 0.18f, 0.82f, 0.14f, 0.48f, 0.22f, 0.14f, 0.50f, 0.04f, 0.80f, 0.16f, 0.86f, 0.52f, 0.78f, 0.84f, 0.50f, 0.96f });
                case 1:
                    return Mathf.Min(
                        DistToSegment(u, v, 0.26f, 0.78f, 0.52f, 0.96f),
                        Mathf.Min(
                            DistToSegment(u, v, 0.52f, 0.96f, 0.52f, 0.06f),
                            DistToSegment(u, v, 0.24f, 0.06f, 0.80f, 0.06f)));
                case 2:
                    return PolyDist(u, v, new float[] { 0.16f, 0.78f, 0.34f, 0.96f, 0.68f, 0.95f, 0.84f, 0.76f, 0.74f, 0.52f, 0.16f, 0.06f, 0.88f, 0.06f });
                case 3:
                    return PolyDist(u, v, new float[] { 0.18f, 0.84f, 0.48f, 0.96f, 0.80f, 0.84f, 0.78f, 0.62f, 0.44f, 0.52f, 0.82f, 0.40f, 0.84f, 0.18f, 0.52f, 0.04f, 0.16f, 0.14f });
                case 4:
                    return Mathf.Min(
                        PolyDist(u, v, new float[] { 0.66f, 0.96f, 0.12f, 0.34f, 0.90f, 0.34f }),
                        DistToSegment(u, v, 0.68f, 0.96f, 0.68f, 0.04f));
                case 5:
                    return PolyDist(u, v, new float[] { 0.82f, 0.94f, 0.22f, 0.94f, 0.18f, 0.56f, 0.54f, 0.60f, 0.84f, 0.44f, 0.82f, 0.18f, 0.52f, 0.04f, 0.16f, 0.14f });
                case 6:
                    return PolyDist(u, v, new float[] { 0.74f, 0.94f, 0.36f, 0.90f, 0.16f, 0.60f, 0.16f, 0.22f, 0.46f, 0.04f, 0.80f, 0.18f, 0.82f, 0.44f, 0.52f, 0.56f, 0.18f, 0.44f });
                case 7:
                    return PolyDist(u, v, new float[] { 0.14f, 0.94f, 0.86f, 0.94f, 0.36f, 0.04f });
                case 8:
                    return Mathf.Min(
                        PolyDist(u, v, new float[] { 0.50f, 0.52f, 0.22f, 0.64f, 0.22f, 0.84f, 0.50f, 0.96f, 0.78f, 0.84f, 0.78f, 0.64f, 0.50f, 0.52f }),
                        PolyDist(u, v, new float[] { 0.50f, 0.52f, 0.16f, 0.38f, 0.16f, 0.16f, 0.50f, 0.04f, 0.84f, 0.16f, 0.84f, 0.38f, 0.50f, 0.52f }));
                case 9:
                    return PolyDist(u, v, new float[] { 0.80f, 0.56f, 0.48f, 0.48f, 0.18f, 0.62f, 0.20f, 0.86f, 0.52f, 0.96f, 0.82f, 0.80f, 0.82f, 0.42f, 0.62f, 0.12f, 0.26f, 0.06f });
                default:
                    return 1f;
            }
        }

        private static float PolyDist(float px, float py, float[] pts)
        {
            float best = 1f;
            for (int i = 0; i + 3 < pts.Length; i += 2)
                best = Mathf.Min(best, DistToSegment(px, py, pts[i], pts[i + 1], pts[i + 2], pts[i + 3]));
            return best;
        }

        private static float DistToSegment(float px, float py, float ax, float ay, float bx, float by)
        {
            float abx = bx - ax;
            float aby = by - ay;
            float lenSq = abx * abx + aby * aby;
            float t = lenSq > 1e-6f ? Mathf.Clamp01(((px - ax) * abx + (py - ay) * aby) / lenSq) : 0f;
            float dx = px - (ax + abx * t);
            float dy = py - (ay + aby * t);
            return Mathf.Sqrt(dx * dx + dy * dy);
        }

        public void ForceRefresh(ForgeEngine engine)
        {
            _lastRenderedYear = -1;
            _lastRenderedMonth = -1;
            _lastRenderedDay = -1;
            _lastRenderedStartDate = null;
            Refresh(engine);
        }

        public void Refresh(ForgeEngine engine)
        {
            if (engine == null || engine.State == null) return;
            DateTime startDate = ResolveCalendarStartDate(engine.State);
            int currentContractDay = Mathf.Max(1, engine.State.Day);
            DateTime currentDate = startDate.AddDays(currentContractDay - 1);
            string startKey = startDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

            if (_lastRenderedYear == currentDate.Year
                && _lastRenderedMonth == currentDate.Month
                && _lastRenderedDay == currentContractDay
                && _lastRenderedStartDate == startKey)
            {
                return;
            }

            _lastRenderedYear = currentDate.Year;
            _lastRenderedMonth = currentDate.Month;
            _lastRenderedDay = currentContractDay;
            _lastRenderedStartDate = startKey;

            if (paperSheetImage != null && paperSheetImage.sprite == null)
                paperSheetImage.sprite = GetPaperSheetSprite();

            int daysInMonth = DateTime.DaysInMonth(currentDate.Year, currentDate.Month);
            Sprite startSprite = GetStartCircleSprite();
            Sprite circleSprite = GetCurrentDayCircleSprite();
            Sprite crossSprite = GetRedCrossSprite();
            Sprite scaleSprite = GetMerchantVisitScaleSprite();

            for (int i = 0; i < MaxMonthDays; i++)
            {
                int dayOfMonth = i + 1;
                bool inMonth = dayOfMonth <= daysInMonth;

                if (daySlotRoots != null && i < daySlotRoots.Length && daySlotRoots[i] != null)
                    daySlotRoots[i].SetActive(inMonth);

                if (!inMonth)
                {
                    if (dayNumberImages != null && i < dayNumberImages.Length && dayNumberImages[i] != null) dayNumberImages[i].gameObject.SetActive(false);
                    if (startCircleImages != null && i < startCircleImages.Length && startCircleImages[i] != null) startCircleImages[i].gameObject.SetActive(false);
                    if (currentDayCircleImages != null && i < currentDayCircleImages.Length && currentDayCircleImages[i] != null) currentDayCircleImages[i].gameObject.SetActive(false);
                    if (pastDayCrossImages != null && i < pastDayCrossImages.Length && pastDayCrossImages[i] != null) pastDayCrossImages[i].gameObject.SetActive(false);
                    if (merchantVisitIconImages != null && i < merchantVisitIconImages.Length && merchantVisitIconImages[i] != null) merchantVisitIconImages[i].gameObject.SetActive(false);
                    continue;
                }

                DateTime cellDate = new DateTime(currentDate.Year, currentDate.Month, dayOfMonth);
                int contractDay = (cellDate - startDate).Days + 1;
                bool isStartCell = (cellDate == startDate);
                bool isCurrentCell = (cellDate == currentDate);
                bool isPastCell = (cellDate < currentDate);
                bool isMerchantVisit = IsMerchantVisitContractDay(contractDay);

                if (startCircleImages != null && i < startCircleImages.Length && startCircleImages[i] != null)
                {
                    startCircleImages[i].sprite = startSprite;
                    startCircleImages[i].gameObject.SetActive(isStartCell);
                }

                if (dayNumberImages != null && i < dayNumberImages.Length && dayNumberImages[i] != null)
                {
                    dayNumberImages[i].sprite = GetHandwrittenDayNumberSprite(dayOfMonth);
                    dayNumberImages[i].gameObject.SetActive(!isStartCell);
                }

                if (currentDayCircleImages != null && i < currentDayCircleImages.Length && currentDayCircleImages[i] != null)
                {
                    currentDayCircleImages[i].sprite = circleSprite;
                    // On Day 1 (isStartCell && isCurrentCell), the START circle itself is the red circle
                    currentDayCircleImages[i].gameObject.SetActive(isCurrentCell && !isStartCell);
                }

                if (pastDayCrossImages != null && i < pastDayCrossImages.Length && pastDayCrossImages[i] != null)
                {
                    pastDayCrossImages[i].sprite = crossSprite;
                    // The START cell keeps its red circle + START word permanently; it never gets an X (ugc_01 start cell).
                    pastDayCrossImages[i].gameObject.SetActive(isPastCell && !isStartCell);
                }

                if (merchantVisitIconImages != null && i < merchantVisitIconImages.Length && merchantVisitIconImages[i] != null)
                {
                    merchantVisitIconImages[i].sprite = scaleSprite;
                    merchantVisitIconImages[i].gameObject.SetActive(isMerchantVisit);
                }
            }
        }
    }
}
