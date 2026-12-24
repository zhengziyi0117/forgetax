using System;
using UnityEngine;
using UnityEngine.UI;
using ForgeTax.Core;
using ForgeTax.UI;

namespace ForgeTax.Workshop
{
    /// <summary>
    /// Controls the 3D World-Space Canvas mounted on the dark forge stone wall directly behind the anvil:
    /// Full Steam ForgeTax ft-2 / ft-5 layout:
    /// - Sword form name + +Level + TRIBUTE VALUE + formatted gold (e.g. 92,264 G)
    /// - GREAT +2 badge & exact bonus sub-line (+X G · 2.5x using Round(tribute - tribute / greatMult))
    /// - Frenzy charge bar (N / 10 + 10 pips) + glowing green FRENZY label + timer when active
    /// - 5 color-coded odds columns (破坏 / 损伤 / 维持 / 成功 / 大成功)
    /// - Dynamic 5-segment proportional horizontal color bar
    /// </summary>
    public sealed class DiegeticWallProbBoard : MonoBehaviour
    {
        [Header("ft-2 / ft-5 Header & Value Fields")]
        public Text headerText;
        public Text swordNameText;
        public Text swordLevelText;
        public Text tributeHeaderText;
        public Text tributeValueText;
        public Text greatBadgeText;
        public Text greatBonusText;

        [Header("5-Column Color-Coded Odds")]
        public Text destroyPctText;
        public Text damagePctText;
        public Text maintainPctText;
        public Text successPctText;
        public Text greatPctText;

        [Header("5-Segment Proportional Color Bar")]
        public RectTransform probBarContainer;
        public Image[] probBarSegments;

        [Header("Status & 10-Pip Frenzy Bar")]
        public Text statusBadgeText;
        public Text frenzyBannerText;
        public Text frenzyLabelText;
        public Image[] frenzyPipImages;

        private static readonly Color ColDestroy = new Color(1.00f, 0.42f, 0.36f, 1f);  // #ff6a5c
        private static readonly Color ColDamage = new Color(1.00f, 0.66f, 0.32f, 1f);   // #ffa852
        private static readonly Color ColMaintain = new Color(0.62f, 0.90f, 0.49f, 1f); // #9ee67e
        private static readonly Color ColSuccess = new Color(0.48f, 0.83f, 1.00f, 1f);  // #7ad4ff
        private static readonly Color ColGreat = new Color(1.00f, 0.85f, 0.36f, 1f);    // #ffd95c
        private static readonly Color[] BarColors = { ColDestroy, ColDamage, ColMaintain, ColSuccess, ColGreat };
        private static readonly float[] BarWeights = new float[5];
        private Image[] _frenzyPipBorderImages;
        private ForgeEngine _lastEngine;
        private bool _frenzyUrgent;

        private void Awake()
        {
            ForgeFontProvider.ApplyFontToHierarchy(gameObject, true);
            if (frenzyPipImages != null)
            {
                _frenzyPipBorderImages = new Image[frenzyPipImages.Length];
                for (int i = 0; i < frenzyPipImages.Length; i++)
                {
                    if (frenzyPipImages[i] == null) continue;
                    Transform border = frenzyPipImages[i].transform.parent;
                    if (border != null && border.name.StartsWith("FrenzyPipBorder_"))
                    {
                        _frenzyPipBorderImages[i] = border.GetComponent<Image>();
                    }
                }
            }
        }

        public void Refresh(ForgeEngine engine)
        {
            if (engine == null) return;
            _lastEngine = engine;
            var sw = engine.GetSelectedSword();
            var probs = engine.GetEffectiveTickets(sw);

            long val = sw != null ? engine.GetSwordValue(sw) : 0L;
            string formName = "当前没有剑";
            if (sw != null)
            {
                var form = sw.GetCurrentForm();
                formName = form != null && !string.IsNullOrEmpty(form.NameZh)
                    ? form.NameZh
                    : (form != null ? form.NameEn : ForgeData.GetSwordTierTitle(sw.Level));
            }

            if (headerText != null)
            {
                headerText.text = sw == null
                    ? "当前没有剑  ·  请敲钟进入次日"
                    : $"{formName}  +{sw.Level}   |   {ForgeData.FormatGold(val)} G";
            }

            if (swordNameText != null)
            {
                swordNameText.text = sw == null ? "当前没有剑" : formName;
            }
            if (swordLevelText != null)
            {
                swordLevelText.text = sw == null ? "" : $"+{sw.Level}";
            }
            if (tributeHeaderText != null)
            {
                tributeHeaderText.text = "上贡价值";
            }
            if (tributeValueText != null)
            {
                tributeValueText.text = sw == null ? "0 G" : $"{ForgeData.FormatGold(val)} G";
            }

            double greatMult = ForgeData.GreatSuccessMult; // 2.5x
            long greatBonus = sw != null && val > 0
                ? (long)Math.Round(val - val / greatMult)
                : 0L;
            if (greatBadgeText != null)
            {
                greatBadgeText.text = sw != null ? "大成功 +2" : string.Empty;
            }
            if (greatBonusText != null)
            {
                greatBonusText.text = sw != null && greatBonus > 0
                    ? $"+{ForgeData.FormatGold(greatBonus)} G  ·  大成功 ×{greatMult:0.0}"
                    : string.Empty;
            }

            if (destroyPctText != null) { destroyPctText.text = $"破坏\n{probs.DestroyPct:0.0}%"; destroyPctText.color = ColDestroy; }
            if (damagePctText != null) { damagePctText.text = $"损伤\n{probs.DamagePct:0.0}%"; damagePctText.color = ColDamage; }
            if (maintainPctText != null) { maintainPctText.text = $"维持\n{probs.MaintainPct:0.0}%"; maintainPctText.color = ColMaintain; }
            if (successPctText != null) { successPctText.text = $"成功\n{probs.SuccessPct:0.0}%"; successPctText.color = ColSuccess; }
            if (greatPctText != null) { greatPctText.text = $"大成功\n{probs.GreatSuccessPct:0.0}%"; greatPctText.color = ColGreat; }

            UpdateProportionalBar(probs);

            int reqPips = engine.GetFrenzyRequiredPips();
            int curPips = sw != null ? sw.FrenzyPips : 0;
            bool inFrenzy = engine.IsFrenzyActiveOn(sw);
            float timeLeft = inFrenzy ? (float)engine.State.Frenzy.TimeLeft : 0f;
            float totalDur = inFrenzy ? Mathf.Max(0.5f, engine.GetFrenzyDuration()) : 1f;
            float frenzyFrac = inFrenzy ? Mathf.Clamp01(timeLeft / totalDur) : 0f;
            int litFrenzyPips = inFrenzy ? Mathf.Clamp(Mathf.CeilToInt(frenzyFrac * reqPips), 0, reqPips) : 0;
            _frenzyUrgent = inFrenzy && timeLeft <= 1.25f;

            float pulse = _frenzyUrgent ? (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 20f)) : 0f;
            Color urgentCol = Color.Lerp(new Color(1.00f, 0.72f, 0.28f, 1f), new Color(1.00f, 0.35f, 0.31f, 1f), pulse);
            Color frenzyStateCol = _frenzyUrgent ? urgentCol : new Color(0.50f, 0.96f, 0.66f, 1f);

            if (frenzyBannerText != null)
            {
                frenzyBannerText.gameObject.SetActive(inFrenzy);
                frenzyBannerText.text = _frenzyUrgent ? "即将结束" : "入神";
                frenzyBannerText.color = frenzyStateCol;
            }

            if (frenzyLabelText != null)
            {
                if (inFrenzy)
                {
                    frenzyLabelText.text = $"{ForgeUiText.FormatSecondsLeft(engine.State.Frenzy.TimeLeft)}  ·  {litFrenzyPips} / {reqPips}";
                    frenzyLabelText.color = frenzyStateCol;
                }
                else
                {
                    frenzyLabelText.text = $"{curPips} / {reqPips}";
                    frenzyLabelText.color = new Color(1.0f, 0.88f, 0.56f, 1f);
                }
            }

            if (statusBadgeText != null)
            {
                if (sw == null)
                {
                    statusBadgeText.text = "";
                }
                else if (inFrenzy)
                {
                    statusBadgeText.text = _frenzyUrgent
                        ? $"【⚠ 入神即将结束 {ForgeUiText.FormatSecondsLeft(engine.State.Frenzy.TimeLeft)} · 注意收锤】"
                        : $"【入神·连续锻造中 {ForgeUiText.FormatSecondsLeft(engine.State.Frenzy.TimeLeft)} · 破坏率 0.0%】";
                    statusBadgeText.color = frenzyStateCol;
                }
                else if (sw.PreheatLeft > 0)
                {
                    statusBadgeText.text = $"【熔炉预热护盾：剩余 {sw.PreheatLeft} 锤免碎】";
                    statusBadgeText.color = new Color(1f, 0.56f, 0.20f, 1f);
                }
                else
                {
                    statusBadgeText.text = string.Empty;
                }
            }

            if (frenzyPipImages != null)
            {
                for (int i = 0; i < frenzyPipImages.Length; i++)
                {
                    if (frenzyPipImages[i] == null) continue;
                    bool withinReq = i < reqPips;
                    frenzyPipImages[i].gameObject.SetActive(withinReq);
                    bool filled = inFrenzy ? (i < litFrenzyPips) : (i < curPips);
                    if (inFrenzy)
                    {
                        frenzyPipImages[i].color = filled
                            ? (_frenzyUrgent ? urgentCol : new Color(0.45f, 0.96f, 0.64f, 1f))
                            : new Color(0.28f, 0.22f, 0.16f, 0.85f);
                    }
                    else
                    {
                        frenzyPipImages[i].color = filled
                            ? new Color(1.00f, 0.62f, 0.23f, 1f)
                            : new Color(0.50f, 0.37f, 0.17f, 0.96f); // clearly visible dim-amber empty slot
                    }
                    if (_frenzyPipBorderImages != null && i < _frenzyPipBorderImages.Length && _frenzyPipBorderImages[i] != null)
                    {
                        _frenzyPipBorderImages[i].color = filled
                            ? (_frenzyUrgent ? urgentCol : new Color(1.0f, 0.84f, 0.40f, 1f))
                            : new Color(0.82f, 0.62f, 0.28f, 0.95f);
                    }
                }
            }
        }

        private void Update()
        {
            if (!_frenzyUrgent || _lastEngine == null || _lastEngine.State == null || !_lastEngine.State.Frenzy.Active)
                return;

            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 20f);
            Color urgentCol = Color.Lerp(new Color(1.00f, 0.72f, 0.28f, 1f), new Color(1.00f, 0.35f, 0.31f, 1f), pulse);
            if (frenzyBannerText != null) frenzyBannerText.color = urgentCol;
            if (frenzyLabelText != null) frenzyLabelText.color = urgentCol;
            if (statusBadgeText != null) statusBadgeText.color = urgentCol;
            if (frenzyPipImages != null)
            {
                int reqPips = _lastEngine.GetFrenzyRequiredPips();
                float totalDur = Mathf.Max(0.5f, _lastEngine.GetFrenzyDuration());
                int lit = Mathf.Clamp(Mathf.CeilToInt(Mathf.Clamp01((float)_lastEngine.State.Frenzy.TimeLeft / totalDur) * reqPips), 0, reqPips);
                for (int i = 0; i < frenzyPipImages.Length && i < lit; i++)
                {
                    if (frenzyPipImages[i] != null) frenzyPipImages[i].color = urgentCol;
                }
            }
        }

        private void UpdateProportionalBar(EffectiveProbabilities probs)
        {
            if (probBarSegments == null || probBarSegments.Length < 5) return;

            BarWeights[0] = Mathf.Max(0f, (float)(probs.DestroyPct / 100.0));
            BarWeights[1] = Mathf.Max(0f, (float)(probs.DamagePct / 100.0));
            BarWeights[2] = Mathf.Max(0f, (float)(probs.MaintainPct / 100.0));
            BarWeights[3] = Mathf.Max(0f, (float)(probs.SuccessPct / 100.0));
            BarWeights[4] = Mathf.Max(0f, (float)(probs.GreatSuccessPct / 100.0));

            float sum = BarWeights[0] + BarWeights[1] + BarWeights[2] + BarWeights[3] + BarWeights[4];
            if (sum <= 0.0001f) sum = 1f;

            float cursor = 0f;
            for (int i = 0; i < 5; i++)
            {
                Image seg = probBarSegments[i];
                if (seg == null) continue;
                float frac = BarWeights[i] / sum;
                float next = (i == 4) ? 1f : Mathf.Clamp01(cursor + frac);
                seg.color = BarColors[i];
                RectTransform rt = seg.rectTransform;
                if (rt != null)
                {
                    rt.anchorMin = new Vector2(cursor, 0f);
                    rt.anchorMax = new Vector2(next, 1f);
                    rt.offsetMin = Vector2.zero;
                    rt.offsetMax = Vector2.zero;
                }
                seg.gameObject.SetActive(frac > 0.0005f);
                cursor = next;
            }
        }
    }
}
