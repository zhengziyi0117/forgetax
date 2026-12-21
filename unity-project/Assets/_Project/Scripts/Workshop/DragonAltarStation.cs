using UnityEngine;
using UnityEngine.UI;
using ForgeTax.Core;

namespace ForgeTax.Workshop
{
    /// <summary>
    /// Controls the pitch-black iron bars with the single glowing red vertical-slit Dragon Eye,
    /// 3 glowing red claw marks (Dragon Rage 0-3), hanging wooden tribute sign, and clickable brass desk bell.
    /// </summary>
    public sealed class DragonAltarStation : MonoBehaviour
    {
        [Header("Dragon Eye & Rage Visuals")]
        public Renderer dragonEyeRenderer;
        public Light dragonEyeLight;
        public Transform dragonPupilTransform;
        public Renderer[] clawMarkRenderers;

        [Header("Hanging Wooden Tribute Sign")]
        public Text tributeSignText;
        public Text altarStatusText;

        private int _currentRage;
        private Material _eyeMat;

        private void Awake()
        {
            if (dragonEyeRenderer != null) _eyeMat = dragonEyeRenderer.material;
        }

        public void Refresh(ForgeEngine engine)
        {
            if (engine == null) return;
            _currentRage = engine.State.DragonRage;
            var sum = engine.GetAltarSummary();

            if (tributeSignText != null)
            {
                tributeSignText.text = $"今日巨龙贡额\n{ForgeData.FormatGold(sum.Target)} G";
            }

            if (altarStatusText != null)
            {
                string metStr = sum.Met ? "<color=#4ade80>已达标 · 可摇铃</color>" : $"<color=#f87171>还差 {ForgeData.FormatGold(sum.Shortfall)} G</color>";
                altarStatusText.text = $"贡台剑值：{ForgeData.FormatGold(sum.TotalTribute)} G ({sum.AltarCount}把)\n{metStr}\n预计金币：+{ForgeData.FormatGold(sum.GoldReward)} G";
            }

            if (clawMarkRenderers != null)
            {
                for (int i = 0; i < clawMarkRenderers.Length; i++)
                {
                    if (clawMarkRenderers[i] == null) continue;
                    bool lit = i < _currentRage;
                    var mat = clawMarkRenderers[i].material;
                    mat.EnableKeyword("_EMISSION");
                    mat.SetColor("_EmissionColor", lit ? new Color(1.0f, 0.12f, 0.08f) * 3.0f : Color.black);
                }
            }

            if (dragonPupilTransform != null)
            {
                float slitWidth = Mathf.Lerp(0.28f, 0.08f, _currentRage / 3f);
                dragonPupilTransform.localScale = new Vector3(slitWidth, 0.85f, 1f);
            }
        }

        private void Update()
        {
            float pulseSpeed = 1.6f + _currentRage * 1.4f;
            float pulse = 0.75f + 0.25f * Mathf.Sin(Time.time * pulseSpeed);
            float intensity = (1.6f + _currentRage * 0.9f) * pulse;

            if (dragonEyeLight != null)
            {
                dragonEyeLight.intensity = intensity * 1.5f;
            }
            if (_eyeMat != null)
            {
                _eyeMat.EnableKeyword("_EMISSION");
                _eyeMat.SetColor("_EmissionColor", new Color(1f, 0.08f, 0.05f) * intensity);
            }
        }
    }
}
