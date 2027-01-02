using System;
using UnityEngine;
using UnityEngine.UI;
using ForgeTax.Core;

namespace ForgeTax.UI
{
    /// <summary>
    /// Displays up to 4 stacked right-side relic trigger popups (circular badge icon + outlined floating value
    /// text such as "+638,468 G", "+130 G", "×1.2") with smooth float & fade lifecycle, matching Steam ForgeTax ft-5.jpg.
    /// </summary>
    public sealed class RelicTriggerPopupController : MonoBehaviour
    {
        public const int MaxSlots = 4;

        [Header("Popup Row Slots (Top to Bottom, Max 4)")]
        public RectTransform[] rowRoots;
        public Image[] badgeBackgrounds;
        public Text[] badgeGlyphTexts;
        public Text[] valueShadowTexts;
        public Text[] valueTexts;

        [Header("Animation Settings")]
        [SerializeField] private float _displayDuration = 2.4f;
        [SerializeField] private float _fadeDuration = 0.85f;
        [SerializeField] private float _floatRisePixels = 20f;
        [SerializeField] private float _rowSpacing = 52f;

        private readonly float[] _slotRemaining = new float[MaxSlots];
        private readonly Color[] _slotAccent = new Color[MaxSlots];
        private readonly Color[] _slotBadgeColor = new Color[MaxSlots];
        private int _nextWriteIndex;

        private static readonly Color GoldAccent = new Color(1.00f, 0.86f, 0.47f, 1f);     // #ffdc78
        private static readonly Color MultAccent = new Color(0.87f, 0.77f, 1.00f, 1f);     // #dec4ff
        private static readonly Color LevelAccent = new Color(0.48f, 0.86f, 1.00f, 1f);    // #7adbf5
        private static readonly Color SpecialAccent = new Color(0.50f, 0.96f, 0.66f, 1f);  // #80f5a8
        private static readonly Color BadgeBgDark = new Color(0.08f, 0.07f, 0.06f, 0.82f);
        private static readonly char[] TriggerSeparators = { '；', ';', '\n' };

        private void Awake()
        {
            ForgeFontProvider.ApplyFontToHierarchy(gameObject, true);
            RelocateToTopRightCorner();
            if (badgeBackgrounds != null)
            {
                for (int i = 0; i < badgeBackgrounds.Length; i++)
                {
                    if (badgeBackgrounds[i] != null) badgeBackgrounds[i].raycastTarget = false;
                }
            }
            ClearAll();
        }

        private void RelocateToTopRightCorner()
        {
            RectTransform rt = transform as RectTransform;
            if (rt != null)
            {
                rt.anchorMin = new Vector2(1f, 1f);
                rt.anchorMax = new Vector2(1f, 1f);
                rt.pivot = new Vector2(1f, 1f);
                rt.anchoredPosition = new Vector2(-24f, -64f);
                rt.sizeDelta = new Vector2(290f, 220f);
            }
            if (rowRoots != null)
            {
                for (int i = 0; i < rowRoots.Length; i++)
                {
                    RectTransform row = rowRoots[i];
                    if (row == null) continue;
                    row.anchorMin = new Vector2(1f, 1f);
                    row.anchorMax = new Vector2(1f, 1f);
                    row.pivot = new Vector2(1f, 1f);
                    row.sizeDelta = new Vector2(280f, 44f);
                }
            }
        }

        public void ClearAll()
        {
            _nextWriteIndex = 0;
            for (int i = 0; i < MaxSlots; i++)
            {
                _slotRemaining[i] = 0f;
                if (rowRoots != null && i < rowRoots.Length && rowRoots[i] != null)
                {
                    rowRoots[i].gameObject.SetActive(false);
                }
            }
        }

        public void PushPopup(string badgeGlyph, string valueText, Color accentColor)
        {
            if (rowRoots == null || rowRoots.Length == 0 || string.IsNullOrEmpty(valueText)) return;

            int cap = Math.Min(MaxSlots, rowRoots.Length);
            int slot = -1;
            for (int i = 0; i < cap; i++)
            {
                if (_slotRemaining[i] <= 0f)
                {
                    slot = i;
                    break;
                }
            }
            if (slot < 0)
            {
                slot = _nextWriteIndex % cap;
                _nextWriteIndex = (slot + 1) % cap;
            }

            _slotRemaining[slot] = _displayDuration;
            _slotAccent[slot] = accentColor;
            _slotBadgeColor[slot] = BadgeBgDark;

            if (rowRoots[slot] != null)
            {
                rowRoots[slot].gameObject.SetActive(true);
                rowRoots[slot].anchoredPosition = new Vector2(0f, GetBaseRowY(slot));
            }
            if (badgeBackgrounds != null && slot < badgeBackgrounds.Length && badgeBackgrounds[slot] != null)
            {
                badgeBackgrounds[slot].color = BadgeBgDark;
            }
            if (badgeGlyphTexts != null && slot < badgeGlyphTexts.Length && badgeGlyphTexts[slot] != null)
            {
                badgeGlyphTexts[slot].text = string.IsNullOrEmpty(badgeGlyph) ? "遗" : badgeGlyph;
                badgeGlyphTexts[slot].color = accentColor;
            }
            if (valueShadowTexts != null && slot < valueShadowTexts.Length && valueShadowTexts[slot] != null)
            {
                valueShadowTexts[slot].text = valueText;
                valueShadowTexts[slot].color = new Color(0.04f, 0.03f, 0.02f, 0.90f);
            }
            if (valueTexts != null && slot < valueTexts.Length && valueTexts[slot] != null)
            {
                valueTexts[slot].text = valueText;
                valueTexts[slot].color = accentColor;
            }
        }

        public void ShowFromStrike(StrikeResult result, ForgeEngine engine)
        {
            if (result == null) return;

            int pushed = 0;
            if (!string.IsNullOrEmpty(result.RelicTriggered))
            {
                string[] parts = result.RelicTriggered.Split(TriggerSeparators, StringSplitOptions.RemoveEmptyEntries);
                for (int i = 0; i < parts.Length && pushed < MaxSlots; i++)
                {
                    string entry = parts[i].Trim();
                    if (string.IsNullOrEmpty(entry)) continue;
                    string glyph; string valStr; Color accent;
                    ParseTriggerEntry(entry, out glyph, out valStr, out accent);
                    PushPopup(glyph, valStr, accent);
                    pushed++;
                }
            }

            if (pushed < MaxSlots && result.ChaliceTributeAdded > 0)
            {
                PushPopup("+", $"+{ForgeData.FormatGold(result.ChaliceTributeAdded)} G", GoldAccent);
                pushed++;
            }

            if (pushed < MaxSlots && result.AshGoldAdded > 0)
            {
                PushPopup("金", $"+{ForgeData.FormatGold(result.AshGoldAdded)} G", GoldAccent);
                pushed++;
            }

            if (pushed < MaxSlots && result.Outcome == StrikeOutcome.GreatSuccess)
            {
                PushPopup("大", ForgeUiText.GreatSuccessLabel, MultAccent);
            }
        }

        private static void ParseTriggerEntry(string entry, out string glyph, out string valueStr, out Color accent)
        {
            // Extract concise value token if present after colon (e.g., "双重绳结：连续成功，价值 ×1.15！" -> "×1.15")
            string detail = entry;
            int colon = entry.IndexOf('：');
            if (colon < 0) colon = entry.IndexOf(':');
            if (colon >= 0 && colon + 1 < entry.Length)
            {
                detail = entry.Substring(colon + 1).Trim().TrimEnd('！', '!');
            }

            if (detail.Contains("×") || detail.Contains("x") || detail.Contains("%"))
            {
                glyph = "❖";
                accent = MultAccent;
                valueStr = detail;
            }
            else if (detail.Contains("G"))
            {
                glyph = "◎";
                accent = GoldAccent;
                valueStr = detail;
            }
            else if (detail.Contains("级"))
            {
                glyph = "升";
                accent = LevelAccent;
                valueStr = detail;
            }
            else
            {
                glyph = "遗";
                accent = SpecialAccent;
                valueStr = detail;
            }
        }

        private float GetBaseRowY(int slot)
        {
            return -slot * _rowSpacing;
        }

        private void Update()
        {
            if (rowRoots == null) return;
            int cap = Math.Min(MaxSlots, rowRoots.Length);
            float dt = Time.deltaTime;

            for (int i = 0; i < cap; i++)
            {
                if (_slotRemaining[i] <= 0f) continue;

                _slotRemaining[i] -= dt;
                if (_slotRemaining[i] <= 0f)
                {
                    _slotRemaining[i] = 0f;
                    if (rowRoots[i] != null) rowRoots[i].gameObject.SetActive(false);
                    continue;
                }

                float elapsed = _displayDuration - _slotRemaining[i];
                float progress = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, _displayDuration));
                float alpha = _slotRemaining[i] < _fadeDuration
                    ? Mathf.Clamp01(_slotRemaining[i] / Mathf.Max(0.01f, _fadeDuration))
                    : 1f;

                if (rowRoots[i] != null)
                {
                    rowRoots[i].anchoredPosition = new Vector2(0f, GetBaseRowY(i) + progress * _floatRisePixels);
                }

                if (badgeBackgrounds != null && i < badgeBackgrounds.Length && badgeBackgrounds[i] != null)
                {
                    Color bc = _slotBadgeColor[i];
                    badgeBackgrounds[i].color = new Color(bc.r, bc.g, bc.b, bc.a * alpha);
                }
                if (badgeGlyphTexts != null && i < badgeGlyphTexts.Length && badgeGlyphTexts[i] != null)
                {
                    Color ac = _slotAccent[i];
                    badgeGlyphTexts[i].color = new Color(ac.r, ac.g, ac.b, alpha);
                }
                if (valueShadowTexts != null && i < valueShadowTexts.Length && valueShadowTexts[i] != null)
                {
                    valueShadowTexts[i].color = new Color(0.04f, 0.03f, 0.02f, 0.90f * alpha);
                }
                if (valueTexts != null && i < valueTexts.Length && valueTexts[i] != null)
                {
                    Color ac = _slotAccent[i];
                    valueTexts[i].color = new Color(ac.r, ac.g, ac.b, alpha);
                }
            }
        }
    }
}
