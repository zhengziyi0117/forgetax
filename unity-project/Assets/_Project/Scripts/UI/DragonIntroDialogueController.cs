using System;
using UnityEngine;
using UnityEngine.UI;
using ForgeTax.Audio;
using ForgeTax.Workshop;

namespace ForgeTax.UI
{
    /// <summary>
    /// Atmospheric first-entry opening briefing &amp; Dragon dialogue matching Steam ForgeTax.
    /// Frames the Dragon Cage &amp; glowing crimson eye between subtle top/bottom cinema bars,
    /// types out 4 concise contract lines with deep dragon rumble cues, and lets the player
    /// tap to advance or skip immediately. Never re-locks Day 1 freedom once completed.
    /// </summary>
    public sealed class DragonIntroDialogueController : MonoBehaviour
    {
        public const string IntroSeenPrefsKey = "ForgeTax_IntroSeenRunV1";

        private static readonly Vector3 DragonFocusPos = new Vector3(1.20f, 1.66f, -1.55f);
        private const float DragonFocusYaw = 169f;
        private const float DragonFocusPitch = 5f;
        private const float DragonFocusFov = 58f;
        private const float CharsPerSecond = 38f;

        private static readonly string[] DialogueLines =
        {
            "醒了么，小小铁匠？从今日起，这座地下工坊便是你的牢笼——也是你的活路。",
            "每日清晨，西墙剑架会落下粗铁剑胚。去北墙铁砧锻打它们，将锋芒呈上我的贡台，敲响铜钟纳贡。",
            "贡额逐日攀升。连失三次，我便拆了这间铺子；若能撑过二十四日……你便有资格向我拔剑。",
            "西墙木架留有三件遗物，东墙每隔三日会有幽灵商贩现身。去吧——拿起你的剑，别让我等太久。"
        };

        private Canvas _canvas;
        private Text _bodyText;
        private Text _continueHintText;
        private Button _skipButton;
        private WorkshopCameraRig _cameraRig;
        private Action _onComplete;

        private bool _isPlaying;
        private int _lineIndex;
        private float _typedChars;
        private bool _lineComplete;
        private float _blinkPhase;

        public bool IsPlaying => _isPlaying;

        public static bool HasSeenIntro()
        {
            return ForgeTax.Platform.SaveService.GetInt(IntroSeenPrefsKey, 0) != 0;
        }

        public static void MarkIntroSeen(bool seen)
        {
            ForgeTax.Platform.SaveService.SetInt(IntroSeenPrefsKey, seen ? 1 : 0);
        }

        public void PlayIntro(WorkshopCameraRig cameraRig, DragonAltarStation dragonAltar, Action onComplete)
        {
            AbortImmediate();

            _cameraRig = cameraRig;
            _onComplete = onComplete;
            _lineIndex = 0;
            _typedChars = 0f;
            _lineComplete = false;
            _blinkPhase = 0f;
            _isPlaying = true;

            EnsureOverlay();
            _canvas.gameObject.SetActive(true);
            RefreshSkipButtonSafePlacement();

            if (_cameraRig != null)
            {
                _cameraRig.EnterStationFocus(DragonFocusPos, DragonFocusYaw, DragonFocusPitch, DragonFocusFov);
                _cameraRig.TriggerShake(0.05f, 0.25f);
            }
            WorkshopAudioManager.Instance?.PlayDragonGrowl();

            ShowCurrentLine();
        }

        public void AbortImmediate()
        {
            bool wasPlaying = _isPlaying;
            _isPlaying = false;
            _onComplete = null;
            if (_canvas != null)
            {
                _canvas.gameObject.SetActive(false);
            }
            if (wasPlaying && _cameraRig != null)
            {
                _cameraRig.ExitStationFocus();
            }
        }

        private void OnDisable()
        {
            if (_isPlaying) AbortImmediate();
        }

        private void OnDestroy()
        {
            if (_canvas != null)
            {
                if (Application.isPlaying) Destroy(_canvas.gameObject);
                else DestroyImmediate(_canvas.gameObject);
                _canvas = null;
            }
        }

        private void Update()
        {
            if (!_isPlaying) return;

            float dt = Time.unscaledDeltaTime;
            string line = DialogueLines[_lineIndex];

            if (!_lineComplete)
            {
                _typedChars += CharsPerSecond * dt;
                int count = Mathf.Clamp(Mathf.FloorToInt(_typedChars), 0, line.Length);
                if (_bodyText != null) _bodyText.text = line.Substring(0, count);
                if (count >= line.Length)
                {
                    _lineComplete = true;
                }
            }

            if (_continueHintText != null)
            {
                _continueHintText.gameObject.SetActive(_lineComplete);
                if (_lineComplete)
                {
                    _blinkPhase += dt * 4.2f;
                    float a = 0.55f + 0.45f * Mathf.Sin(_blinkPhase);
                    Color c = _continueHintText.color;
                    c.a = a;
                    _continueHintText.color = c;
                }
            }

            if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return))
            {
                OnTapAdvance();
            }
            else if (Input.GetKeyDown(KeyCode.Escape))
            {
                FinishIntro();
            }
        }

        private void ShowCurrentLine()
        {
            _typedChars = 0f;
            _lineComplete = false;
            if (_bodyText != null) _bodyText.text = string.Empty;
            if (_continueHintText != null) _continueHintText.gameObject.SetActive(false);
        }

        private void OnTapAdvance()
        {
            if (!_isPlaying) return;

            if (!_lineComplete)
            {
                _lineComplete = true;
                string line = DialogueLines[_lineIndex];
                _typedChars = line.Length;
                if (_bodyText != null) _bodyText.text = line;
                return;
            }

            _lineIndex++;
            if (_lineIndex >= DialogueLines.Length)
            {
                FinishIntro();
                return;
            }

            WorkshopAudioManager.Instance?.PlayDragonVoice(0.94f + _lineIndex * 0.04f);
            if (_cameraRig != null) _cameraRig.TriggerShake(0.02f, 0.14f);
            ShowCurrentLine();
        }

        private void FinishIntro()
        {
            if (!_isPlaying) return;
            _isPlaying = false;
            MarkIntroSeen(true);

            if (_canvas != null) _canvas.gameObject.SetActive(false);
            if (_cameraRig != null) _cameraRig.ExitStationFocus();

            Action cb = _onComplete;
            _onComplete = null;
            cb?.Invoke();
        }

        private void EnsureOverlay()
        {
            if (_canvas != null) return;

            var canvasGo = new GameObject("DragonIntroDialogueCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.transform.SetParent(transform, false);

            _canvas = canvasGo.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 460;

            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1600f, 720f);
            scaler.matchWidthOrHeight = 1.0f;

            // Full-screen tap catcher behind skip button
            var tapGo = new GameObject("TapAdvanceArea", typeof(RectTransform), typeof(Image), typeof(Button));
            tapGo.transform.SetParent(canvasGo.transform, false);
            var tapRt = tapGo.GetComponent<RectTransform>();
            tapRt.anchorMin = Vector2.zero;
            tapRt.anchorMax = Vector2.one;
            tapRt.offsetMin = Vector2.zero;
            tapRt.offsetMax = Vector2.zero;
            var tapImg = tapGo.GetComponent<Image>();
            tapImg.color = new Color(0f, 0f, 0f, 0.004f);
            var tapBtn = tapGo.GetComponent<Button>();
            tapBtn.transition = Selectable.Transition.None;
            tapBtn.onClick.AddListener(OnTapAdvance);

            // Top cinematic dark bar (68px)
            var topBar = CreateSolidPanel(canvasGo.transform, "TopCinemaBar", new Color(0.055f, 0.043f, 0.039f, 0.86f), raycast: false);
            var topRt = topBar.GetComponent<RectTransform>();
            topRt.anchorMin = new Vector2(0f, 1f);
            topRt.anchorMax = new Vector2(1f, 1f);
            topRt.pivot = new Vector2(0.5f, 1f);
            topRt.anchoredPosition = Vector2.zero;
            topRt.sizeDelta = new Vector2(0f, 68f);

            // Bottom cinematic dark bar (188px)
            var botBar = CreateSolidPanel(canvasGo.transform, "BottomCinemaBar", new Color(0.055f, 0.043f, 0.039f, 0.86f), raycast: false);
            var botRt = botBar.GetComponent<RectTransform>();
            botRt.anchorMin = new Vector2(0f, 0f);
            botRt.anchorMax = new Vector2(1f, 0f);
            botRt.pivot = new Vector2(0.5f, 0f);
            botRt.anchoredPosition = Vector2.zero;
            botRt.sizeDelta = new Vector2(0f, 188f);

            // Dialogue card centered inside the bottom band (leaves center screen completely clear!)
            var card = CreateSolidPanel(canvasGo.transform, "DialogueCard", new Color(0.08f, 0.065f, 0.062f, 0.94f), raycast: false);
            var cardRt = card.GetComponent<RectTransform>();
            cardRt.anchorMin = new Vector2(0.5f, 0f);
            cardRt.anchorMax = new Vector2(0.5f, 0f);
            cardRt.pivot = new Vector2(0.5f, 0f);
            cardRt.anchoredPosition = new Vector2(0f, 22f);
            cardRt.sizeDelta = new Vector2(1040f, 144f);

            // Warm crimson top accent line
            var accent = CreateSolidPanel(card.transform, "CrimsonAccent", new Color(0.725f, 0.11f, 0.11f, 1f), raycast: false);
            var accRt = accent.GetComponent<RectTransform>();
            accRt.anchorMin = new Vector2(0f, 1f);
            accRt.anchorMax = new Vector2(1f, 1f);
            accRt.pivot = new Vector2(0.5f, 1f);
            accRt.anchoredPosition = Vector2.zero;
            accRt.sizeDelta = new Vector2(0f, 3f);

            // Speaker pill above left corner of dialogue card
            var speakerPill = CreateSolidPanel(card.transform, "SpeakerPill", new Color(0.18f, 0.07f, 0.07f, 0.96f), raycast: false);
            var spRt = speakerPill.GetComponent<RectTransform>();
            spRt.anchorMin = new Vector2(0f, 1f);
            spRt.anchorMax = new Vector2(0f, 1f);
            spRt.pivot = new Vector2(0f, 0f);
            spRt.anchoredPosition = new Vector2(20f, 0f);
            spRt.sizeDelta = new Vector2(168f, 32f);

            var spTxt = CreateText(speakerPill.transform, "SpeakerLabel", "「 铁笼巨龙 」", 18, FontStyle.Bold, new Color(0.988f, 0.647f, 0.647f, 1f), TextAnchor.MiddleCenter);
            Stretch(spTxt.rectTransform, 6f, 0f, -6f, 0f);

            // Dialogue body text
            _bodyText = CreateText(card.transform, "DialogueBody", string.Empty, 24, FontStyle.Normal, new Color(0.961f, 0.937f, 0.902f, 1f), TextAnchor.MiddleLeft);
            Stretch(_bodyText.rectTransform, 32f, 24f, -32f, -18f);
            _bodyText.lineSpacing = 1.32f;
            _bodyText.resizeTextForBestFit = true;
            _bodyText.resizeTextMinSize = 18;
            _bodyText.resizeTextMaxSize = 24;

            // Blinking continue prompt at bottom-right (no Unicode glyphs)
            _continueHintText = CreateText(card.transform, "ContinueHint", "点击继续", 16, FontStyle.Bold, new Color(0.98f, 0.78f, 0.45f, 1f), TextAnchor.LowerRight);
            var chRt = _continueHintText.rectTransform;
            chRt.anchorMin = new Vector2(1f, 0f);
            chRt.anchorMax = new Vector2(1f, 0f);
            chRt.pivot = new Vector2(1f, 0f);
            chRt.anchoredPosition = new Vector2(-24f, 10f);
            chRt.sizeDelta = new Vector2(160f, 26f);

            // U-03: Capsule-safe Skip button with >=88px hit target, placed below WeChat top-right capsule band, no Unicode glyphs
            RectTransform canvasRt = canvasGo.GetComponent<RectTransform>();
            float canvasW = (canvasRt != null && canvasRt.rect.width > 10f) ? canvasRt.rect.width : 1600f;
            float canvasH = (canvasRt != null && canvasRt.rect.height > 10f) ? canvasRt.rect.height : 720f;
            MinimalHudController.GetSafeAreaAndCapsuleClearance(
                canvasW, canvasH,
                out _, out float rightInset, out float topInset, out _,
                out _, out float capsuleBottomClearance);

            var skipGo = CreateSolidPanel(canvasGo.transform, "SkipIntroBtn", new Color(0f, 0f, 0f, 0f), raycast: true);
            var skRt = skipGo.GetComponent<RectTransform>();
            skRt.anchorMin = new Vector2(1f, 1f);
            skRt.anchorMax = new Vector2(1f, 1f);
            skRt.pivot = new Vector2(1f, 1f);
            skRt.anchoredPosition = new Vector2(-(32f + rightInset), -(Mathf.Max(96f, capsuleBottomClearance + 16f) + topInset));
            skRt.sizeDelta = new Vector2(164f, 88f);
            _skipButton = skipGo.AddComponent<Button>();
            _skipButton.onClick.AddListener(FinishIntro);

            // Forged visual pill centered inside the 164x88 hit area
            var skipVisual = CreateSolidPanel(skipGo.transform, "SkipVisualPill", new Color(0.16f, 0.13f, 0.12f, 0.94f), raycast: false);
            var svRt = skipVisual.GetComponent<RectTransform>();
            svRt.anchorMin = new Vector2(0.5f, 0.5f);
            svRt.anchorMax = new Vector2(0.5f, 0.5f);
            svRt.pivot = new Vector2(0.5f, 0.5f);
            svRt.anchoredPosition = Vector2.zero;
            svRt.sizeDelta = new Vector2(148f, 52f);
            var svOutline = skipVisual.AddComponent<Outline>();
            svOutline.effectColor = new Color(0.76f, 0.58f, 0.30f, 0.85f);
            svOutline.effectDistance = new Vector2(1.5f, -1.5f);

            var skBorder = CreateSolidPanel(skipVisual.transform, "SkipBorderBottom", new Color(0.725f, 0.11f, 0.11f, 0.9f), raycast: false);
            var sbRt = skBorder.GetComponent<RectTransform>();
            sbRt.anchorMin = new Vector2(0f, 0f);
            sbRt.anchorMax = new Vector2(1f, 0f);
            sbRt.pivot = new Vector2(0.5f, 0f);
            sbRt.anchoredPosition = Vector2.zero;
            sbRt.sizeDelta = new Vector2(0f, 3f);

            var skTxt = CreateText(skipVisual.transform, "SkipLabel", "跳过演出", 20, FontStyle.Bold, new Color(0.96f, 0.91f, 0.84f, 1f), TextAnchor.MiddleCenter);
            Stretch(skTxt.rectTransform, 6f, 0f, -6f, 0f);

            ForgeFontProvider.ApplyFontToHierarchy(canvasGo, true);
        }

        private void RefreshSkipButtonSafePlacement()
        {
            if (_skipButton == null || _canvas == null) return;
            RectTransform canvasRt = _canvas.GetComponent<RectTransform>();
            float canvasW = (canvasRt != null && canvasRt.rect.width > 10f) ? canvasRt.rect.width : 1600f;
            float canvasH = (canvasRt != null && canvasRt.rect.height > 10f) ? canvasRt.rect.height : 720f;
            MinimalHudController.GetSafeAreaAndCapsuleClearance(
                canvasW, canvasH,
                out _, out float rightInset, out float topInset, out _,
                out _, out float capsuleBottomClearance);
            RectTransform skRt = _skipButton.GetComponent<RectTransform>();
            if (skRt != null)
            {
                skRt.anchoredPosition = new Vector2(-(32f + rightInset), -(Mathf.Max(96f, capsuleBottomClearance + 16f) + topInset));
                skRt.sizeDelta = new Vector2(164f, 88f);
            }
        }

        private static GameObject CreateSolidPanel(Transform parent, string name, Color color, bool raycast)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.color = color;
            img.raycastTarget = raycast;
            return go;
        }

        private static Text CreateText(Transform parent, string name, string content, int fontSize, FontStyle style, Color color, TextAnchor align)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var txt = go.GetComponent<Text>();
            txt.text = content;
            txt.fontSize = fontSize;
            txt.fontStyle = style;
            txt.color = color;
            txt.alignment = align;
            txt.raycastTarget = false;
            return txt;
        }

        private static void Stretch(RectTransform rt, float left, float bottom, float right, float top)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(right, top);
        }
    }
}
