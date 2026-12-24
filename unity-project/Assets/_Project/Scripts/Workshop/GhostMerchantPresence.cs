using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using ForgeTax.Core;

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

        // v25 real 3D floating ghost goods (replacing the 3 PrimitiveType.Cube placeholders)
        public const int MaxFloatingOffers = 5;
        private GameObject _floatingOffersRoot;
        private readonly GameObject[] _offerSlots = new GameObject[MaxFloatingOffers];
        private readonly string[] _offerLoadedIds = new string[MaxFloatingOffers];
        private static readonly Vector3[] OfferLocalPositions = new Vector3[MaxFloatingOffers]
        {
            new Vector3( 0.62f, 1.28f, 0.24f),
            new Vector3( 0.84f, 1.82f, 0.24f),
            new Vector3(-0.74f, 1.80f, 0.24f),
            new Vector3(-0.62f, 1.28f, 0.24f),
            new Vector3(-1.08f, 1.52f, 0.24f), // 5th good beside the merchant (was above the hood, peeking over the shop panel)
        };
        public int ActiveFloatingOfferCount
        {
            get
            {
                int n = 0;
                for (int i = 0; i < _offerSlots.Length; i++)
                {
                    if (_offerSlots[i] != null && _offerSlots[i].activeSelf && _offerSlots[i].transform.childCount > 0) n++;
                }
                return n;
            }
        }
        public GameObject GetFloatingOfferRoot(int index)
        {
            if (index < 0 || index >= _offerSlots.Length) return null;
            return _offerSlots[index];
        }

        /// <summary>
        /// Editor/Verifier override so WorkshopScreenshotVerifier can still capture the east-wall ghost shot on Day 1.
        /// </summary>
        public bool ForceVisibleForCapture { get; set; }
        public bool HasNewOfferInteractables { get; private set; }
        public void ConsumeNewOfferFlag() => HasNewOfferInteractables = false;

        public bool IsVisible => _isVisible;
        public bool IsTransitioning => _isTransitioning;
        public bool IsBound => _ghostRoot != null;
        public GameObject GhostRoot => _ghostRoot;
        public GameObject EerieLightObject => _eerieLightGo;
        public GameObject SignCanvasObject => _signCanvasGo;

        private void Awake()
        {
            BindSceneObjects();
            if (!ForceVisibleForCapture)
            {
                ApplyImmediate(false);
            }
        }

        private void OnDisable()
        {
            StopTransition();
            Canvas.willRenderCanvases -= RepositionGhostHoverPill;
        }

        private void OnDestroy()
        {
            Canvas.willRenderCanvases -= RepositionGhostHoverPill;
            if (_ghostFaceMat != null)
            {
                if (Application.isPlaying) Destroy(_ghostFaceMat);
                else DestroyImmediate(_ghostFaceMat);
                _ghostFaceMat = null;
            }
            if (_ghostCloakMat != null)
            {
                if (Application.isPlaying) Destroy(_ghostCloakMat);
                else DestroyImmediate(_ghostCloakMat);
                _ghostCloakMat = null;
            }
            if (_ghostPackMat != null)
            {
                if (Application.isPlaying) Destroy(_ghostPackMat);
                else DestroyImmediate(_ghostPackMat);
                _ghostPackMat = null;
            }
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

            ApplyGhostBodyPolish();

            if (_eerieLight != null)
            {
                _targetLightIntensity = _eerieLight.intensity > 0.05f ? Mathf.Min(_eerieLight.intensity, 2.4f) : 2.0f;
            }

            _initialized = _ghostRoot != null || _eerieLightGo != null || _signCanvasGo != null;
        }


        // ---- v25/v29 review fixes: translucent cloak + ghostly backpack + black face hole (ref_05_ghost_merchant) ----
        private static Material _ghostCloakMat;
        private static Material _ghostPackMat;
        private static Material _ghostFaceMat;

        /// <summary>
        /// Runtime-only restyle of the ghost merchant body: the legacy black capsule GhostCorner_Cloak
        /// is hidden; the cloak and backpack share translucent ghostly cyan materials that fade smoothly
        /// together; the hood face void is pitch black.
        /// </summary>
        public void ApplyGhostBodyPolish()
        {
            if (_ghostRoot == null) return;
            foreach (Transform t in _ghostRoot.GetComponentsInChildren<Transform>(true))
            {
                if (t == null) continue;
                string n = t.name.ToLowerInvariant();
                if (t.name == "GhostCorner_Cloak")
                {
                    Renderer cr = t.GetComponent<Renderer>();
                    if (cr != null && cr.enabled) cr.enabled = false;
                    continue;
                }
                Renderer r = t.GetComponent<Renderer>();
                if (r == null) continue;
                if (n == "pack")
                {
                    if (!r.enabled) r.enabled = true;
                    if (_ghostPackMat == null)
                    {
                        Shader gs = Shader.Find("ForgeTax/GhostTranslucent");
                        if (gs == null) gs = Shader.Find("Universal Render Pipeline/Lit");
                        _ghostPackMat = new Material(gs) { name = "Mat_GhostPack_v29" };
                        _ghostPackMat.renderQueue = 3000;
                        Color packCol = new Color(0.50f, 0.76f, 0.84f, 0.42f);
                        if (_ghostPackMat.HasProperty("_BaseColor")) _ghostPackMat.SetColor("_BaseColor", packCol);
                        if (_ghostPackMat.HasProperty("_Color")) _ghostPackMat.SetColor("_Color", packCol);
                        if (_ghostPackMat.HasProperty("_RimColor")) _ghostPackMat.SetColor("_RimColor", new Color(0.66f, 0.92f, 1.0f, 1f));
                    }
                    if (r.sharedMaterial != _ghostPackMat) r.sharedMaterial = _ghostPackMat;
                    SyncFadeEntry(r);
                    continue;
                }
                if (n.Contains("hoodfacevoid") || n.Contains("hood_void"))
                {
                    if (_ghostFaceMat == null)
                    {
                        Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
                        if (unlit == null) unlit = Shader.Find("Unlit/Color");
                        _ghostFaceMat = new Material(unlit) { name = "Mat_GhostFaceVoid_v25" };
                        if (_ghostFaceMat.HasProperty("_BaseColor")) _ghostFaceMat.SetColor("_BaseColor", Color.black);
                        if (_ghostFaceMat.HasProperty("_Color")) _ghostFaceMat.SetColor("_Color", Color.black);
                    }
                    if (r.sharedMaterial != _ghostFaceMat) r.sharedMaterial = _ghostFaceMat;
                    r.SetPropertyBlock(null);
                    SyncFadeEntry(r);
                    continue;
                }
                if (n == "cloak")
                {
                    if (_ghostCloakMat == null)
                    {
                        Shader gs = Shader.Find("ForgeTax/GhostTranslucent");
                        if (gs == null) gs = Shader.Find("Universal Render Pipeline/Lit");
                        _ghostCloakMat = new Material(gs) { name = "Mat_GhostCloak_v25" };
                        _ghostCloakMat.renderQueue = 3000;
                        Color cloak = new Color(0.62f, 0.84f, 0.90f, 0.32f);
                        if (_ghostCloakMat.HasProperty("_BaseColor")) _ghostCloakMat.SetColor("_BaseColor", cloak);
                        if (_ghostCloakMat.HasProperty("_Color")) _ghostCloakMat.SetColor("_Color", cloak);
                        if (_ghostCloakMat.HasProperty("_RimColor")) _ghostCloakMat.SetColor("_RimColor", new Color(0.70f, 0.92f, 1.0f, 1f));
                    }
                    if (r.sharedMaterial != _ghostCloakMat) r.sharedMaterial = _ghostCloakMat;
                    SyncFadeEntry(r);
                }
            }
        }

        private void SyncFadeEntry(Renderer r)
        {
            int idx = _ghostRenderers.IndexOf(r);
            if (idx < 0 || r.sharedMaterial == null) return;
            Material m = r.sharedMaterial;
            if (m.HasProperty(BaseColorId)) { _rendererColorPropIds[idx] = BaseColorId; _rendererBaseColors[idx] = m.GetColor(BaseColorId); }
            else if (m.HasProperty(ColorId)) { _rendererColorPropIds[idx] = ColorId; _rendererBaseColors[idx] = m.GetColor(ColorId); }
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
                ForgeTax.Audio.WorkshopAudioManager.Instance?.PlayGhostAppear();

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
                        _eerieLight.intensity = Mathf.Lerp(0f, _targetLightIntensity, ease);
                    }
                    yield return null;
                }

                ApplyAlpha(1f);
                if (_ghostRoot != null) _ghostRoot.transform.localPosition = _baseLocalPos;
                if (_eerieLight != null) _eerieLight.intensity = _targetLightIntensity;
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

        /// <summary>
        /// v25: Hides the 3 legacy primitive cubes (GhostWare_Star/Scroll/Dagger) and syncs real 3D low-poly
        /// floating goods around the Ghost Merchant from Engine.State.GhostMerchant.Offers (3..5 slots).
        /// Sold-out offers (Stock[id] &lt;= 0) hide immediately.
        /// </summary>
        public void SyncOffers(ForgeEngine engine)
        {
            BindSceneObjects();
            if (_ghostRoot == null) return;

            // Hide legacy primitive cubes so they never show
            foreach (string cubeName in new[] { "GhostWare_Star", "GhostWare_Scroll", "GhostWare_Dagger" })
            {
                Transform legacy = _ghostRoot.transform.Find(cubeName);
                if (legacy != null && legacy.gameObject.activeSelf) legacy.gameObject.SetActive(false);
            }

            if (_floatingOffersRoot == null)
            {
                Transform existing = _ghostRoot.transform.Find("GhostFloatingOffers_v25");
                if (existing != null)
                {
                    if (Application.isPlaying) Destroy(existing.gameObject);
                    else DestroyImmediate(existing.gameObject);
                }
                _floatingOffersRoot = new GameObject("GhostFloatingOffers_v25");
                _floatingOffersRoot.transform.SetParent(_ghostRoot.transform, false);
                for (int i = 0; i < MaxFloatingOffers; i++)
                {
                    GameObject slotGo = new GameObject("GhostOffer3D_" + i);
                    slotGo.transform.SetParent(_floatingOffersRoot.transform, false);
                    slotGo.transform.localPosition = OfferLocalPositions[i];
                    BoxCollider bc = slotGo.AddComponent<BoxCollider>();
                    bc.center = new Vector3(0f, 0.14f, 0f);
                    bc.size = new Vector3(0.42f, 0.48f, 0.42f);
                    WorkshopInteractable wi = slotGo.AddComponent<WorkshopInteractable>();
                    wi.kind = InteractableKind.GhostOffer;
                    wi.slotIndex = i;
                    slotGo.SetActive(false);
                    _offerSlots[i] = slotGo;
                    HasNewOfferInteractables = true;
                }
            }

            var gm = engine != null && engine.State != null ? engine.State.GhostMerchant : null;
            if (gm == null || !gm.Active)
            {
                for (int i = 0; i < _offerSlots.Length; i++)
                {
                    if (_offerSlots[i] != null && _offerSlots[i].activeSelf) _offerSlots[i].SetActive(false);
                }
                return;
            }
            List<string> offers = gm.Offers;
            int offerCount = offers != null ? Mathf.Min(offers.Count, MaxFloatingOffers) : 0;

            for (int i = 0; i < MaxFloatingOffers; i++)
            {
                GameObject slotGo = _offerSlots[i];
                if (slotGo == null) continue;

                bool show = false;
                string itemId = null;
                if (i < offerCount)
                {
                    itemId = offers[i];
                    int stock = 1;
                    if (gm.Stock != null && gm.Stock.TryGetValue(itemId, out int rem)) stock = rem;
                    show = !string.IsNullOrEmpty(itemId) && stock > 0;
                }

                if (!show)
                {
                    slotGo.SetActive(false);
                    continue;
                }

                slotGo.SetActive(true);
                WorkshopInteractable offerWi = slotGo.GetComponent<WorkshopInteractable>();
                if (offerWi != null)
                {
                    offerWi.kind = InteractableKind.GhostOffer;
                    offerWi.slotIndex = i;
                    offerWi.relicId = itemId;
                    GhostItemDef def = ForgeData.GetGhostItem(itemId);
                    if (def != null && engine != null && engine.State != null)
                    {
                        long price = ForgeData.GetGhostItemPrice(def, engine.State.Day);
                        if (engine.State.Relics != null && engine.State.Relics.Contains("underworld_regular_pass"))
                            price = (long)System.Math.Round(price * 0.65);
                        int stock = (gm.Stock != null && gm.Stock.TryGetValue(itemId, out int s)) ? s : 0;
                        offerWi.displayName = def.Name;
                        offerWi.actionHint = $"{ForgeData.FormatGold(price)} G（余 {stock}）";
                    }
                }
                if (_offerLoadedIds[i] != itemId || slotGo.transform.childCount == 0)
                {
                    _offerLoadedIds[i] = itemId;
                    for (int c = slotGo.transform.childCount - 1; c >= 0; c--)
                    {
                        GameObject ch = slotGo.transform.GetChild(c).gameObject;
                        if (Application.isPlaying) Destroy(ch);
                        else DestroyImmediate(ch);
                    }
                    RelicModelLibrary.InstantiateGhostItem(itemId, slotGo.transform, 0.34f);
                }
            }
        }

        private RectTransform _ghostPillRect;
        private Vector2 _ghostPillBase;
        private bool _ghostPillMoved;
        private ForgeGameController _cachedCtrl;

        private void OnEnable() { }

        // v28: disabled — AimPromptPill placement is owned exclusively by MinimalHudController.
        public void RepositionGhostHoverPill()
        {
            return;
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
