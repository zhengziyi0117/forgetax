using System.Collections.Generic;
using UnityEngine;
using ForgeTax.Core;

namespace ForgeTax.Workshop
{
    /// <summary>
    /// Renders the active sword visibly in the player's first-person right hand
    /// (lower-right of the 20:9 frame, angled naturally like Steam ForgeTax)
    /// whenever SwordCarryLocation == InPlayerHand.
    /// Created at runtime under the Main Camera so WorkshopMain.unity stays clean.
    /// </summary>
    public sealed class FirstPersonHeldSword : MonoBehaviour
    {
        [Header("First-Person Viewmodel Placement (20:9 Landscape)")]
        public Vector3 baseLocalPosition = new Vector3(0.40f, -0.22f, 0.86f);
        public Vector3 baseLocalEuler = new Vector3(10f, -22f, 24f);
        public float baseScale = 0.25f;

        private Transform _visualRoot;
        private SpriteRenderer _spriteRenderer;
        private Material _runtimeMat;
        private string _loadedFormId;
        private bool _visible;
        private float _bobTime;
        private WorkshopCameraRig _cameraRig;
        private readonly Dictionary<string, Sprite> _spriteCache = new Dictionary<string, Sprite>();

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

            GameObject sprObj = new GameObject("HeldSword_Sprite");
            sprObj.transform.SetParent(_visualRoot, false);
            sprObj.transform.localPosition = Vector3.zero;
            sprObj.transform.localRotation = Quaternion.identity;
            sprObj.transform.localScale = Vector3.one;

            _spriteRenderer = sprObj.AddComponent<SpriteRenderer>();
            _spriteRenderer.sortingOrder = 18;
            Shader shader = Shader.Find("Sprites/Default");
            if (shader != null)
            {
                _runtimeMat = new Material(shader);
                _spriteRenderer.sharedMaterial = _runtimeMat;
            }
            _visualRoot.gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            if (_runtimeMat != null)
            {
                Destroy(_runtimeMat);
                _runtimeMat = null;
            }
        }

        public void UpdateHeldSword(Sword sword, bool visible)
        {
            EnsureVisualRoot();
            _visible = visible && sword != null;
            _visualRoot.gameObject.SetActive(_visible);
            if (!_visible) return;

            var form = sword.GetCurrentForm();
            string formId = form != null ? form.Id : "worn_sword";
            if (_loadedFormId != formId || _spriteRenderer.sprite == null)
            {
                Sprite spr = LoadSwordSprite(formId);
                if (spr != null)
                {
                    _spriteRenderer.sprite = spr;
                    _loadedFormId = formId;
                }
            }

            // Warm furnace glow tint when the held sword has been preheated
            if (sword.Preheated)
            {
                _spriteRenderer.color = new Color(1.0f, 0.78f, 0.56f, 1f);
            }
            else if (sword.Level >= 12)
            {
                _spriteRenderer.color = new Color(0.95f, 0.98f, 1.0f, 1f);
            }
            else
            {
                _spriteRenderer.color = Color.white;
            }

            // Keep placement crisp even in edit-mode screenshot captures
            if (!Application.isPlaying)
            {
                _visualRoot.localPosition = baseLocalPosition;
                _visualRoot.localEulerAngles = baseLocalEuler;
                _visualRoot.localScale = Vector3.one * baseScale;
            }
        }

        private Sprite LoadSwordSprite(string formId)
        {
            if (_spriteCache.TryGetValue(formId, out Sprite cached) && cached != null)
                return cached;

            Sprite spr = Resources.Load<Sprite>("Swords/" + formId);
            if (spr == null)
            {
                Texture2D tex = Resources.Load<Texture2D>("Swords/" + formId);
                if (tex == null) tex = Resources.Load<Texture2D>("Swords/worn_sword");
                if (tex != null)
                {
                    tex.filterMode = FilterMode.Bilinear;
                    spr = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 256f);
                }
            }
            if (spr != null) _spriteCache[formId] = spr;
            return spr;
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
