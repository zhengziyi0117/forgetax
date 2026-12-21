using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ForgeTax.Workshop
{
    /// <summary>
    /// Controls v23 #7: conditional presence of the Ghost Merchant on the east wall.
    /// Completely hidden (invisible, un-aimable, un-clickable) on Day 1, Restart, and all non-visit days
    /// (Day % 3 != 0 / !State.GhostMerchant.Active). Smoothly fades in on visit days via MaterialPropertyBlock
    /// (zero material instances) and fades out when leaving.
    /// </summary>
    public sealed class GhostMerchantPresence : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        private GameObject _ghostRoot;
        private GameObject _eerieLightGo;
        private Light _eerieLight;
        private GameObject _signCanvasGo;
        private readonly List<Renderer> _ghostRenderers = new List<Renderer>(16);
        private readonly List<Color> _rendererBaseColors = new List<Color>(16);
        private readonly List<int> _rendererColorPropIds = new List<int>(16);
        private MaterialPropertyBlock _mpb;

        private Vector3 _baseLocalPos;
        private float _targetLightIntensity = 2.0f;
        private bool _initialized;
        private bool _isVisible;
        private bool _isTransitioning;
        private float _hoverPhase;
        private Coroutine _transitionRoutine;

        /// <summary>
        /// Editor/Verifier override so WorkshopScreenshotVerifier can still capture the east-wall ghost shot on Day 1.
        /// </summary>
        public bool ForceVisibleForCapture { get; set; }

        public bool IsVisible => _isVisible;
        public bool IsBound => _ghostRoot != null;
        public GameObject GhostRoot => _ghostRoot;
        public GameObject EerieLightObject => _eerieLightGo;
        public GameObject SignCanvasObject => _signCanvasGo;

        private void Awake()
        {
            BindSceneObjects();
        }

        private void OnDisable()
        {
            StopTransition();
        }

        public void BindSceneObjects()
        {
            if (_initialized && _ghostRoot != null) return;
            _mpb = new MaterialPropertyBlock();

            Transform station = FindTransformByName("Station3_VendingAndGhost");
            if (station != null)
            {
                Transform ghostTr = station.Find("GhostMerchant");
                if (ghostTr != null) _ghostRoot = ghostTr.gameObject;
                Transform lightTr = station.Find("Ghost_EerieLight");
                if (lightTr != null)
                {
                    _eerieLightGo = lightTr.gameObject;
                    _eerieLight = lightTr.GetComponent<Light>();
                }
                Transform signTr = station.Find("GhostSign_Canvas");
                if (signTr != null) _signCanvasGo = signTr.gameObject;
            }

            if (_ghostRoot == null)
            {
                Transform fallback = FindTransformByName("GhostMerchant");
                if (fallback != null) _ghostRoot = fallback.gameObject;
            }
            if (_eerieLightGo == null)
            {
                Transform fallback = FindTransformByName("Ghost_EerieLight");
                if (fallback != null)
                {
                    _eerieLightGo = fallback.gameObject;
                    _eerieLight = fallback.GetComponent<Light>();
                }
            }
            if (_signCanvasGo == null)
            {
                Transform fallback = FindTransformByName("GhostSign_Canvas");
                if (fallback != null) _signCanvasGo = fallback.gameObject;
            }

            _ghostRenderers.Clear();
            _rendererBaseColors.Clear();
            _rendererColorPropIds.Clear();

            if (_ghostRoot != null)
            {
                _baseLocalPos = _ghostRoot.transform.localPosition;
                Renderer[] all = _ghostRoot.GetComponentsInChildren<Renderer>(true);
                for (int i = 0; i < all.Length; i++)
                {
                    Renderer r = all[i];
                    if (r == null) continue;
                    // Skip inactive placeholder subtree
                    if (IsUnderPlaceholder(r.transform, _ghostRoot.transform)) continue;
                    Material mat = r.sharedMaterial;
                    int propId = -1;
                    Color baseCol = Color.white;
                    if (mat != null)
                    {
                        if (mat.HasProperty(BaseColorId))
                        {
                            propId = BaseColorId;
                            baseCol = mat.GetColor(BaseColorId);
                        }
                        else if (mat.HasProperty(ColorId))
                        {
                            propId = ColorId;
                            baseCol = mat.GetColor(ColorId);
                        }
                    }
                    _ghostRenderers.Add(r);
                    _rendererBaseColors.Add(baseCol);
                    _rendererColorPropIds.Add(propId);
                }
            }

            if (_eerieLight != null)
            {
                _targetLightIntensity = _eerieLight.intensity > 0.05f ? Mathf.Min(_eerieLight.intensity, 2.4f) : 2.0f;
            }

            _initialized = _ghostRoot != null || _eerieLightGo != null || _signCanvasGo != null;
        }

        private static bool IsUnderPlaceholder(Transform tr, Transform root)
        {
            Transform cur = tr;
            while (cur != null && cur != root)
            {
                if (cur.name.Contains("Placeholder")) return true;
                cur = cur.parent;
            }
            return false;
        }

        private static Transform FindTransformByName(string name)
        {
            GameObject active = GameObject.Find(name);
            if (active != null) return active.transform;

            // Also find inactive objects reliably (e.g. after SetActive(false))
            Transform[] all = Resources.FindObjectsOfTypeAll<Transform>();
            for (int i = 0; i < all.Length; i++)
            {
                Transform t = all[i];
                if (t != null && t.name == name && t.gameObject.scene.IsValid())
                {
                    return t;
                }
            }
            return null;
        }

        /// <summary>
        /// Immediately sets ghost merchant, eerie light, and sign visibility without animation.
        /// Used on Awake/Start, Load Save, Restart, and EditMode probes.
        /// </summary>
        public void ApplyImmediate(bool shouldBeActive)
        {
            BindSceneObjects();
            StopTransition();

            bool show = ForceVisibleForCapture || shouldBeActive;
            _isVisible = show;

            if (_ghostRoot != null)
            {
                _ghostRoot.transform.localPosition = _baseLocalPos;
                _ghostRoot.SetActive(show);
                if (show) ApplyAlpha(1f);
            }
            if (_eerieLightGo != null)
            {
                _eerieLightGo.SetActive(show);
                if (_eerieLight != null) _eerieLight.intensity = show ? _targetLightIntensity : 0f;
            }
            if (_signCanvasGo != null)
            {
                _signCanvasGo.SetActive(show);
            }
        }

        /// <summary>
        /// Smoothly transitions ghost visibility across day changes:
        /// - Arrival (0.8s fade-in + 0.15m gentle descent + eerie light 0 -> 2.0)
        /// - Departure (0.5s fade-out -> SetActive(false))
        /// </summary>
        public void TransitionTo(bool shouldBeActive, float delaySeconds = 0f)
        {
            BindSceneObjects();
            bool target = ForceVisibleForCapture || shouldBeActive;

            if (!Application.isPlaying || !isActiveAndEnabled)
            {
                ApplyImmediate(target);
                return;
            }

            if (target == _isVisible && !_isTransitioning)
            {
                // Keep objects strictly synced even if state matches
                ApplyImmediate(target);
                return;
            }

            StopTransition();
            _transitionRoutine = StartCoroutine(target
                ? FadeInRoutine(Mathf.Max(0f, delaySeconds))
                : FadeOutRoutine());
        }

        private IEnumerator FadeInRoutine(float delaySeconds)
        {
            _isTransitioning = true;
            try
            {
                if (delaySeconds > 0.01f)
                {
                    yield return new WaitForSeconds(delaySeconds);
                }

                _isVisible = true;
                if (_ghostRoot != null)
                {
                    _ghostRoot.SetActive(true);
                    _ghostRoot.transform.localPosition = _baseLocalPos + new Vector3(0f, 0.15f, 0f);
                }
                if (_eerieLightGo != null) _eerieLightGo.SetActive(true);
                if (_signCanvasGo != null) _signCanvasGo.SetActive(true);

                const float dur = 0.80f;
                float elapsed = 0f;
                while (elapsed < dur)
                {
                    elapsed += Time.deltaTime;
                    float u = Mathf.Clamp01(elapsed / dur);
                    float ease = 1f - Mathf.Pow(1f - u, 2.5f);
                    ApplyAlpha(ease);
                    if (_ghostRoot != null)
                    {
                        _ghostRoot.transform.localPosition = _baseLocalPos + new Vector3(0f, Mathf.Lerp(0.15f, 0f, ease), 0f);
                    }
                    if (_eerieLight != null)
                    {
                        _eerieLight.intensity = Mathf.Lerp(0f, 2.0f, ease);
                    }
                    yield return null;
                }

                ApplyAlpha(1f);
                if (_ghostRoot != null) _ghostRoot.transform.localPosition = _baseLocalPos;
                if (_eerieLight != null) _eerieLight.intensity = 2.0f;
            }
            finally
            {
                _isTransitioning = false;
                _transitionRoutine = null;
            }
        }

        private IEnumerator FadeOutRoutine()
        {
            _isTransitioning = true;
            try
            {
                const float dur = 0.50f;
                float startIntensity = _eerieLight != null ? _eerieLight.intensity : 2.0f;
                float elapsed = 0f;
                while (elapsed < dur)
                {
                    elapsed += Time.deltaTime;
                    float u = Mathf.Clamp01(elapsed / dur);
                    float inv = 1f - u;
                    ApplyAlpha(inv);
                    if (_eerieLight != null)
                    {
                        _eerieLight.intensity = Mathf.Lerp(startIntensity, 0f, u);
                    }
                    yield return null;
                }

                _isVisible = false;
                if (_ghostRoot != null)
                {
                    _ghostRoot.transform.localPosition = _baseLocalPos;
                    _ghostRoot.SetActive(false);
                }
                if (_eerieLight != null) _eerieLight.intensity = 0f;
                if (_eerieLightGo != null) _eerieLightGo.SetActive(false);
                if (_signCanvasGo != null) _signCanvasGo.SetActive(false);
            }
            finally
            {
                _isTransitioning = false;
                _transitionRoutine = null;
            }
        }

        private void ApplyAlpha(float alphaFactor)
        {
            if (_mpb == null) _mpb = new MaterialPropertyBlock();
            float f = Mathf.Clamp01(alphaFactor);
            for (int i = 0; i < _ghostRenderers.Count; i++)
            {
                Renderer r = _ghostRenderers[i];
                int propId = _rendererColorPropIds[i];
                if (r == null || propId < 0) continue;
                Color c = _rendererBaseColors[i];
                c.a *= f;
                r.GetPropertyBlock(_mpb);
                _mpb.SetColor(propId, c);
                r.SetPropertyBlock(_mpb);
            }
        }

        private void StopTransition()
        {
            if (_transitionRoutine != null)
            {
                StopCoroutine(_transitionRoutine);
                _transitionRoutine = null;
            }
            _isTransitioning = false;
        }

        private void Update()
        {
            if (!_isVisible || _isTransitioning || _ghostRoot == null || !_ghostRoot.activeSelf) return;
            _hoverPhase += Time.deltaTime * 1.4f;
            float bob = Mathf.Sin(_hoverPhase) * 0.03f;
            _ghostRoot.transform.localPosition = _baseLocalPos + new Vector3(0f, bob, 0f);
        }
    }
}
