using System;
using System.Collections;
using UnityEngine;
using ForgeTax.Audio;

namespace ForgeTax.Workshop
{
    /// <summary>
    /// Orchestrates v23 #6:
    /// 1. 1.0s physical 3D sword insertion into the Vending Machine slot (fly -> half-inserted pause -> inhale -> shake).
    /// 2. 0.9s relic purchase orb flight from the vending display bay to the west-wall relic shelf.
    /// Zero material leaks (uses SwordModelLibrary shared materials + one cached orb material).
    /// </summary>
    public sealed class VendingInsertSequence : MonoBehaviour
    {
        private static readonly Vector3 FallbackVendingWorld = new Vector3(-1.68f, 0f, -3.72f);
        private static readonly Vector3 FallbackSlotWorld = new Vector3(-2.30f, 1.15f, -3.18f);
        private static readonly Vector3 FallbackShelfWorld = new Vector3(-3.55f, 1.38f, 1.35f);

        private bool _isPlaying;
        private Coroutine _activeRoutine;
        private GameObject _activeAnimObj;
        private Light _slotPulseLight;
        private Transform _vendingTransform;
        private Vector3 _vendingBasePos;
        private bool _hasVendingBasePos;
        private Material _orbMat;
        private GameObject _previewObj;
        private readonly System.Collections.Generic.Dictionary<int, Transform> _vendingBayBySlot = new System.Collections.Generic.Dictionary<int, Transform>(8);

        public bool IsPlaying => _isPlaying;

        private void OnDisable()
        {
            AbortImmediate();
        }

        private void OnDestroy()
        {
            AbortImmediate();
            ClearPreviewForCapture();
            if (_orbMat != null)
            {
                if (Application.isPlaying) Destroy(_orbMat);
                else DestroyImmediate(_orbMat);
                _orbMat = null;
            }
        }

        public void AbortImmediate()
        {
            if (_activeRoutine != null)
            {
                StopCoroutine(_activeRoutine);
                _activeRoutine = null;
            }
            CleanupRuntimeObjects();
            RestoreVendingPosition();
            _isPlaying = false;
        }

        /// <summary>
        /// Plays the 1.0s 3D sword insertion sequence into the vending machine slot.
        /// </summary>
        public void PlayInsertSword(string swordFormId, Vector3 startWorldPos, Action onComplete = null)
        {
            AbortImmediate();
            if (!Application.isPlaying || !isActiveAndEnabled)
            {
                onComplete?.Invoke();
                return;
            }
            _activeRoutine = StartCoroutine(InsertSwordRoutine(swordFormId, startWorldPos, onComplete));
        }

        /// <summary>
        /// Plays the 0.9s relic purchase orb flight from the vending display bay to the west-wall relic shelf.
        /// </summary>
        public void PlayRelicPurchase(int vendingSlotIndex, Transform starterRelicTableTransform, Action onComplete = null)
        {
            Vector3 shelfPos = starterRelicTableTransform != null
                ? starterRelicTableTransform.position + new Vector3(0.18f, 1.38f, 0f)
                : FallbackShelfWorld;
            PlayRelicPurchase(vendingSlotIndex, shelfPos, new Color(1f, 0.82f, 0.35f, 1f), onComplete);
        }

        /// <summary>
        /// v25 overload: flies a rarity-tinted orb (via MaterialPropertyBlock, zero material leaks)
        /// from the vending display bay to the exact target stone-pad world coordinate on the west shelf,
        /// invoking onArrive on touchdown so the 3D relic materializes with an elastic pop.
        /// </summary>
        public void PlayRelicPurchase(int vendingSlotIndex, Vector3 targetSlotWorldPos, Color rarityColor, Action onArrive = null)
        {
            AbortImmediate();
            if (!Application.isPlaying || !isActiveAndEnabled)
            {
                onArrive?.Invoke();
                return;
            }
            _activeRoutine = StartCoroutine(RelicPurchaseToSlotRoutine(vendingSlotIndex, targetSlotWorldPos, rarityColor, onArrive));
        }

        /// <summary>
        /// EditMode/Screenshot helper: spawns the 3D sword paused half-inserted in the vending slot
        /// (matching Steam ForgeTax trailer frame 10). Call ClearPreviewForCapture() afterward.
        /// </summary>
        public GameObject CreatePreviewPoseForCapture(string swordFormId)
        {
            ClearPreviewForCapture();
            ResolveVendingAnchors(out Vector3 slotPos, out Vector3 intoSlotDir);
            _previewObj = new GameObject("VendingInsertPreviewSword");
            _previewObj.transform.position = slotPos - intoSlotDir * 0.32f;
            // Align +X (sword tip) along intoSlotDir (pointing horizontally into the slot)
            _previewObj.transform.rotation = Quaternion.FromToRotation(Vector3.right, intoSlotDir);
            _previewObj.transform.localScale = Vector3.one * 0.92f;
            SwordModelLibrary.InstantiateSwordModel(
                string.IsNullOrEmpty(swordFormId) ? "worn_sword" : swordFormId,
                _previewObj.transform,
                out _);
            var lightGo = new GameObject("PreviewSlotLight");
            lightGo.transform.SetParent(_previewObj.transform, false);
            lightGo.transform.localPosition = new Vector3(-0.35f, 0.28f, 0.15f);
            var lt = lightGo.AddComponent<Light>();
            lt.type = LightType.Point;
            lt.color = new Color(1.0f, 0.86f, 0.56f);
            lt.range = 3.2f;
            lt.intensity = 3.8f;
            return _previewObj;
        }

        public void ClearPreviewForCapture()
        {
            if (_previewObj != null)
            {
                if (Application.isPlaying) Destroy(_previewObj);
                else DestroyImmediate(_previewObj);
                _previewObj = null;
            }
        }

        private IEnumerator InsertSwordRoutine(string swordFormId, Vector3 startWorldPos, Action onComplete)
        {
            _isPlaying = true;
            try
            {
                ResolveVendingAnchors(out Vector3 slotPos, out Vector3 intoSlotDir);
                CacheVendingTransform();

                _activeAnimObj = new GameObject("VendingInsertAnimSword");
                _activeAnimObj.transform.position = startWorldPos;
                _activeAnimObj.transform.localScale = Vector3.one * 0.78f;
                SwordModelLibrary.InstantiateSwordModel(
                    string.IsNullOrEmpty(swordFormId) ? "worn_sword" : swordFormId,
                    _activeAnimObj.transform,
                    out _);

                Quaternion startRot = Quaternion.LookRotation((slotPos - startWorldPos).sqrMagnitude > 0.01f
                    ? (slotPos - startWorldPos).normalized
                    : Vector3.back);
                Quaternion insertRot = Quaternion.FromToRotation(Vector3.right, intoSlotDir);
                Vector3 halfInsertedPos = slotPos - intoSlotDir * 0.26f;
                Vector3 deepInsertedPos = slotPos + intoSlotDir * 0.22f;

                // 0.00 - 0.30s: Fly from right hand to the vending insert slot, rotating horizontal
                float elapsed = 0f;
                const float flyDur = 0.30f;
                while (elapsed < flyDur)
                {
                    elapsed += Time.deltaTime;
                    float u = Mathf.Clamp01(elapsed / flyDur);
                    float ease = 1f - Mathf.Pow(1f - u, 2.2f);
                    Vector3 p = Vector3.Lerp(startWorldPos, halfInsertedPos, ease);
                    p.y += Mathf.Sin(u * Mathf.PI) * 0.14f;
                    _activeAnimObj.transform.position = p;
                    _activeAnimObj.transform.rotation = Quaternion.Slerp(startRot, insertRot, ease);
                    yield return null;
                }

                // 0.30 - 0.38s: Crisp beat half-inserted (trailer frame 10 silhouette)
                _activeAnimObj.transform.position = halfInsertedPos;
                _activeAnimObj.transform.rotation = insertRot;
                SpawnSlotPulseLight(slotPos);
                if (WorkshopAudioManager.Instance != null) WorkshopAudioManager.Instance.PlaySwordPlace();
                yield return new WaitForSeconds(0.08f);

                // 0.38 - 0.50s: Inhaled into slot and shrunk away
                elapsed = 0f;
                const float inhaleDur = 0.12f;
                while (elapsed < inhaleDur)
                {
                    elapsed += Time.deltaTime;
                    float u = Mathf.Clamp01(elapsed / inhaleDur);
                    float ease = u * u;
                    _activeAnimObj.transform.position = Vector3.Lerp(halfInsertedPos, deepInsertedPos, ease);
                    _activeAnimObj.transform.localScale = Vector3.one * Mathf.Lerp(0.78f, 0.08f, ease);
                    if (_slotPulseLight != null) _slotPulseLight.intensity = Mathf.Lerp(3.2f, 0.8f, u);
                    yield return null;
                }

                CleanupRuntimeObjects();

                // 0.50 - 0.80s: Subtle vending machine body shake (±0.006m for 0.20s) + coin count flash
                elapsed = 0f;
                const float shakeDur = 0.20f;
                while (elapsed < shakeDur)
                {
                    elapsed += Time.deltaTime;
                    if (_vendingTransform != null && _hasVendingBasePos)
                    {
                        float env = 1f - Mathf.Clamp01(elapsed / shakeDur);
                        Vector3 jitter = new Vector3(
                            Mathf.Sin(elapsed * 95f) * 0.006f * env,
                            Mathf.Cos(elapsed * 80f) * 0.004f * env,
                            0f);
                        _vendingTransform.position = _vendingBasePos + jitter;
                    }
                    yield return null;
                }
                RestoreVendingPosition();

                // 0.80 - 1.00s: Settle beat
                yield return new WaitForSeconds(0.18f);
            }
            finally
            {
                CleanupRuntimeObjects();
                RestoreVendingPosition();
                _isPlaying = false;
                _activeRoutine = null;
                onComplete?.Invoke();
            }
        }

        private IEnumerator RelicPurchaseToSlotRoutine(int vendingSlotIndex, Vector3 shelfPos, Color rarityColor, Action onComplete)
        {
            _isPlaying = true;
            try
            {
                VendingMachineStation vms = FindObjectOfType<VendingMachineStation>();
                Vector3 bayPos = vms != null ? vms.GetBayWorldPosition(vendingSlotIndex) : ResolveVendingBayWorldPos(vendingSlotIndex);

                _activeAnimObj = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                _activeAnimObj.name = "RelicPurchaseOrb";
                Collider col = _activeAnimObj.GetComponent<Collider>();
                if (col != null) Destroy(col);
                _activeAnimObj.transform.position = bayPos;
                _activeAnimObj.transform.localScale = Vector3.one * 0.14f;

                Renderer r = _activeAnimObj.GetComponent<Renderer>();
                if (r != null)
                {
                    r.sharedMaterial = GetOrCreateOrbMaterial();
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    r.receiveShadows = false;
                    var mpb = new MaterialPropertyBlock();
                    mpb.SetColor("_BaseColor", rarityColor);
                    mpb.SetColor("_Color", rarityColor);
                    mpb.SetColor("_EmissionColor", rarityColor * 2.0f);
                    r.SetPropertyBlock(mpb);
                }

                _slotPulseLight = _activeAnimObj.AddComponent<Light>();
                _slotPulseLight.type = LightType.Point;
                _slotPulseLight.color = rarityColor;
                _slotPulseLight.range = 2.2f;
                _slotPulseLight.intensity = 2.8f;

                // 0.00 - 0.25s: Lift forward out of display bay and glow
                Vector3 liftedPos = bayPos + new Vector3(0f, 0.12f, 0.38f);
                float elapsed = 0f;
                while (elapsed < 0.25f)
                {
                    elapsed += Time.deltaTime;
                    float u = Mathf.Clamp01(elapsed / 0.25f);
                    float ease = 1f - Mathf.Pow(1f - u, 2f);
                    _activeAnimObj.transform.position = Vector3.Lerp(bayPos, liftedPos, ease);
                    _activeAnimObj.transform.localScale = Vector3.one * Mathf.Lerp(0.10f, 0.18f, ease);
                    yield return null;
                }

                // 0.25 - 0.75s: Arc cleanly onto the exact target stone pad on the west shelf
                elapsed = 0f;
                const float arcDur = 0.50f;
                while (elapsed < arcDur)
                {
                    elapsed += Time.deltaTime;
                    float u = Mathf.Clamp01(elapsed / arcDur);
                    float ease = u * u * (3f - 2f * u);
                    Vector3 p = Vector3.Lerp(liftedPos, shelfPos, ease);
                    p.y += Mathf.Sin(u * Mathf.PI) * 0.65f;
                    _activeAnimObj.transform.position = p;
                    _activeAnimObj.transform.localScale = Vector3.one * Mathf.Lerp(0.18f, 0.08f, u);
                    yield return null;
                }

                if (WorkshopAudioManager.Instance != null) WorkshopAudioManager.Instance.PlayRelicPickup();
            }
            finally
            {
                CleanupRuntimeObjects();
                _isPlaying = false;
                _activeRoutine = null;
                onComplete?.Invoke();
            }
        }

        private IEnumerator RelicPurchaseRoutine(int vendingSlotIndex, Transform starterRelicTableTransform, Action onComplete)
        {
            _isPlaying = true;
            try
            {
                Vector3 bayPos = ResolveVendingBayWorldPos(vendingSlotIndex);
                Vector3 shelfPos = starterRelicTableTransform != null
                    ? starterRelicTableTransform.position + new Vector3(0.18f, 1.38f, 0f)
                    : FallbackShelfWorld;

                _activeAnimObj = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                _activeAnimObj.name = "RelicPurchaseOrb";
                Collider col = _activeAnimObj.GetComponent<Collider>();
                if (col != null) Destroy(col);
                _activeAnimObj.transform.position = bayPos;
                _activeAnimObj.transform.localScale = Vector3.one * 0.14f;

                Renderer r = _activeAnimObj.GetComponent<Renderer>();
                if (r != null)
                {
                    r.sharedMaterial = GetOrCreateOrbMaterial();
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    r.receiveShadows = false;
                }

                _slotPulseLight = _activeAnimObj.AddComponent<Light>();
                _slotPulseLight.type = LightType.Point;
                _slotPulseLight.color = new Color(1f, 0.82f, 0.35f);
                _slotPulseLight.range = 2.2f;
                _slotPulseLight.intensity = 2.8f;

                // 0.00 - 0.30s: Lift forward out of display bay and glow
                Vector3 liftedPos = bayPos + new Vector3(0f, 0.12f, 0.38f);
                float elapsed = 0f;
                while (elapsed < 0.30f)
                {
                    elapsed += Time.deltaTime;
                    float u = Mathf.Clamp01(elapsed / 0.30f);
                    float ease = 1f - Mathf.Pow(1f - u, 2f);
                    _activeAnimObj.transform.position = Vector3.Lerp(bayPos, liftedPos, ease);
                    _activeAnimObj.transform.localScale = Vector3.one * Mathf.Lerp(0.10f, 0.18f, ease);
                    yield return null;
                }

                // 0.30 - 0.70s: Arc to west-wall relic shelf
                elapsed = 0f;
                while (elapsed < 0.40f)
                {
                    elapsed += Time.deltaTime;
                    float u = Mathf.Clamp01(elapsed / 0.40f);
                    float ease = u * u * (3f - 2f * u);
                    Vector3 p = Vector3.Lerp(liftedPos, shelfPos, ease);
                    p.y += Mathf.Sin(u * Mathf.PI) * 0.45f;
                    _activeAnimObj.transform.position = p;
                    yield return null;
                }

                // 0.70 - 0.90s: Slot-in flash + SFX
                if (WorkshopAudioManager.Instance != null) WorkshopAudioManager.Instance.PlayRelicPickup();
                elapsed = 0f;
                while (elapsed < 0.20f)
                {
                    elapsed += Time.deltaTime;
                    float u = Mathf.Clamp01(elapsed / 0.20f);
                    _activeAnimObj.transform.localScale = Vector3.one * Mathf.Lerp(0.24f, 0.02f, u);
                    if (_slotPulseLight != null) _slotPulseLight.intensity = Mathf.Lerp(4.0f, 0f, u);
                    yield return null;
                }
            }
            finally
            {
                CleanupRuntimeObjects();
                _isPlaying = false;
                _activeRoutine = null;
                onComplete?.Invoke();
            }
        }

        private void ResolveVendingAnchors(out Vector3 slotWorldPos, out Vector3 intoSlotDir)
        {
            CacheVendingTransform();
            if (_vendingTransform != null)
            {
                // Front face of the South-wall vending machine (lower-left slot facing +Z into the workshop)
                Vector3 basePos = _vendingTransform.position;
                slotWorldPos = new Vector3(basePos.x + 0.48f, 0.92f, basePos.z + 0.58f);
                intoSlotDir = Vector3.back;
                return;
            }
            slotWorldPos = new Vector3(-1.20f, 0.92f, -3.14f);
            intoSlotDir = Vector3.back;
        }

        private Vector3 ResolveVendingBayWorldPos(int slotIndex)
        {
            if (_vendingBayBySlot.TryGetValue(slotIndex, out Transform cached) && cached != null)
            {
                return cached.position;
            }
            WorkshopInteractable[] all = FindObjectsOfType<WorkshopInteractable>(false);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null && all[i].kind == InteractableKind.VendingSlot)
                {
                    _vendingBayBySlot[all[i].slotIndex] = all[i].transform;
                }
            }
            if (_vendingBayBySlot.TryGetValue(slotIndex, out Transform resolved) && resolved != null)
            {
                return resolved.position;
            }
            return FallbackVendingWorld + new Vector3(0f, 1.55f, 0.55f);
        }

        private void CacheVendingTransform()
        {
            if (_vendingTransform == null)
            {
                GameObject vendObj = GameObject.Find("VendingMachine");
                if (vendObj != null) _vendingTransform = vendObj.transform;
            }
            if (_vendingTransform != null && !_hasVendingBasePos)
            {
                _vendingBasePos = _vendingTransform.position;
                _hasVendingBasePos = true;
            }
        }

        private void RestoreVendingPosition()
        {
            if (_vendingTransform != null && _hasVendingBasePos)
            {
                _vendingTransform.position = _vendingBasePos;
            }
        }

        private void SpawnSlotPulseLight(Vector3 pos)
        {
            var go = new GameObject("VendingSlotPulseLight");
            go.transform.position = pos + new Vector3(0f, 0f, 0.25f);
            _slotPulseLight = go.AddComponent<Light>();
            _slotPulseLight.type = LightType.Point;
            _slotPulseLight.color = new Color(1f, 0.78f, 0.34f);
            _slotPulseLight.range = 2.0f;
            _slotPulseLight.intensity = 3.2f;
        }

        private Material GetOrCreateOrbMaterial()
        {
            if (_orbMat != null) return _orbMat;
            Shader sh = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            _orbMat = new Material(sh);
            if (_orbMat.HasProperty("_BaseColor")) _orbMat.SetColor("_BaseColor", new Color(1f, 0.88f, 0.42f, 1f));
            if (_orbMat.HasProperty("_Color")) _orbMat.SetColor("_Color", new Color(1f, 0.88f, 0.42f, 1f));
            return _orbMat;
        }

        private void CleanupRuntimeObjects()
        {
            if (_slotPulseLight != null)
            {
                GameObject lightGo = _slotPulseLight.gameObject;
                _slotPulseLight = null;
                if (lightGo != _activeAnimObj && lightGo != null)
                {
                    if (Application.isPlaying) Destroy(lightGo);
                    else DestroyImmediate(lightGo);
                }
            }
            if (_activeAnimObj != null)
            {
                if (Application.isPlaying) Destroy(_activeAnimObj);
                else DestroyImmediate(_activeAnimObj);
                _activeAnimObj = null;
            }
        }
    }
}
