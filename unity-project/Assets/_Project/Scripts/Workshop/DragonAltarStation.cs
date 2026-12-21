using UnityEngine;
using UnityEngine.UI;
using ForgeTax.Core;

namespace ForgeTax.Workshop
{
    /// <summary>
    /// Controls the pitch-black iron bars with the angled (-7°) glowing red vertical-slit Dragon Eye,
    /// 3 jagged red dragon-rage claw scratch marks on the right carved stone pillar (Dragon Rage 0-3),
    /// hanging wooden tribute sign, and smooth lathe brass desk bell on the clean tribute altar.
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
            ApplyDragonEyeAngle();
            if (dragonEyeRenderer != null)
            {
                _eyeMat = dragonEyeRenderer.material;
            }
        }

        private void ApplyDragonEyeAngle()
        {
            if (dragonEyeRenderer != null)
            {
                var e = dragonEyeRenderer.transform.localEulerAngles;
                dragonEyeRenderer.transform.localEulerAngles = new Vector3(e.x, e.y, -7f);
            }
        }

        public void Refresh(ForgeEngine engine)
        {
            if (engine == null) return;
            _currentRage = engine.State.DragonRage;
            var sum = engine.GetAltarSummary();
            ApplyDragonEyeAngle();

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
                    mat.color = lit ? new Color(0.92f, 0.16f, 0.12f, 1f) : new Color(0.58f, 0.12f, 0.10f, 1f);
                    mat.EnableKeyword("_EMISSION");
                    // Keep the 3 jagged red claw scratches visible on the right stone pillar even at rage 0,
                    // intensifying brightly as dragon rage stacks 1..3.
                    mat.SetColor("_EmissionColor", lit ? new Color(1.0f, 0.14f, 0.08f) * 2.6f : new Color(0.45f, 0.06f, 0.04f) * 0.45f);
                }
            }

            if (dragonPupilTransform != null)
            {
                float slitWidth = Mathf.Lerp(0.24f, 0.08f, _currentRage / 3f);
                dragonPupilTransform.localScale = new Vector3(slitWidth, 0.88f, 1f);
            }
        }

        private void Update()
        {
            float pulseSpeed = 1.6f + _currentRage * 1.4f;
            float pulse = 0.78f + 0.22f * Mathf.Sin(Time.time * pulseSpeed);
            float intensity = (1.5f + _currentRage * 0.85f) * pulse;

            if (dragonEyeLight != null)
            {
                dragonEyeLight.intensity = intensity * 1.35f;
            }
            if (_eyeMat != null)
            {
                _eyeMat.EnableKeyword("_EMISSION");
                _eyeMat.SetColor("_EmissionColor", new Color(0.95f, 0.14f, 0.05f) * intensity);
            }
        }
    }
}
