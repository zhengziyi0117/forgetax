using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using ForgeTax.Core;
using ForgeTax.VFX;

namespace ForgeTax.Workshop
{
    /// <summary>
    /// Controls the pitch-black iron bars with the angled (-7 deg) glowing red vertical-slit Dragon Eye,
    /// 3 jagged red dragon-rage claw scratch marks on the right carved stone pillar (Dragon Rage 0-3),
    /// hanging wooden tribute sign, smooth lathe brass desk bell, unscaled 3D physical sword(s) on the altar,
    /// and the 3D Dragon Claw Rig + coin burst used during the ~3-second tribute bell cutscene.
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

        [Header("3D Physical Altar Sword Mount (Unscaled)")]
        public Transform altarSwordMount;
        public GameObject[] altarSwordObjects;

        [Header("3D Dragon Claw Cutscene Rig")]
        public Transform dragonClawRig;
        public Transform[] clawFingerPivots;
        public Transform tributeBellTransform;
        public Transform ironBarsPivot;
        public Light dragonCageRimLight;
        public Light altarSwordAccentLight;

        private int _currentRage;
        private int _lastAppliedRage = -1;
        private Material _eyeMat;
        private MaterialPropertyBlock _clawBlock;
        private readonly List<Sword> _altarSwordsScratch = new List<Sword>(4);
        private string[] _altarFormIds;
        private GameObject[] _altarDynamicModels;
        private Renderer[][] _altarDynamicRenderers;
        private MaterialPropertyBlock _altarSwordMpb;

        private Vector3 _mountRestPos;
        private Vector3 _mountRestScale = Vector3.one;
        private Vector3 _clawRestPos;
        private Vector3 _bellRestPos;
        private Vector3 _pupilRestPos;
        private Vector3 _barsRestPos;
        private bool _restCaptured;
        private Quaternion[] _fingerRestRot;
        private Quaternion[][] _jointRestRot;

        private bool _cutsceneActive;
        private bool _cutscenePassed;
        private float _cutsceneEyeColorBlend; // 0 = base crimson, +1 = warm gold, -1 = bright anger flare
        private ParticleSystem _coinBurst;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        public int VisibleAltarSwordCount
        {
            get
            {
                if (altarSwordObjects == null) return 0;
                int count = 0;
                for (int i = 0; i < altarSwordObjects.Length; i++)
                {
                    if (altarSwordObjects[i] != null && altarSwordObjects[i].activeSelf) count++;
                }
                return count;
            }
        }

        public bool IsClawExtended => dragonClawRig != null && dragonClawRig.gameObject.activeSelf && dragonClawRig.localPosition.z < 0.05f;

        private void Awake()
        {
            _clawBlock = new MaterialPropertyBlock();
            CaptureRestTransforms();
            ApplyDragonEyeAngle();
            if (dragonEyeRenderer != null)
            {
                _eyeMat = dragonEyeRenderer.material;
            }
            if (dragonClawRig != null)
            {
                dragonClawRig.gameObject.SetActive(false);
            }
        }

        private void CaptureRestTransforms()
        {
            if (_restCaptured) return;
            _restCaptured = true;
            if (altarSwordMount != null)
            {
                _mountRestPos = altarSwordMount.localPosition;
                _mountRestScale = altarSwordMount.localScale;
            }
            if (dragonClawRig != null) _clawRestPos = dragonClawRig.localPosition;
            if (tributeBellTransform != null) _bellRestPos = tributeBellTransform.localPosition;
            if (dragonPupilTransform != null) _pupilRestPos = dragonPupilTransform.localPosition;
            if (ironBarsPivot != null) _barsRestPos = ironBarsPivot.localPosition;
            if (clawFingerPivots != null)
            {
                _fingerRestRot = new Quaternion[clawFingerPivots.Length];
                _jointRestRot = new Quaternion[clawFingerPivots.Length][];
                for (int i = 0; i < clawFingerPivots.Length; i++)
                {
                    if (clawFingerPivots[i] == null) { _fingerRestRot[i] = Quaternion.identity; _jointRestRot[i] = new Quaternion[0]; continue; }
                    _fingerRestRot[i] = clawFingerPivots[i].localRotation;
                    var joints = new System.Collections.Generic.List<Quaternion>();
                    foreach (Transform c in clawFingerPivots[i].GetComponentsInChildren<Transform>(true))
                    {
                        if (c.name.Contains("_Joint") || c.name.StartsWith("TalonPivot_")) joints.Add(c.localRotation);
                    }
                    _jointRestRot[i] = joints.ToArray();
                }
            }
        }

        private void OnDestroy()
        {
            if (_eyeMat != null)
            {
                Destroy(_eyeMat);
                _eyeMat = null;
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
            SetAltarSwordCount(visible && sword != null ? 1 : 0);
        }

        public void SetAltarSwordCount(int count)
        {
            if (altarSwordObjects == null) return;
            int clamped = Mathf.Clamp(count, 0, altarSwordObjects.Length);
            for (int i = 0; i < altarSwordObjects.Length; i++)
            {
                if (altarSwordObjects[i] != null)
                {
                    altarSwordObjects[i].SetActive(i < clamped);
                }
            }
        }

        public void BeginCutsceneOverride(int altarSwordCount, bool passed)
        {
            CaptureRestTransforms();
            _cutsceneActive = true;
            _cutscenePassed = passed;
            _cutsceneEyeColorBlend = 0f;
            SetAltarSwordCount(Mathf.Max(0, altarSwordCount));
            if (altarSwordMount != null)
            {
                altarSwordMount.localPosition = _mountRestPos;
                altarSwordMount.localScale = _mountRestScale;
            }
            if (dragonClawRig != null)
            {
                dragonClawRig.gameObject.SetActive(true);
                dragonClawRig.localPosition = _clawRestPos;
            }
        }

        /// <summary>
        /// Deterministically poses the dragon claw, altar swords, bell, bars, and dragon eye
        /// at timeSec (0.0..2.5s) of the tribute cutscene. Used both at runtime and for deterministic captures.
        /// </summary>
        public void ApplyCutscenePose(float timeSec, bool passed, int swordCount)
        {
            CaptureRestTransforms();
            _cutsceneActive = true;
            _cutscenePassed = passed;

            // 1. Bell press & rebound (0.00..0.28s)
            if (tributeBellTransform != null)
            {
                float bellDip = timeSec < 0.28f ? Mathf.Sin((timeSec / 0.28f) * Mathf.PI) * -0.045f : 0f;
                tributeBellTransform.localPosition = _bellRestPos + new Vector3(0f, bellDip, 0f);
            }

            // 2. Dragon eye focus downward toward the altar (0.18..2.20s)
            if (dragonPupilTransform != null)
            {
                float focusT = timeSec < 0.18f ? 0f
                    : (timeSec < 0.42f ? Mathf.SmoothStep(0f, 1f, (timeSec - 0.18f) / 0.24f)
                    : (timeSec < 2.10f ? 1f : Mathf.SmoothStep(1f, 0f, (timeSec - 2.10f) / 0.30f)));
                dragonPupilTransform.localPosition = _pupilRestPos + new Vector3(0f, -0.075f * focusT, 0f);
                float slit = Mathf.Lerp(Mathf.Lerp(0.24f, 0.08f, _currentRage / 3f), passed ? 0.16f : 0.06f, focusT);
                dragonPupilTransform.localScale = new Vector3(slit, 0.90f, 1f);
            }

            // 3. Dragon Claw reach through iron bars -> grasp -> drag swords back (0.40..1.48s)
            Vector3 extendedPos = new Vector3(_clawRestPos.x, 1.20f, -0.62f);
            float fingerCurl = 0f;
            bool showClaw = timeSec >= 0.36f && timeSec <= 1.58f;

            if (dragonClawRig != null)
            {
                dragonClawRig.gameObject.SetActive(showClaw);
                if (timeSec < 0.40f)
                {
                    dragonClawRig.localPosition = _clawRestPos;
                    fingerCurl = -24f;
                }
                else if (timeSec < 0.92f)
                {
                    float u = Mathf.SmoothStep(0f, 1f, (timeSec - 0.40f) / 0.52f);
                    Vector3 p = Vector3.Lerp(_clawRestPos, extendedPos, u);
                    p.y += Mathf.Sin(u * Mathf.PI) * 0.09f;
                    dragonClawRig.localPosition = p;
                    fingerCurl = Mathf.Lerp(-12f, -30f, u); // spread talons wide over sword
                }
                else if (timeSec < 1.08f)
                {
                    float u = Mathf.SmoothStep(0f, 1f, (timeSec - 0.92f) / 0.16f);
                    dragonClawRig.localPosition = extendedPos + new Vector3(0f, -0.045f * u, 0f);
                    fingerCurl = Mathf.Lerp(-30f, 26f, u); // clench around sword
                }
                else if (timeSec < 1.48f)
                {
                    float u = Mathf.SmoothStep(0f, 1f, (timeSec - 1.08f) / 0.40f);
                    Vector3 p = Vector3.Lerp(extendedPos + new Vector3(0f, -0.045f, 0f), _clawRestPos, u);
                    dragonClawRig.localPosition = p;
                    fingerCurl = 26f;
                }
                else
                {
                    dragonClawRig.localPosition = _clawRestPos;
                    fingerCurl = 0f;
                }
            }

            // fingerCurl: negative = spread open, positive = clench. Applied relative to the sculpted rest pose.
            float openSpread = Mathf.Max(0f, -fingerCurl) / 30f;
            float clench = Mathf.Max(0f, fingerCurl) / 26f;
            if (clawFingerPivots != null)
            {
                for (int i = 0; i < clawFingerPivots.Length; i++)
                {
                    Transform fp = clawFingerPivots[i];
                    if (fp == null) continue;
                    Quaternion rest = (_fingerRestRot != null && i < _fingerRestRot.Length) ? _fingerRestRot[i] : fp.localRotation;
                    float spreadDir = (i < clawFingerPivots.Length * 0.5f) ? -1f : 1f;
                    fp.localRotation = rest * Quaternion.Euler(-16f * openSpread + 6f * clench, spreadDir * 9f * openSpread, 0f);
                    int ji = 0;
                    foreach (Transform c in fp.GetComponentsInChildren<Transform>(true))
                    {
                        if (!(c.name.Contains("_Joint") || c.name.StartsWith("TalonPivot_"))) continue;
                        Quaternion jr = (_jointRestRot != null && i < _jointRestRot.Length && ji < _jointRestRot[i].Length) ? _jointRestRot[i][ji] : c.localRotation;
                        c.localRotation = jr * Quaternion.Euler(-10f * openSpread + 20f * clench, 0f, 0f);
                        ji++;
                    }
                }
            }

            // Warm crimson-amber cage rim light: ramps in as the claw emerges, peaks during the grab, fades after reaction.
            if (dragonCageRimLight != null)
            {
                float rimT = timeSec < 0.36f ? 0f
                    : (timeSec < 0.70f ? Mathf.SmoothStep(0f, 1f, (timeSec - 0.36f) / 0.34f)
                    : (timeSec < 1.60f ? 1f : (timeSec < 2.15f ? Mathf.SmoothStep(1f, 0.35f, (timeSec - 1.60f) / 0.55f) : 0f)));
                dragonCageRimLight.intensity = 2.4f * rimT;
                dragonCageRimLight.enabled = rimT > 0.001f;
            }

            // Subtle iron bar rattle while claw passes through bars
            if (ironBarsPivot != null)
            {
                bool rattling = timeSec >= 0.44f && timeSec <= 1.45f;
                if (rattling)
                {
                    float amp = 0.008f;
                    ironBarsPivot.localPosition = _barsRestPos + new Vector3(Mathf.Sin(timeSec * 65f) * amp, 0f, Mathf.Cos(timeSec * 52f) * amp * 0.5f);
                }
                else
                {
                    ironBarsPivot.localPosition = _barsRestPos;
                }
            }

            // 4. Altar 3D swords stay on table until grasped, then drag into the pitch-black cage
            if (altarSwordMount != null)
            {
                if (timeSec < 1.08f)
                {
                    SetAltarSwordCount(swordCount);
                    altarSwordMount.localPosition = _mountRestPos;
                    altarSwordMount.localScale = _mountRestScale;
                }
                else if (timeSec < 1.48f)
                {
                    SetAltarSwordCount(swordCount);
                    float u = Mathf.SmoothStep(0f, 1f, (timeSec - 1.08f) / 0.40f);
                    Vector3 draggedPos = Vector3.Lerp(_mountRestPos, new Vector3(_mountRestPos.x, 1.24f, 0.58f), u);
                    altarSwordMount.localPosition = draggedPos;
                    altarSwordMount.localScale = _mountRestScale * Mathf.Lerp(1f, 0.35f, u);
                }
                else
                {
                    SetAltarSwordCount(0);
                    altarSwordMount.localPosition = _mountRestPos;
                    altarSwordMount.localScale = _mountRestScale;
                }
            }

            // 5. Reaction glow (1.45..2.20s): warm gold if passed, intense crimson if missed
            if (timeSec >= 1.45f && timeSec <= 2.20f)
            {
                float r = Mathf.Sin(Mathf.Clamp01((timeSec - 1.45f) / 0.75f) * Mathf.PI);
                _cutsceneEyeColorBlend = passed ? r : -r;
            }
            else
            {
                _cutsceneEyeColorBlend = 0f;
            }
        }

        public void PlayCoinBurst()
        {
            if (_coinBurst == null)
            {
                Transform parent = altarSwordMount != null ? altarSwordMount.parent : transform;
                GameObject go = new GameObject("AltarCoinBurst");
                go.transform.SetParent(parent, false);
                go.transform.localPosition = new Vector3(0.18f, 1.32f, 0.12f);
                _coinBurst = go.AddComponent<ParticleSystem>();
                var main = _coinBurst.main;
                main.playOnAwake = false;
                main.loop = false;
                main.duration = 0.8f;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.85f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(2.2f, 4.4f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.055f, 0.095f);
                main.gravityModifier = 1.6f;
                main.startColor = new Color(1f, 0.84f, 0.24f, 1f);
                var shape = _coinBurst.shape;
                shape.shapeType = ParticleSystemShapeType.Cone;
                shape.angle = 28f;
                shape.radius = 0.15f;
                go.transform.localEulerAngles = new Vector3(-18f, 180f, 0f);
                var emission = _coinBurst.emission;
                emission.enabled = false;
                var renderer = go.GetComponent<ParticleSystemRenderer>();
                if (renderer != null)
                {
                    Material mat = ForgeVfxAssets.AdditiveParticle;
                    if (mat != null) renderer.sharedMaterial = mat;
                }
            }
            _coinBurst.Emit(28);
        }

        public void EndCutsceneOverride()
        {
            CaptureRestTransforms();
            _cutsceneActive = false;
            _cutsceneEyeColorBlend = 0f;
            if (dragonClawRig != null)
            {
                dragonClawRig.localPosition = _clawRestPos;
                dragonClawRig.gameObject.SetActive(false);
            }
            if (dragonCageRimLight != null)
            {
                dragonCageRimLight.intensity = 0f;
                dragonCageRimLight.enabled = false;
            }
            if (altarSwordMount != null)
            {
                altarSwordMount.localPosition = _mountRestPos;
                altarSwordMount.localScale = _mountRestScale;
            }
            if (tributeBellTransform != null) tributeBellTransform.localPosition = _bellRestPos;
            if (dragonPupilTransform != null) dragonPupilTransform.localPosition = _pupilRestPos;
            if (ironBarsPivot != null) ironBarsPivot.localPosition = _barsRestPos;
        }

        public void Refresh(ForgeEngine engine)
        {
            if (engine == null) return;
            CaptureRestTransforms();
            _currentRage = engine.State.DragonRage;
            var sum = engine.GetAltarSummary();
            ApplyDragonEyeAngle();

            if (!_cutsceneActive)
            {
                _altarSwordsScratch.Clear();
                for (int i = 0; i < engine.State.Swords.Count; i++)
                {
                    if (engine.State.Swords[i].OnAltar) _altarSwordsScratch.Add(engine.State.Swords[i]);
                }
                SetAltarSwordCount(_altarSwordsScratch.Count);
                SyncAltarSwordModels(_altarSwordsScratch);
            }

            if (tributeSignText != null)
            {
                tributeSignText.text = $"今日巨龙贡额\n{ForgeData.FormatGold(sum.Target)} G";
            }

            if (altarStatusText != null)
            {
                string metStr = sum.Met ? "<color=#4ade80>已达标 · 可敲钟</color>" : $"<color=#f87171>还差 {ForgeData.FormatGold(sum.Shortfall)} G</color>";
                altarStatusText.text = $"贡台剑值：{ForgeData.FormatGold(sum.TotalTribute)} G（{sum.AltarCount} 把）\n{metStr}\n预计金币：+{ForgeData.FormatGold(sum.GoldReward)} G";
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

            if (!_cutsceneActive && dragonPupilTransform != null)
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

            Color eyeColor = new Color(0.95f, 0.14f, 0.05f);
            if (_cutsceneActive && _cutsceneEyeColorBlend > 0.01f)
            {
                eyeColor = Color.Lerp(eyeColor, new Color(1.0f, 0.78f, 0.22f), _cutsceneEyeColorBlend);
                intensity *= 1f + 0.8f * _cutsceneEyeColorBlend;
            }
            else if (_cutsceneActive && _cutsceneEyeColorBlend < -0.01f)
            {
                float anger = -_cutsceneEyeColorBlend;
                eyeColor = Color.Lerp(eyeColor, new Color(1.0f, 0.04f, 0.02f), anger);
                intensity *= 1f + 1.4f * anger;
            }

            if (dragonEyeLight != null)
            {
                dragonEyeLight.color = eyeColor;
                dragonEyeLight.intensity = intensity * 1.35f;
            }
            if (_eyeMat != null)
            {
                _eyeMat.EnableKeyword("_EMISSION");
                _eyeMat.SetColor("_EmissionColor", eyeColor * intensity);
            }
        }

        private void SyncAltarSwordModels(List<Sword> altarSwords)
        {
            if (altarSwordObjects == null || altarSwordObjects.Length == 0 || altarSwords == null) return;
            if (_altarFormIds == null || _altarFormIds.Length != altarSwordObjects.Length)
            {
                _altarFormIds = new string[altarSwordObjects.Length];
                _altarDynamicModels = new GameObject[altarSwordObjects.Length];
                _altarDynamicRenderers = new Renderer[altarSwordObjects.Length][];
            }

            int count = Mathf.Min(altarSwords.Count, altarSwordObjects.Length);
            for (int i = 0; i < count; i++)
            {
                GameObject holder = altarSwordObjects[i];
                if (holder == null) continue;
                string formId = SwordModelLibrary.ResolveFormId(altarSwords[i]);
                if (_altarFormIds[i] != formId || _altarDynamicModels[i] == null)
                {
                    GameObject next = SwordModelLibrary.InstantiateSwordModel(formId, holder.transform, out Renderer[] nextRenderers);
                    if (next == null) continue;

                    // Hide default static Sword.obj mesh children inside holder while keeping holder transform for Dragon Claw cutscene
                    for (int c = 0; c < holder.transform.childCount; c++)
                    {
                        Transform ch = holder.transform.GetChild(c);
                        if (ch.gameObject == next || ch.gameObject == _altarDynamicModels[i]) continue;
                        ch.gameObject.SetActive(false);
                    }
                    if (_altarDynamicModels[i] != null)
                    {
                        _altarDynamicModels[i].SetActive(false);
                        _altarDynamicModels[i].transform.SetParent(null, false);
                        if (Application.isPlaying) Destroy(_altarDynamicModels[i]);
                        else DestroyImmediate(_altarDynamicModels[i]);
                    }
                    _altarDynamicModels[i] = next;
                    _altarDynamicRenderers[i] = nextRenderers;
                    _altarFormIds[i] = formId;
                }

                if (_altarDynamicRenderers[i] != null && _altarDynamicRenderers[i].Length > 0)
                {
                    if (_altarSwordMpb == null) _altarSwordMpb = new MaterialPropertyBlock();
                    SwordModelLibrary.ApplyForgeState(
                        _altarDynamicRenderers[i], altarSwords[i], false, false, 0f,
                        _altarSwordMpb, out _, out _);
                }
            }
        }
    }
}
