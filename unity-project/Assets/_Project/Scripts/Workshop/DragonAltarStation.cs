using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using ForgeTax.Core;

namespace ForgeTax.Workshop
{
    /// <summary>
    /// Controls the pitch-black iron bars with the angled (-7°) glowing red vertical-slit Dragon Eye,
    /// 3 jagged red dragon-rage claw scratch marks on the right carved stone pillar (Dragon Rage 0-3),
    /// hanging wooden tribute sign, smooth lathe brass desk bell, and physical sword resting on the altar counter.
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
        private int _lastAppliedRage = -1;
        private Material _eyeMat;
        private Material _altarSwordMat;
        private MaterialPropertyBlock _clawBlock;
        private SpriteRenderer _altarSwordRenderer;
        private string _altarSwordFormId;
        private readonly Dictionary<string, Sprite> _altarSpriteCache = new Dictionary<string, Sprite>();

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        private void Awake()
        {
            _clawBlock = new MaterialPropertyBlock();
            ApplyDragonEyeAngle();
            if (dragonEyeRenderer != null)
            {
                _eyeMat = dragonEyeRenderer.material;
            }
        }

        private void OnDestroy()
        {
            if (_eyeMat != null)
            {
                Destroy(_eyeMat);
                _eyeMat = null;
            }
            if (_altarSwordMat != null)
            {
                Destroy(_altarSwordMat);
                _altarSwordMat = null;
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

        public void SetAltarSwordVisual(Sword sword, bool visible)
        {
            if (_altarSwordRenderer == null)
            {
                Transform table = transform.Find("AltarTable");
                Transform parent = table != null ? table : transform;
                GameObject go = new GameObject("AltarSwordVisual");
                go.transform.SetParent(parent, false);
                // Rest flat on top of the altar wooden counter beside the brass bell
                go.transform.localPosition = table != null
                    ? new Vector3(-0.18f, 0.56f, 0.02f)
                    : new Vector3(-0.18f, 1.04f, 0.35f);
                go.transform.localEulerAngles = new Vector3(88f, 0f, -90f);
                go.transform.localScale = Vector3.one * 0.42f;
                _altarSwordRenderer = go.AddComponent<SpriteRenderer>();
                _altarSwordRenderer.sortingOrder = 6;
                Shader sh = Shader.Find("Sprites/Default");
                if (sh != null)
                {
                    _altarSwordMat = new Material(sh);
                    _altarSwordRenderer.sharedMaterial = _altarSwordMat;
                }
            }

            bool show = visible && sword != null;
            _altarSwordRenderer.gameObject.SetActive(show);
            if (!show) return;

            var form = sword.GetCurrentForm();
            string formId = form != null ? form.Id : "worn_sword";
            if (_altarSwordFormId != formId || _altarSwordRenderer.sprite == null)
            {
                Sprite spr;
                if (!_altarSpriteCache.TryGetValue(formId, out spr) || spr == null)
                {
                    spr = Resources.Load<Sprite>("Swords/" + formId);
                    if (spr == null)
                    {
                        Texture2D tex = Resources.Load<Texture2D>("Swords/" + formId) ?? Resources.Load<Texture2D>("Swords/worn_sword");
                        if (tex != null)
                        {
                            tex.filterMode = FilterMode.Bilinear;
                            spr = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 256f);
                        }
                    }
                    if (spr != null) _altarSpriteCache[formId] = spr;
                }
                if (spr != null)
                {
                    _altarSwordRenderer.sprite = spr;
                    _altarSwordFormId = formId;
                }
            }
        }

        public void Refresh(ForgeEngine engine)
        {
            if (engine == null) return;
            _currentRage = engine.State.DragonRage;
            var sum = engine.GetAltarSummary();
            ApplyDragonEyeAngle();

            Sword altarSword = engine.State.Swords.Find(s => s.OnAltar);
            SetAltarSwordVisual(altarSword, altarSword != null);

            if (tributeSignText != null)
            {
                tributeSignText.text = $"今日巨龙贡额\n{ForgeData.FormatGold(sum.Target)} G";
            }

            if (altarStatusText != null)
            {
                string metStr = sum.Met ? "<color=#4ade80>已达标 · 可摇铃</color>" : $"<color=#f87171>还差 {ForgeData.FormatGold(sum.Shortfall)} G</color>";
                altarStatusText.text = $"贡台剑值：{ForgeData.FormatGold(sum.TotalTribute)} G ({sum.AltarCount}把)\n{metStr}\n预计金币：+{ForgeData.FormatGold(sum.GoldReward)} G";
            }

            if (clawMarkRenderers != null && _lastAppliedRage != _currentRage)
            {
                _lastAppliedRage = _currentRage;
                if (_clawBlock == null) _clawBlock = new MaterialPropertyBlock();
                for (int i = 0; i < clawMarkRenderers.Length; i++)
                {
                    Renderer r = clawMarkRenderers[i];
                    if (r == null) continue;
                    bool lit = i < _currentRage;
                    Color baseCol = lit ? new Color(0.92f, 0.16f, 0.12f, 1f) : new Color(0.58f, 0.12f, 0.10f, 1f);
                    Color emitCol = lit ? new Color(1.0f, 0.14f, 0.08f) * 2.6f : new Color(0.45f, 0.06f, 0.04f) * 0.45f;
                    Material shared = r.sharedMaterial;
                    if (shared != null && shared.HasProperty(EmissionColorId))
                    {
                        shared.EnableKeyword("_EMISSION");
                    }
                    r.GetPropertyBlock(_clawBlock);
                    _clawBlock.SetColor(BaseColorId, baseCol);
                    _clawBlock.SetColor(ColorId, baseCol);
                    _clawBlock.SetColor(EmissionColorId, emitCol);
                    r.SetPropertyBlock(_clawBlock);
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
