using UnityEngine;
using ForgeTax.Core;

namespace ForgeTax.Workshop
{
    /// <summary>
    /// Renders the active sculpted 3D sword visibly in the player's first-person right hand
    /// whenever SwordCarryLocation == InPlayerHand, evolving 1:1 across all 78 SwordForms.
    /// </summary>
    public sealed class FirstPersonHeldSword : MonoBehaviour
    {
        [Header("First-Person 3D Viewmodel Placement (20:9 Landscape)")]
        public Vector3 baseLocalPosition = new Vector3(0.38f, -0.25f, 0.78f);
        public Vector3 baseLocalEuler = new Vector3(-16f, -68f, 52f);
        public float baseScale = 0.44f;

        private Transform _visualRoot;
        private GameObject _modelObj;
        private Renderer[] _modelRenderers;
        private Light _fillLight;
        private MaterialPropertyBlock _mpb;
        private string _loadedFormId;
        private bool _visible;
        private float _bobTime;
        private WorkshopCameraRig _cameraRig;

        public bool IsVisible => _visible && _visualRoot != null && _visualRoot.gameObject.activeSelf;

        public void Initialize(WorkshopCameraRig rig)
        {
            _cameraRig = rig;
            EnsureVisualRoot();
        }

        private void EnsureVisualRoot()
        {
            if (_visualRoot != null) return;
            GameObject root = new GameObject("HeldSword_Viewmodel");
            root.transform.SetParent(transform, false);
            root.transform.localPosition = baseLocalPosition;
            root.transform.localEulerAngles = baseLocalEuler;
            root.transform.localScale = Vector3.one * baseScale;
            _visualRoot = root.transform;
            _mpb = new MaterialPropertyBlock();

            GameObject lightGo = new GameObject("HeldSword_FillLight");
            lightGo.transform.SetParent(_visualRoot, false);
            lightGo.transform.localPosition = new Vector3(-0.22f, 0.28f, -0.35f);
            _fillLight = lightGo.AddComponent<Light>();
            _fillLight.type = LightType.Point;
            _fillLight.color = new Color(1.0f, 0.92f, 0.80f, 1f);
            _fillLight.intensity = 1.8f;
            _fillLight.range = 2.4f;
            _fillLight.shadows = LightShadows.None;
            _fillLight.enabled = false;

            _visualRoot.gameObject.SetActive(false);
        }

        public void UpdateHeldSword(Sword sword, bool visible)
        {
            EnsureVisualRoot();
            _visible = visible && sword != null;
            _visualRoot.gameObject.SetActive(_visible);
            if (_fillLight != null) _fillLight.enabled = _visible;
            if (!_visible) return;

            string formId = SwordModelLibrary.ResolveFormId(sword);
            if (_loadedFormId != formId || _modelObj == null)
            {
                GameObject next = SwordModelLibrary.InstantiateSwordModel(formId, _visualRoot, out Renderer[] nextRenderers);
                if (next != null)
                {
                    if (_modelObj != null)
                    {
                        _modelObj.SetActive(false);
                        _modelObj.transform.SetParent(null, false);
                        if (Application.isPlaying) Destroy(_modelObj);
                        else DestroyImmediate(_modelObj);
                    }
                    _modelObj = next;
                    _modelRenderers = nextRenderers;
                    _loadedFormId = formId;
                }
            }

            if (_modelRenderers != null && _modelRenderers.Length > 0)
            {
                if (_mpb == null) _mpb = new MaterialPropertyBlock();
                SwordModelLibrary.ApplyForgeState(
                    _modelRenderers, sword, false, false, 0f,
                    _mpb, out _, out _);
            }

            if (!Application.isPlaying)
            {
                _visualRoot.localPosition = baseLocalPosition;
                _visualRoot.localEulerAngles = baseLocalEuler;
                _visualRoot.localScale = Vector3.one * baseScale;
            }
        }

        private void LateUpdate()
        {
            if (!_visible || _visualRoot == null) return;

            float speedFactor = 0.25f;
            if (_cameraRig != null && Application.isPlaying)
            {
                // Gentle walk bob driven by both mobile virtual joystick and desktop keyboard input
                float moveMag = _cameraRig.MoveInputMagnitude;
#if UNITY_EDITOR || UNITY_STANDALONE
                moveMag = Mathf.Max(moveMag, Mathf.Abs(Input.GetAxisRaw("Horizontal")) + Mathf.Abs(Input.GetAxisRaw("Vertical")));
#endif
                if (moveMag > 0.05f) speedFactor = Mathf.Lerp(0.25f, 1.0f, Mathf.Clamp01(moveMag));
            }

            _bobTime += Time.deltaTime * (2.2f + speedFactor * 4.5f);
            float bobX = Mathf.Cos(_bobTime * 0.5f) * (0.008f + speedFactor * 0.012f);
            float bobY = Mathf.Sin(_bobTime) * (0.006f + speedFactor * 0.014f);
            _visualRoot.localPosition = baseLocalPosition + new Vector3(bobX, bobY, 0f);
            _visualRoot.localEulerAngles = baseLocalEuler + new Vector3(bobY * 35f, 0f, -bobX * 40f);
        }
    }
}
