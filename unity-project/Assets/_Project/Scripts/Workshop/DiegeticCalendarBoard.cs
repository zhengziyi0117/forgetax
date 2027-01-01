using UnityEngine;
using UnityEngine.UI;
using ForgeTax.Core;

namespace ForgeTax.Workshop
{
    /// <summary>
    /// Controls the 3D World-Space handwritten paper calendar mounted on the north workshop wall:
    /// single aged parchment sheet (no grid cells, no colored blocks, no top header bar),
    /// 7-column x 4-row layout for the 24-day ForgeTax contract (Day 1 = hand-drawn red START circle,
    /// Days 2..24 = handwritten ink numbers), hand-drawn red X over past days, no current-day circle,
    /// no dragon mark, and teal-blue balance-scale icons under ghost-merchant visit days
    /// (contract days 3, 6, 9, 12, 15, 18, 21, 24).
    /// All visual marks and digits are procedural Texture2D sprites (zero Unicode glyphs, WeChat-safe).
    /// </summary>
    public sealed class DiegeticCalendarBoard : MonoBehaviour
    {
        public const int CalendarColumns = 7;
        public const int CalendarRows = 4;
        public const int TotalCalendarDays = ForgeData.ContractDays; // 24

        [Header("Paper Sheet & Endless Mode Line")]
        public Image paperSheetImage;
        public Image startCircleImage;
        /// <summary>
        /// Simple small handwritten line shown ONLY in endless mode (day > 24).
        /// Hidden during the 24-day contract (unverified against original endless UI).
        /// </summary>
        public Text endlessModeText;

        [Header("24 Handwritten Day Positions (Days 1..24)")]
        public Image[] dayNumberImages;
        public Image[] pastDayCrossImages;
        public Image[] merchantVisitIconImages;

        private int _lastRenderedDay = -1;

        private static Sprite _paperSheetSprite;
        private static Sprite _slotUnderlineSprite;
        private static Sprite _startCircleSprite;
        private static Sprite _redCrossSprite;
        private static Sprite _merchantVisitScaleSprite;
        private static Sprite[] _dayNumberSprites;

        /// <summary>
        /// Ghost merchant visits on contract days 3, 6, 9, 12, 15, 18, 21, 24 (matching tbl_quota.md).
        /// </summary>
        public static bool IsMerchantVisitDay(int contractDay)
        {
            return contractDay >= 3 && contractDay <= TotalCalendarDays && (contractDay % 3 == 0);
        }

        public static Sprite GetPaperSheetSprite()
        {
            if (_paperSheetSprite != null) return _paperSheetSprite;
            const int W = 256;
            const int H = 192;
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
                    // Base warm aged parchment
                    float r = 224f, g = 208f, b = 178f;

                    // Subtle deterministic paper grain
                    int h = ((x * 73856093) ^ (y * 19349663)) & 0xFF;
                    float grain = ((h / 255f) - 0.5f) * 9f;
                    r += grain;
                    g += grain * 0.92f;
                    b += grain * 0.80f;

                    // Gentle vertical fold crease near u = 0.46 (matches ref_01_anvil.jpg)
                    float dv = u - 0.46f;
                    float vCrease = Mathf.Exp(-(dv * dv) / 0.00055f);
                    float vShade = (dv < 0f ? -10f : 6f) * vCrease;
                    r += vShade; g += vShade * 0.95f; b += vShade * 0.88f;

                    // Gentle horizontal fold crease near v = 0.48
                    float dh = v - 0.48f;
                    float hCrease = Mathf.Exp(-(dh * dh) / 0.00065f);
                    float hShade = (dh < 0f ? -6f : 4f) * hCrease;
                    r += hShade; g += hShade * 0.95f; b += hShade * 0.88f;

                    // Soft warm aged vignette near edges
                    float edgeX = Mathf.Min(u, 1f - u);
                    float edgeY = Mathf.Min(v, 1f - v);
                    float edge = Mathf.Min(edgeX, edgeY);
                    if (edge < 0.07f)
                    {
                        float t = 1f - (edge / 0.07f);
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
                    float lineY = 0.5f + 0.05f * Mathf.Sin(u * 4.5f);
                    float dy = Mathf.Abs(v - lineY);
                    float fadeX = Mathf.Clamp01(Mathf.Min(u, 1f - u) / 0.08f);
                    float alpha = Mathf.Clamp01((0.18f - dy) / 0.10f) * fadeX;
                    px[y * W + x] = new Color32(68, 54, 40, (byte)Mathf.RoundToInt(alpha * 155f));
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            _slotUnderlineSprite = Sprite.Create(tex, new Rect(0, 0, W, H), new Vector2(0.5f, 0.5f), 64f);
            return _slotUnderlineSprite;
        }

        /// <summary>
        /// Hand-drawn dark-crimson circle with hand-lettered "START" inside, replacing Day 1's digit.
        /// Matches the START marker in docs/original_refs/ref_01_anvil.jpg.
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
                    // Organic hand-drawn red oval/circle
                    float dx = (u - 0.50f) * 1.02f;
                    float dy = (v - 0.50f) * 1.10f;
                    float ang = Mathf.Atan2(dy, dx);
                    float targetR = 0.425f + 0.014f * Mathf.Sin(ang * 2f + 0.4f) + 0.009f * Mathf.Cos(ang * 3f - 0.7f);
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float d = Mathf.Abs(r - targetR);

                    // Hand-lettered "START" centered at v in [0.40, 0.60], u in [0.15, 0.85]
                    float ld = DrawStartWordDist(u, v);

                    float ringAlpha = Mathf.Clamp01((0.022f - d) / 0.011f);
                    float textAlpha = Mathf.Clamp01((0.019f - ld) / 0.010f);
                    float alpha = Mathf.Max(ringAlpha, textAlpha);
                    px[y * S + x] = new Color32(154, 30, 24, (byte)Mathf.RoundToInt(alpha * 238f));
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            _startCircleSprite = Sprite.Create(tex, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), 64f);
            return _startCircleSprite;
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
                    // Slightly organic hand-drawn X strokes (two 2-segment slightly bowed strokes)
                    float d1 = Mathf.Min(
                        DistToSegment(u, v, 0.16f, 0.88f, 0.51f, 0.49f),
                        DistToSegment(u, v, 0.51f, 0.49f, 0.83f, 0.12f));
                    float d2 = Mathf.Min(
                        DistToSegment(u, v, 0.82f, 0.86f, 0.49f, 0.50f),
                        DistToSegment(u, v, 0.49f, 0.50f, 0.18f, 0.11f));
                    float d = Mathf.Min(d1, d2);
                    float alpha = Mathf.Clamp01((0.036f - d) / 0.016f);
                    px[y * S + x] = new Color32(146, 20, 16, (byte)Mathf.RoundToInt(alpha * 238f));
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            _redCrossSprite = Sprite.Create(tex, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), 64f);
            return _redCrossSprite;
        }

        /// <summary>
        /// Hand-drawn teal-blue balance-scale icon marking ghost merchant visit days (3, 6, ..., 24).
        /// Matches docs/original_refs/ref_01_anvil.jpg.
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
                    // Vertical stand & small base
                    d = Mathf.Min(d, DistToSegment(u, v, 0.50f, 0.12f, 0.50f, 0.84f));
                    d = Mathf.Min(d, DistToSegment(u, v, 0.32f, 0.12f, 0.68f, 0.12f));
                    // Balance beam
                    d = Mathf.Min(d, DistToSegment(u, v, 0.18f, 0.76f, 0.82f, 0.76f));
                    // Left pan ropes + tray
                    d = Mathf.Min(d, DistToSegment(u, v, 0.22f, 0.76f, 0.14f, 0.42f));
                    d = Mathf.Min(d, DistToSegment(u, v, 0.22f, 0.76f, 0.32f, 0.42f));
                    d = Mathf.Min(d, DistToSegment(u, v, 0.11f, 0.42f, 0.35f, 0.42f));
                    d = Mathf.Min(d, DistToSegment(u, v, 0.14f, 0.37f, 0.32f, 0.37f));
                    // Right pan ropes + tray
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
        /// Procedural handwritten-ink sprite for contract day numbers 2..24 (zero font/Unicode dependency).
        /// </summary>
        public static Sprite GetHandwrittenDayNumberSprite(int dayNumber)
        {
            if (dayNumber < 1 || dayNumber > TotalCalendarDays) return null;
            if (_dayNumberSprites == null) _dayNumberSprites = new Sprite[TotalCalendarDays + 1];
            if (_dayNumberSprites[dayNumber] != null) return _dayNumberSprites[dayNumber];

            const int W = 96;
            const int H = 64;
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false)
            {
                name = "Cal_DayNum_" + dayNumber + "_Tex",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
            };
            var px = new Color32[W * H];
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
                        float du = (u - 0.30f) / 0.40f;
                        float dv = (v - 0.14f) / 0.72f;
                        if (du >= -0.2f && du <= 1.2f && dv >= -0.2f && dv <= 1.2f)
                            dist = DigitDist(dOnes, du, dv);
                    }
                    else
                    {
                        float du1 = (u - 0.14f) / 0.34f;
                        float du2 = (u - 0.52f) / 0.34f;
                        float dv = (v - 0.14f) / 0.72f;
                        if (du1 >= -0.2f && du1 <= 1.2f && dv >= -0.2f && dv <= 1.2f)
                            dist = Mathf.Min(dist, DigitDist(dTens, du1, dv));
                        if (du2 >= -0.2f && du2 <= 1.2f && dv >= -0.2f && dv <= 1.2f)
                            dist = Mathf.Min(dist, DigitDist(dOnes, du2, dv));
                    }
                    float alpha = Mathf.Clamp01((0.088f - dist) / 0.042f);
                    px[y * W + x] = new Color32(58, 47, 36, (byte)Mathf.RoundToInt(alpha * 238f));
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            _dayNumberSprites[dayNumber] = Sprite.Create(tex, new Rect(0, 0, W, H), new Vector2(0.5f, 0.5f), 64f);
            return _dayNumberSprites[dayNumber];
        }

        private static float DrawStartWordDist(float u, float v)
        {
            // Five letters S-T-A-R-T mapped into u in [0.15, 0.85], v in [0.39, 0.61]
            float lv = (v - 0.39f) / 0.22f;
            if (lv < -0.25f || lv > 1.25f || u < 0.10f || u > 0.90f) return 1f;
            float d = 1f;
            float step = 0.14f;
            float x0 = 0.16f;
            for (int i = 0; i < 5; i++)
            {
                float lu = (u - (x0 + i * step)) / 0.105f;
                if (lu < -0.3f || lu > 1.3f) continue;
                float ld = 1f;
                switch (i)
                {
                    case 0: // S
                        ld = PolyDist(lu, lv, new float[] { 0.90f, 0.88f, 0.50f, 0.98f, 0.12f, 0.82f, 0.15f, 0.56f, 0.86f, 0.44f, 0.88f, 0.16f, 0.50f, 0.02f, 0.10f, 0.14f });
                        break;
                    case 1: // T
                        ld = Mathf.Min(
                            DistToSegment(lu, lv, 0.05f, 0.96f, 0.95f, 0.96f),
                            DistToSegment(lu, lv, 0.50f, 0.96f, 0.50f, 0.04f));
                        break;
                    case 2: // A
                        ld = Mathf.Min(
                            Mathf.Min(DistToSegment(lu, lv, 0.10f, 0.04f, 0.50f, 0.96f), DistToSegment(lu, lv, 0.50f, 0.96f, 0.90f, 0.04f)),
                            DistToSegment(lu, lv, 0.24f, 0.38f, 0.76f, 0.38f));
                        break;
                    case 3: // R
                        ld = Mathf.Min(
                            DistToSegment(lu, lv, 0.14f, 0.04f, 0.14f, 0.96f),
                            Mathf.Min(
                                PolyDist(lu, lv, new float[] { 0.14f, 0.96f, 0.72f, 0.94f, 0.88f, 0.76f, 0.76f, 0.54f, 0.14f, 0.52f }),
                                DistToSegment(lu, lv, 0.48f, 0.52f, 0.88f, 0.04f)));
                        break;
                    case 4: // T
                        ld = Mathf.Min(
                            DistToSegment(lu, lv, 0.05f, 0.96f, 0.95f, 0.96f),
                            DistToSegment(lu, lv, 0.50f, 0.96f, 0.50f, 0.04f));
                        break;
                }
                // Convert normalized letter distance back into texture UV units (~0.105 wide)
                d = Mathf.Min(d, ld * 0.115f);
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
            {
                best = Mathf.Min(best, DistToSegment(px, py, pts[i], pts[i + 1], pts[i + 2], pts[i + 3]));
            }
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
            _lastRenderedDay = -1;
            Refresh(engine);
        }

        public void Refresh(ForgeEngine engine)
        {
            if (engine == null) return;
            int currentDay = Mathf.Max(1, engine.State.Day);
            if (_lastRenderedDay == currentDay) return;
            _lastRenderedDay = currentDay;

            if (paperSheetImage != null && paperSheetImage.sprite == null)
                paperSheetImage.sprite = GetPaperSheetSprite();

            if (startCircleImage != null)
            {
                startCircleImage.sprite = GetStartCircleSprite();
                startCircleImage.gameObject.SetActive(true);
            }

            if (endlessModeText != null)
            {
                bool isEndless = currentDay > TotalCalendarDays;
                endlessModeText.gameObject.SetActive(isEndless);
                if (isEndless)
                    endlessModeText.text = $"第 {currentDay} 天（无尽）";
            }

            Sprite crossSprite = GetRedCrossSprite();
            Sprite scaleSprite = GetMerchantVisitScaleSprite();

            for (int i = 0; i < TotalCalendarDays; i++)
            {
                int dayNum = i + 1;
                bool isPast = dayNum < currentDay;
                bool isMerchantVisit = IsMerchantVisitDay(dayNum);

                if (dayNumberImages != null && i < dayNumberImages.Length && dayNumberImages[i] != null)
                {
                    if (dayNum == 1)
                    {
                        dayNumberImages[i].gameObject.SetActive(false);
                    }
                    else
                    {
                        dayNumberImages[i].sprite = GetHandwrittenDayNumberSprite(dayNum);
                        dayNumberImages[i].gameObject.SetActive(true);
                    }
                }

                if (pastDayCrossImages != null && i < pastDayCrossImages.Length && pastDayCrossImages[i] != null)
                {
                    pastDayCrossImages[i].sprite = crossSprite;
                    pastDayCrossImages[i].gameObject.SetActive(isPast);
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
