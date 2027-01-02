using System;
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
            EnsureU09Visuals();
            if (dragonEyeRenderer != null && dragonEyeRenderer.name != "DragonEye_SlitQuad")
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
            CleanupU09OwnedAssets();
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

            EnsureU09Visuals();

            if (_u09TargetValueText != null)
            {
                _u09TargetValueText.text = ForgeData.FormatGold(sum.Target);
            }
            else if (tributeSignText != null)
            {
                tributeSignText.text = $"要求价值 {ForgeData.FormatGold(sum.Target)} G";
            }

            if (_u09OfferedValueText != null)
            {
                _u09OfferedValueText.text = ForgeData.FormatGold(sum.TotalTribute);
                _u09OfferedValueText.color = sum.Met ? new Color(0.55f, 0.94f, 0.48f, 1f) : Color.white;
            }
            else if (altarStatusText != null)
            {
                altarStatusText.text = $"已献上价值 {ForgeData.FormatGold(sum.TotalTribute)} G";
            }

            if (_u09StatusDotImg != null)
            {
                // Original semantics (verified via Steam SS2 unmet=dark/unlit, frame_003 & frame_023 met=green):
                // Lit bright green when today's quota is met; unlit dark lamp socket when unmet (never red).
                _u09StatusDotImg.color = sum.Met ? new Color(0.56f, 0.94f, 0.44f, 1f) : new Color(0.18f, 0.16f, 0.14f, 1f);
            }

            if (_u09FloatingSummaryRoot != null)
            {
                bool showFloat = _altarSwordsScratch.Count > 0;
                _u09FloatingSummaryRoot.SetActive(showFloat);
                if (showFloat)
                {
                    if (_u09FloatingLeftText != null) _u09FloatingLeftText.text = $"已献上：{_altarSwordsScratch.Count}把";
                    if (_u09FloatingRightText != null) _u09FloatingRightText.text = $"{ForgeData.FormatGold(sum.TotalTribute)} G";
                }
            }

            if (_u09SwordCaptionText != null)
            {
                if (_altarSwordsScratch.Count == 1)
                {
                    Sword topSw = _altarSwordsScratch[0];
                    var formDef = SwordForms.Resolve(topSw.PeakLevel, topSw.Family, topSw.Source, topSw.Lane, topSw.FamilyBranch);
                    string nm = formDef != null && !string.IsNullOrEmpty(formDef.NameZh) ? formDef.NameZh : "铁剑";
                    _u09SwordCaptionText.text = $"{nm} +{topSw.Level}";
                }
                else if (_altarSwordsScratch.Count > 1)
                {
                    _u09SwordCaptionText.text = $"已放 {_altarSwordsScratch.Count} 把剑";
                }
                else
                {
                    _u09SwordCaptionText.text = "";
                }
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
                    Color baseCol = lit ? new Color(0.66f, 0.12f, 0.09f, 1f) : new Color(0.44f, 0.09f, 0.07f, 1f);
                    Color emitCol = lit ? new Color(0.45f, 0.07f, 0.04f) * 0.8f : new Color(0.18f, 0.03f, 0.02f) * 0.25f;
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

        // ---- U-09: 3D In-World Slanted Tribute Counter Sign, Glowing Slit Dragon Eye, 3 Dragon-Head Pillar Marks, Warm Brass Bell ----
        private bool _u09Built;
        private Text _u09TargetValueText;
        private Text _u09OfferedValueText;
        private Text _u09SwordCaptionText;
        private Image _u09StatusDotImg;
        private GameObject _u09FloatingSummaryRoot;
        private Text _u09FloatingLeftText;
        private Text _u09FloatingRightText;
        private readonly List<UnityEngine.Object> _u09OwnedAssets = new List<UnityEngine.Object>();

        private void EnsureU09Visuals()
        {
            if (_u09Built) return;
            _u09Built = true;

            UpgradeTributeCounterSign();
            BuildFloatingAltarSummaryLabel();
            UpgradeDragonEyeAndBackdrop();
            UpgradePillarDragonHeadMarks();
            UpgradeCopperTributeBell();
        }

        private void CleanupU09OwnedAssets()
        {
            for (int i = 0; i < _u09OwnedAssets.Count; i++)
            {
                if (_u09OwnedAssets[i] != null)
                {
                    if (Application.isPlaying) Destroy(_u09OwnedAssets[i]);
                    else DestroyImmediate(_u09OwnedAssets[i]);
                }
            }
            _u09OwnedAssets.Clear();
        }

        private Transform FindLocalDescendant(string childName)
        {
            Transform direct = transform.Find(childName);
            if (direct != null) return direct;
            Transform[] all = GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null && all[i].name == childName) return all[i];
            }
            if (transform.parent == null)
            {
                GameObject fallback = GameObject.Find(childName);
                if (fallback != null) return fallback.transform;
            }
            return null;
        }

        private void UpgradeTributeCounterSign()
        {
            Transform signTf = FindLocalDescendant("TributeSign_Canvas");
            if (signTf == null) return;
            GameObject signGo = signTf.gameObject;

            signGo.transform.SetParent(transform, false);
            signGo.transform.localPosition = new Vector3(1.55f, 0.30f, -2.15f);
            signGo.transform.localEulerAngles = new Vector3(16f, 180f, 0f);
            signGo.transform.localScale = Vector3.one * 0.00130f;

            RectTransform rootRt = signGo.GetComponent<RectTransform>();
            if (rootRt != null) rootRt.sizeDelta = new Vector2(760f, 184f);

            Font font = (tributeSignText != null && tributeSignText.font != null)
                ? tributeSignText.font
                : ForgeTax.UI.ForgeFontProvider.GetFont();

            for (int i = signGo.transform.childCount - 1; i >= 0; i--)
            {
                GameObject ch = signGo.transform.GetChild(i).gameObject;
                if (Application.isPlaying) Destroy(ch);
                else DestroyImmediate(ch);
            }

            Image rootImg = signGo.GetComponent<Image>();
            if (rootImg == null) rootImg = signGo.AddComponent<Image>();
            rootImg.color = new Color(0.14f, 0.09f, 0.06f, 0.98f);

            GameObject inner = CreateUiPanel("CounterInnerFace", signGo.transform, new Vector2(732f, 174f), Vector2.zero, new Color(0.035f, 0.032f, 0.035f, 0.99f));

            Color rivetCol = new Color(0.32f, 0.23f, 0.16f, 1f);
            Vector2[] corners = new[]
            {
                new Vector2(-358f, 82f), new Vector2(358f, 82f),
                new Vector2(-358f, -82f), new Vector2(358f, -82f)
            };
            for (int r = 0; r < corners.Length; r++)
            {
                CreateUiPanel("CornerRivet_" + r, signGo.transform, new Vector2(12f, 12f), corners[r], rivetCol);
            }

            CreateUiPanel("CounterDivider", inner.transform, new Vector2(680f, 2f), new Vector2(0f, 2f), new Color(0.36f, 0.29f, 0.22f, 0.85f));

            CreateUiText("LabelRequired", inner.transform, "要求价值", font, 34, TextAnchor.MiddleLeft, new Color(0.88f, 0.84f, 0.78f, 1f), new Vector2(-175f, 52f), new Vector2(320f, 64f));
            _u09TargetValueText = CreateUiText("ValueRequired", inner.transform, "1,800", font, 44, TextAnchor.MiddleRight, Color.white, new Vector2(130f, 52f), new Vector2(310f, 68f));
            tributeSignText = _u09TargetValueText;

            GameObject dotGo = new GameObject("TributeStatusDot", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            dotGo.transform.SetParent(signGo.transform, false);
            RectTransform dotRt = dotGo.GetComponent<RectTransform>();
            dotRt.sizeDelta = new Vector2(28f, 28f);
            dotRt.anchoredPosition = new Vector2(326f, 52f);
            _u09StatusDotImg = dotGo.GetComponent<Image>();
            _u09StatusDotImg.sprite = CreateCircleSprite(32);
            _u09StatusDotImg.color = new Color(0.18f, 0.16f, 0.14f, 1f);
            _u09StatusDotImg.raycastTarget = false;

            CreateUiText("LabelOffered", inner.transform, "已献上价值", font, 34, TextAnchor.MiddleLeft, new Color(0.88f, 0.84f, 0.78f, 1f), new Vector2(-175f, -52f), new Vector2(320f, 64f));
            _u09SwordCaptionText = CreateUiText("OfferedSwordCaption", inner.transform, "", font, 22, TextAnchor.MiddleCenter, new Color(0.76f, 0.72f, 0.65f, 0.95f), new Vector2(10f, -24f), new Vector2(260f, 34f));
            _u09OfferedValueText = CreateUiText("ValueOffered", inner.transform, "0", font, 44, TextAnchor.MiddleRight, Color.white, new Vector2(150f, -52f), new Vector2(310f, 68f));
            altarStatusText = _u09OfferedValueText;
        }

        private void BuildFloatingAltarSummaryLabel()
        {
            Transform existingSummary = transform.Find("AltarFloatingSummary_Canvas");
            if (existingSummary != null)
            {
                if (Application.isPlaying) Destroy(existingSummary.gameObject);
                else DestroyImmediate(existingSummary.gameObject);
            }
            Font font = (tributeSignText != null && tributeSignText.font != null)
                ? tributeSignText.font
                : ForgeTax.UI.ForgeFontProvider.GetFont();

            GameObject canvasGo = new GameObject("AltarFloatingSummary_Canvas", typeof(RectTransform), typeof(Canvas));
            canvasGo.transform.SetParent(transform, false);
            canvasGo.transform.localPosition = new Vector3(1.55f, 1.54f, -3.08f);
            canvasGo.transform.localEulerAngles = new Vector3(0f, 180f, 0f);
            canvasGo.transform.localScale = Vector3.one * 0.0020f;

            Canvas c = canvasGo.GetComponent<Canvas>();
            c.renderMode = RenderMode.WorldSpace;
            RectTransform rt = canvasGo.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(460f, 54f);

            _u09FloatingLeftText = CreateUiText("FloatingLeft", canvasGo.transform, "已献上：1把", font, 28, TextAnchor.MiddleRight, new Color(0.92f, 0.90f, 0.86f, 0.95f), new Vector2(-120f, 0f), new Vector2(210f, 44f));

            GameObject dotGo = new GameObject("FloatingMidDot", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            dotGo.transform.SetParent(canvasGo.transform, false);
            RectTransform dotRt = dotGo.GetComponent<RectTransform>();
            dotRt.sizeDelta = new Vector2(8f, 8f);
            dotRt.anchoredPosition = new Vector2(0f, 0f);
            Image dotImg = dotGo.GetComponent<Image>();
            dotImg.sprite = CreateCircleSprite(16);
            dotImg.color = new Color(0.92f, 0.90f, 0.86f, 0.95f);
            dotImg.raycastTarget = false;

            _u09FloatingRightText = CreateUiText("FloatingRight", canvasGo.transform, "0 G", font, 28, TextAnchor.MiddleLeft, new Color(0.92f, 0.90f, 0.86f, 0.95f), new Vector2(120f, 0f), new Vector2(210f, 44f));

            _u09FloatingSummaryRoot = canvasGo;
            _u09FloatingSummaryRoot.SetActive(false);
        }

        private void UpgradeDragonEyeAndBackdrop()
        {
            Transform backdropTf = FindLocalDescendant("DragonBackdrop_PitchBlack");
            GameObject backdrop = backdropTf != null ? backdropTf.gameObject : null;
            if (backdrop != null)
            {
                Renderer br = backdrop.GetComponent<Renderer>();
                Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color") ?? Shader.Find("Sprites/Default");
                if (br != null && unlit != null)
                {
                    Material darkGreyMat = new Material(unlit);
                    Color darkGrey = new Color(0.011f, 0.011f, 0.012f, 1f);
                    if (darkGreyMat.HasProperty(BaseColorId)) darkGreyMat.SetColor(BaseColorId, darkGrey);
                    if (darkGreyMat.HasProperty(ColorId)) darkGreyMat.SetColor(ColorId, darkGrey);
                    br.sharedMaterial = darkGreyMat;
                    _u09OwnedAssets.Add(darkGreyMat);
                }
                backdrop.transform.localPosition = new Vector3(0f, 1.85f, 0.28f);
                backdrop.transform.localScale = new Vector3(2.80f, 2.25f, 0.10f);
            }

            // Bright carved stone lintel across the top of the cage (matches ref_06 avgLum ~0.26)
            Transform cageParent = backdrop != null ? backdrop.transform.parent : transform;
            Transform existingLintel = cageParent != null ? cageParent.Find("DragonCage_TopStoneLintel") : null;
            GameObject lintel = existingLintel != null ? existingLintel.gameObject : GameObject.CreatePrimitive(PrimitiveType.Cube);
            lintel.name = "DragonCage_TopStoneLintel";
            Collider lc = lintel.GetComponent<Collider>();
            if (lc != null)
            {
                if (Application.isPlaying) Destroy(lc);
                else DestroyImmediate(lc);
            }
            if (cageParent != null) lintel.transform.SetParent(cageParent, false);
            lintel.transform.localPosition = new Vector3(0f, 2.74f, -0.06f);
            lintel.transform.localEulerAngles = Vector3.zero;
            lintel.transform.localScale = new Vector3(2.86f, 0.34f, 0.44f);
            Renderer lr = lintel.GetComponent<Renderer>();
            Shader lintSh = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color") ?? Shader.Find("Sprites/Default");
            if (lr != null && lintSh != null)
            {
                Material lintelMat = new Material(lintSh);
                Color stoneCol = new Color(0.52f, 0.51f, 0.47f, 1f);
                if (lintelMat.HasProperty(BaseColorId)) lintelMat.SetColor(BaseColorId, stoneCol);
                if (lintelMat.HasProperty(ColorId)) lintelMat.SetColor(ColorId, stoneCol);
                if (lintelMat.HasProperty("_Metallic")) lintelMat.SetFloat("_Metallic", 0.02f);
                if (lintelMat.HasProperty("_Smoothness")) lintelMat.SetFloat("_Smoothness", 0.16f);
                if (lintelMat.HasProperty(EmissionColorId))
                {
                    lintelMat.EnableKeyword("_EMISSION");
                    lintelMat.SetColor(EmissionColorId, new Color(0.04f, 0.04f, 0.035f, 1f));
                }
                lr.sharedMaterial = lintelMat;
                _u09OwnedAssets.Add(lintelMat);
            }

            // Flat, wide dimmer orange-red horizontal slit eye (~1/3 cage width, aspect ~3.17 matching ref_06's 3.13)
            if (dragonEyeRenderer != null && dragonEyeRenderer.name != "DragonEye_SlitQuad")
            {
                Transform eyeT = dragonEyeRenderer.transform;
                dragonEyeRenderer.enabled = false;
                if (dragonPupilTransform != null)
                {
                    Renderer pr = dragonPupilTransform.GetComponent<Renderer>();
                    if (pr != null) pr.enabled = false;
                }

                Transform existingQuad = eyeT.parent != null ? eyeT.parent.Find("DragonEye_SlitQuad") : null;
                GameObject quadGo = existingQuad != null ? existingQuad.gameObject : GameObject.CreatePrimitive(PrimitiveType.Quad);
                quadGo.name = "DragonEye_SlitQuad";
                Collider qc = quadGo.GetComponent<Collider>();
                if (qc != null)
                {
                    if (Application.isPlaying) Destroy(qc);
                    else DestroyImmediate(qc);
                }
                quadGo.transform.SetParent(eyeT.parent, false);
                quadGo.transform.localPosition = new Vector3(eyeT.localPosition.x, eyeT.localPosition.y + 0.18f, 0.20f);
                quadGo.transform.localEulerAngles = Vector3.zero;
                quadGo.transform.localScale = new Vector3(1.28f, 0.275f, 1f);

                Texture2D eyeTex = CreateDragonEyeTexture(256, 128);
                _u09OwnedAssets.Add(eyeTex);

                Shader spriteSh = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit");
                Material eyeMat = new Material(spriteSh);
                eyeMat.mainTexture = eyeTex;
                Color eyeTint = new Color(1.0f, 0.96f, 0.92f, 1f);
                if (eyeMat.HasProperty(BaseColorId)) eyeMat.SetColor(BaseColorId, eyeTint);
                if (eyeMat.HasProperty(ColorId)) eyeMat.SetColor(ColorId, eyeTint);
                _u09OwnedAssets.Add(eyeMat);

                Renderer qr = quadGo.GetComponent<Renderer>();
                qr.sharedMaterial = eyeMat;
                qr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                qr.receiveShadows = false;
                dragonEyeRenderer = qr;
                _eyeMat = eyeMat;
            }
        }

        private void UpgradePillarDragonHeadMarks()
        {
            if (clawMarkRenderers == null || clawMarkRenderers.Length == 0) return;

            Texture2D headTex = CreateDragonHeadSilhouetteTexture(128, 128);
            _u09OwnedAssets.Add(headTex);
            Shader spriteSh = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit");
            Material sharedHeadMat = new Material(spriteSh);
            sharedHeadMat.mainTexture = headTex;
            if (sharedHeadMat.HasProperty(BaseColorId)) sharedHeadMat.SetColor(BaseColorId, new Color(0.58f, 0.10f, 0.08f, 1f));
            if (sharedHeadMat.HasProperty(ColorId)) sharedHeadMat.SetColor(ColorId, new Color(0.58f, 0.10f, 0.08f, 1f));
            _u09OwnedAssets.Add(sharedHeadMat);

            for (int i = 0; i < clawMarkRenderers.Length; i++)
            {
                Renderer oldR = clawMarkRenderers[i];
                if (oldR == null) continue;
                Transform t = oldR.transform;
                // Hide old jagged scratch mesh children
                foreach (Renderer childR in t.GetComponentsInChildren<Renderer>(true))
                {
                    childR.enabled = false;
                }

                Transform existingHead = t.Find("DragonHeadMarkQuad");
                GameObject quadGo = existingHead != null ? existingHead.gameObject : GameObject.CreatePrimitive(PrimitiveType.Quad);
                quadGo.name = "DragonHeadMarkQuad";
                Collider qc = quadGo.GetComponent<Collider>();
                if (qc != null)
                {
                    if (Application.isPlaying) Destroy(qc);
                    else DestroyImmediate(qc);
                }
                quadGo.transform.SetParent(t, false);
                quadGo.transform.localPosition = new Vector3(0.06f, 0f, -0.02f);
                quadGo.transform.localEulerAngles = Vector3.zero;
                quadGo.transform.localScale = new Vector3(0.32f, 0.32f, 1f);

                Renderer qr = quadGo.GetComponent<Renderer>();
                qr.sharedMaterial = sharedHeadMat;
                qr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                qr.receiveShadows = false;
                clawMarkRenderers[i] = qr;
            }
            _lastAppliedRage = -1;
        }

        private void UpgradeCopperTributeBell()
        {
            Transform bellRoot = tributeBellTransform;
            if (bellRoot == null)
            {
                bellRoot = FindLocalDescendant("TributeBell");
            }
            if (bellRoot == null) return;

            Shader lit = Shader.Find("ForgeTax/WorkshopLit") ?? Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if (lit == null) return;

            Texture2D copperGrad = CreateRedCopperBellTexture(64, 64);
            _u09OwnedAssets.Add(copperGrad);

            Material copperMat = new Material(lit);
            // Rich burnished red-copper (reddish at base, warm copper-bronze upper dome, NOT bright yellow-gold)
            Color redCopper = new Color(0.76f, 0.36f, 0.17f, 1f);
            copperMat.mainTexture = copperGrad;
            if (copperMat.HasProperty("_BaseMap")) copperMat.SetTexture("_BaseMap", copperGrad);
            if (copperMat.HasProperty(BaseColorId)) copperMat.SetColor(BaseColorId, redCopper);
            if (copperMat.HasProperty(ColorId)) copperMat.SetColor(ColorId, redCopper);
            if (copperMat.HasProperty("_Metallic")) copperMat.SetFloat("_Metallic", 0.78f);
            if (copperMat.HasProperty("_Smoothness")) copperMat.SetFloat("_Smoothness", 0.62f);
            if (copperMat.HasProperty("_Glossiness")) copperMat.SetFloat("_Glossiness", 0.62f);
            if (copperMat.HasProperty(EmissionColorId))
            {
                copperMat.EnableKeyword("_EMISSION");
                copperMat.SetColor(EmissionColorId, new Color(0.06f, 0.018f, 0.008f, 1f));
            }
            _u09OwnedAssets.Add(copperMat);

            Material baseCopperMat = new Material(lit);
            Color darkRedCopper = new Color(0.45f, 0.18f, 0.10f, 1f);
            if (baseCopperMat.HasProperty(BaseColorId)) baseCopperMat.SetColor(BaseColorId, darkRedCopper);
            if (baseCopperMat.HasProperty(ColorId)) baseCopperMat.SetColor(ColorId, darkRedCopper);
            if (baseCopperMat.HasProperty("_Metallic")) baseCopperMat.SetFloat("_Metallic", 0.42f);
            if (baseCopperMat.HasProperty("_Smoothness")) baseCopperMat.SetFloat("_Smoothness", 0.38f);
            if (baseCopperMat.HasProperty("_Glossiness")) baseCopperMat.SetFloat("_Glossiness", 0.38f);
            if (baseCopperMat.HasProperty(EmissionColorId))
            {
                baseCopperMat.EnableKeyword("_EMISSION");
                baseCopperMat.SetColor(EmissionColorId, new Color(0.025f, 0.008f, 0.004f, 1f));
            }
            _u09OwnedAssets.Add(baseCopperMat);

            foreach (Renderer r in bellRoot.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                string rn = r.name;
                if (rn.IndexOf("Plunger", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                bool isBase = rn.IndexOf("Base", StringComparison.OrdinalIgnoreCase) >= 0; if (isBase) r.transform.localPosition = new Vector3(r.transform.localPosition.x, r.transform.localPosition.y - 0.004f, r.transform.localPosition.z); Material targetMat = isBase ? baseCopperMat : copperMat;
                var mats = r.sharedMaterials;
                if (mats != null && mats.Length > 1)
                {
                    var next = new Material[mats.Length];
                    for (int m = 0; m < mats.Length; m++) next[m] = targetMat;
                    r.sharedMaterials = next;
                }
                else
                {
                    r.sharedMaterial = targetMat;
                }
            }
        }

        private static Texture2D CreateRedCopperBellTexture(int w, int h)
        {
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            Color lowerRedCopper = new Color(0.66f, 0.24f, 0.12f, 1f);
            Color upperWarmCopper = new Color(0.96f, 0.78f, 0.56f, 1f);
            for (int y = 0; y < h; y++)
            {
                float t = Mathf.Clamp01(y / (float)(h - 1));
                Color rowCol = Color.Lerp(lowerRedCopper, upperWarmCopper, Mathf.SmoothStep(0.10f, 0.85f, t));
                for (int x = 0; x < w; x++)
                    tex.SetPixel(x, y, rowCol);
            }
            tex.Apply();
            return tex;
        }

        private static GameObject CreateUiPanel(string name, Transform parent, Vector2 size, Vector2 pos, Color col)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = size;
            rt.anchoredPosition = pos;
            Image img = go.GetComponent<Image>();
            img.color = col;
            img.raycastTarget = false;
            return go;
        }

        private static Text CreateUiText(string name, Transform parent, string text, Font font, int fontSize, TextAnchor anchor, Color col, Vector2 pos, Vector2 size)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = size;
            rt.anchoredPosition = pos;
            Text t = go.GetComponent<Text>();
            t.text = text;
            if (font != null) t.font = font;
            t.fontSize = fontSize;
            t.alignment = anchor;
            t.color = col;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            return t;
        }

        private Sprite CreateCircleSprite(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            float half = (size - 1) * 0.5f;
            float rOuter = half - 1.0f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x - half;
                    float dy = y - half;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01((rOuter - dist) * 1.5f + 0.5f);
                    float highlight = Mathf.Clamp01(1f - Mathf.Sqrt((dx + half * 0.25f) * (dx + half * 0.25f) + (dy - half * 0.25f) * (dy - half * 0.25f)) / half);
                    float lum = 0.85f + 0.15f * highlight;
                    tex.SetPixel(x, y, new Color(lum, lum, lum, a));
                }
            }
            tex.Apply();
            _u09OwnedAssets.Add(tex);
            Sprite sp = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
            _u09OwnedAssets.Add(sp);
            return sp;
        }

        private static Texture2D CreateDragonEyeTexture(int w, int h)
        {
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            for (int y = 0; y < h; y++)
            {
                float ny = (y / (float)(h - 1)) * 2f - 1f; // -1..+1
                for (int x = 0; x < w; x++)
                {
                    float nx = (x / (float)(w - 1)) * 2f - 1f; // -1..+1
                    // Sharp almond contour: upper/lower parabolic eyelid curves meeting at pointed corners
                    float halfHeight = Mathf.Max(0f, (1f - nx * nx) * 0.88f);
                    float edgeDist = halfHeight - Mathf.Abs(ny);
                    if (edgeDist <= 0f)
                    {
                        tex.SetPixel(x, y, new Color(0f, 0f, 0f, 0f));
                        continue;
                    }
                    float alpha = Mathf.Clamp01(edgeDist * 10f);
                    // Radial iris warmth: hot orange-gold near center, deep crimson toward pointed corners
                    float radial = Mathf.Sqrt(nx * nx * 0.72f + ny * ny * 1.15f);
                    float angle = Mathf.Atan2(ny, nx);
                    float veins = 0.88f + 0.12f * Mathf.Sin(angle * 22f + radial * 9f);
                    Color core = new Color(0.98f, 0.58f, 0.23f, 1f);
                    Color mid = new Color(0.88f, 0.33f, 0.11f, 1f);
                    Color rim = new Color(0.38f, 0.085f, 0.028f, 1f);
                    Color c = radial < 0.48f
                        ? Color.Lerp(core, mid, radial / 0.48f)
                        : Color.Lerp(mid, rim, Mathf.Clamp01((radial - 0.48f) / 0.52f));
                    c *= veins;

                    // Crisp narrow vertical slit pupil (tapers smoothly at top & bottom)
                    float slitHalfW = 0.062f * Mathf.Sqrt(Mathf.Max(0f, 1f - ny * ny * 1.10f));
                    float slitEdge = Mathf.Abs(nx) - slitHalfW;
                    float slitMask = Mathf.Clamp01(slitEdge * 42f);
                    c = Color.Lerp(new Color(0.01f, 0.005f, 0.005f, 1f), c, slitMask);
                    c.a = alpha;
                    tex.SetPixel(x, y, c);
                }
            }
            tex.Apply();
            return tex;
        }

        private static Texture2D CreateDragonHeadSilhouetteTexture(int w, int h)
        {
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            for (int y = 0; y < h; y++)
            {
                float ny = (y / (float)(h - 1)) * 2f - 1f;
                for (int x = 0; x < w; x++)
                {
                    float nx = (x / (float)(w - 1)) * 2f - 1f;
                    // Procedural snarling dragon-head silhouette facing left (-X), matching ref_06_dragon_tribute.jpg
                    bool inside = false;
                    // Cranium / neck
                    if ((nx - 0.12f) * (nx - 0.12f) / 0.28f + (ny - 0.05f) * (ny - 0.05f) / 0.26f < 1f) inside = true;
                    // Upper snout extending left
                    if (nx > -0.78f && nx < 0.25f && ny > -0.04f && ny < 0.28f - (0.25f - nx) * 0.16f) inside = true;
                    // Lower jaw angled down-left (snarling open mouth)
                    if (nx > -0.64f && nx < 0.22f && ny < -0.18f && ny > -0.44f + (0.22f - nx) * 0.12f) inside = true;
                    // Swept-back upper horn
                    if (nx > -0.05f && nx < 0.78f && ny > 0.22f + nx * 0.55f && ny < 0.44f + nx * 0.42f) inside = true;
                    // Swept-back secondary horn
                    if (nx > 0.10f && nx < 0.72f && ny > -0.02f + nx * 0.35f && ny < 0.16f + nx * 0.28f) inside = true;
                    // Jaw spikes / chin beard
                    if (nx > 0.05f && nx < 0.55f && ny > -0.66f && ny < -0.25f && ((int)((ny + 1f) * 14f) % 2 == 0 || nx < 0.32f)) inside = true;
                    // Carve out sharp dark eye slit inside head
                    if ((nx + 0.12f) * (nx + 0.12f) / 0.018f + (ny - 0.14f) * (ny - 0.14f) / 0.005f < 1f) inside = false;

                    tex.SetPixel(x, y, inside ? Color.white : new Color(0f, 0f, 0f, 0f));
                }
            }
            tex.Apply();
            return tex;
        }

    }
}
