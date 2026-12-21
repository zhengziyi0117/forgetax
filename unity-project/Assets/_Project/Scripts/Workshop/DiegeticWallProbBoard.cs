using UnityEngine;
using UnityEngine.UI;
using ForgeTax.Core;

namespace ForgeTax.Workshop
{
    /// <summary>
    /// Controls the 3D World-Space Canvas mounted on the stone wall directly behind the anvil:
    /// Live 破坏 / 损伤 / 维持 / 成功 / 大成功 percentages, sword level +N, value G,
    /// 10-pip 入神 charge bar, and Preheat shield indicator.
    /// </summary>
    public sealed class DiegeticWallProbBoard : MonoBehaviour
    {
        [Header("World-Space Text Fields")]
        public Text headerText;
        public Text destroyPctText;
        public Text damagePctText;
        public Text maintainPctText;
        public Text successPctText;
        public Text greatPctText;
        public Text statusBadgeText;
        public Text frenzyLabelText;

        [Header("10-Pip Frenzy Bar Images")]
        public Image[] frenzyPipImages;

        public void Refresh(ForgeEngine engine)
        {
            if (engine == null) return;
            var sw = engine.GetSelectedSword();
            var probs = engine.GetEffectiveTickets(sw);

            if (headerText != null)
            {
                if (sw == null)
                {
                    headerText.text = "剑架为空  ·  请摇铃进入次日";
                }
                else
                {
                    long val = engine.GetSwordValue(sw);
                    var form = sw.GetCurrentForm();
                    string formName = form != null && !string.IsNullOrEmpty(form.NameZh) ? form.NameZh : (form != null ? form.NameEn : ForgeData.GetSwordTierTitle(sw.Level));
                    headerText.text = $"{formName}  +{sw.Level}   |   {ForgeData.FormatGold(val)} G";
                }
            }

            if (destroyPctText != null) destroyPctText.text = $"破坏  {probs.DestroyPct:0.0}%";
            if (damagePctText != null) damagePctText.text = $"损伤  {probs.DamagePct:0.0}%";
            if (maintainPctText != null) maintainPctText.text = $"维持  {probs.MaintainPct:0.0}%";
            if (successPctText != null) successPctText.text = $"成功  {probs.SuccessPct:0.0}%";
            if (greatPctText != null) greatPctText.text = $"大成功  {probs.GreatSuccessPct:0.0}%";

            if (statusBadgeText != null)
            {
                if (sw == null)
                {
                    statusBadgeText.text = "";
                }
                else if (engine.IsFrenzyActiveOn(sw))
                {
                    statusBadgeText.text = $"【入神狂敲中 {engine.State.Frenzy.TimeLeft:0.0}s · 破坏率 0%】";
                    statusBadgeText.color = new Color(1f, 0.86f, 0.22f);
                }
                else if (sw.PreheatLeft > 0)
                {
                    statusBadgeText.text = $"【熔炉预热护盾：剩余 {sw.PreheatLeft} 锤免碎】";
                    statusBadgeText.color = new Color(1f, 0.52f, 0.16f);
                }
                else if (sw.Strikes == 0)
                {
                    statusBadgeText.text = "按 [F] 熔炉预热（前3锤免碎）  |  按 [空格/左键] 落锤锻造";
                    statusBadgeText.color = new Color(0.78f, 0.82f, 0.88f);
                }
                else
                {
                    statusBadgeText.text = $"已锻打 {sw.Strikes} 锤  ·  按 [空格/左键] 继续锻打";
                    statusBadgeText.color = new Color(0.75f, 0.78f, 0.82f);
                }
            }

            int reqPips = engine.GetFrenzyRequiredPips();
            int curPips = sw != null ? sw.FrenzyPips : 0;
            bool inFrenzy = engine.IsFrenzyActiveOn(sw);

            if (frenzyLabelText != null)
            {
                frenzyLabelText.text = inFrenzy
                    ? $"入神狂敲：{engine.State.Frenzy.TimeLeft:0.0}s"
                    : $"入神充能：{curPips} / {reqPips}";
            }

            if (frenzyPipImages != null)
            {
                for (int i = 0; i < frenzyPipImages.Length; i++)
                {
                    if (frenzyPipImages[i] == null) continue;
                    bool visible = i < reqPips;
                    frenzyPipImages[i].gameObject.SetActive(visible);
                    if (!visible) continue;

                    if (inFrenzy)
                    {
                        frenzyPipImages[i].color = new Color(1f, 0.86f, 0.22f);
                    }
                    else if (i < curPips)
                    {
                        frenzyPipImages[i].color = new Color(0.98f, 0.55f, 0.14f);
                    }
                    else
                    {
                        frenzyPipImages[i].color = new Color(0.18f, 0.18f, 0.22f);
                    }
                }
            }
        }
    }
}
