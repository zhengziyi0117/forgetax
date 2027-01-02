using System;
using System.Text;
using UnityEngine;
using UnityEngine.UI;
using ForgeTax.Core;
using ForgeTax.Workshop;

namespace ForgeTax.UI
{
    /// <summary>
    /// Immediate sword value &amp; stats overlay: aimed card under the reticle, persistent held-sword
    /// card, and optional edge-of-screen direction hints for Track A directors.
    /// Self-contained runtime Canvas — zero scene edits.
    /// </summary>
    public sealed class SwordInfoOverlay : MonoBehaviour
    {
        public struct SwordOverlayInfo
        {
            public int SwordId;
            public string Name;
            public int Level;
            public long Value;
            public int PreheatLeft;
            public bool Preheated;
            public string LocationLabel;
            public bool IsAltarSummary;
            public int AltarSwordCount;
            public long AltarTotalValue;
            public long DailyQuota;
            public string AltarDetailLines;
            public string ForgedBy;
        }

        /// <summary>
        /// Optional Track A hook for FloorSword / SwordInspectResolver without compile coupling.
        /// When non-null, the overlay delegates completely to this resolver (null = not aiming at a sword).
        /// </summary>
        public static Func<ForgeGameController, WorkshopInteractable, SwordOverlayInfo?> ExternalAimedResolver;

        public static SwordInfoOverlay Instance { get; private set; }

        private const float AimedCardWidth = 280f;
        private const float AimedCardHeight = 68f;
        /// <summary>Top edge of aim card sits below AimPromptPill and reticle.</summary>
        private const float AimedCardOffsetY = -66f;
        private const float FadeOutDuration = 0.1f;
        private const float PhoneAspectThreshold = 1.9f;
        private const int MinBodyFontSize = 15;

        private Canvas _canvas;
        private RectTransform _canvasRt;

        private GameObject _aimedRoot;
        private CanvasGroup _aimedGroup;
        private RectTransform _aimedRt;
        private Text _aimedLine1Left;
        private Text _aimedLine1Right;
        private Text _aimedLine2;
        private Text _aimedLine3;
        private float _aimedAlpha;
        private bool _aimedVisible;

        private GameObject _heldRoot;
        private RectTransform _heldRt;
        private Text _heldText;

        private GameObject _hintRoot;
        private RectTransform _hintRt;
        private Text _hintArrow;
        private Text _hintLabel;
        private float _hintTimer;
        private Vector3 _hintWorldPos;

        private ForgeGameController _controller;
        private readonly StringBuilder _sb = new StringBuilder(256);

        // Value-based cache to skip string allocations when nothing changed.
        private SwordOverlayInfo _lastAimed;
        private bool _hasLastAimed;
        private SwordOverlayInfo _lastHeld;
        private bool _hasLastHeld;
        private string _lastHintArrow = string.Empty;

        public static SwordInfoOverlay EnsureOn(MinimalHudController hud)
        {
            if (hud == null) return null;

            SwordInfoOverlay overlay = Instance != null ? Instance : hud.GetComponent<SwordInfoOverlay>();
            if (overlay == null) overlay = hud.gameObject.AddComponent<SwordInfoOverlay>();
            overlay.EnsureBuilt(hud);
            return overlay;
        }

        public void Bind(ForgeGameController controller)
        {
            _controller = controller;
            EnsureBuilt(MinimalHudController.Instance);
        }

        public void Refresh(ForgeGameController controller, WorkshopInteractable aimed)
        {
            if (controller != null) _controller = controller;
            if (_controller == null || _controller.Engine == null)
            {
                HideAimedImmediate();
                SetHeldVisible(false);
                return;
            }

            // Never leak sword cards (including top-center held sword strip) over cutscenes, blocking modals, main menu, or codex.
            MinimalHudController hud = MinimalHudController.Instance;
            if (_controller.HasBlockingModalOpen()
                || _controller.IsInputLocked
                || (hud != null && (hud.IsMainMenuOrCodexOpen || hud.IsAnyCutscenePlaying() || hud.IsAnyBlockingModalOpen())))
            {
                HideAllForOverlayOrCutscene();
                return;
            }

            // On the Anvil at home, the diegetic 3D WallProbBoard already displays all stats;
            // when visiting a teammate, show the card so visitors can inspect ForgedBy & value before stealing.
            if (aimed != null && aimed.kind == InteractableKind.Anvil && !_controller.IsVisitingTeammate)
            {
                BeginAimedFadeOut();
            }
            else
            {
                SwordOverlayInfo? aimedInfo = ResolveAimed(_controller, aimed);
                if (aimedInfo.HasValue)
                    ShowAimed(aimedInfo.Value);
                else
                    BeginAimedFadeOut();
            }

            SwordOverlayInfo? heldInfo = ResolveHeld(_controller);
            if (heldInfo.HasValue)
                ShowHeld(heldInfo.Value);
            else
                SetHeldVisible(false);
        }

        public void ShowDirectionHint(Vector3 worldPos, string text, float duration = 2.5f)
        {
            EnsureBuilt(MinimalHudController.Instance);
            if (_hintRoot == null) return;
            _hintWorldPos = worldPos;
            _hintTimer = Mathf.Max(0.15f, duration);
            if (_hintLabel != null)
            {
                string label = text ?? string.Empty;
                if (_hintLabel.text != label) _hintLabel.text = label;
            }
            _hintRoot.SetActive(true);
            LayoutDirectionHint();
        }

        /// <summary>Immediately hides held sword strip, aimed card, and direction hint during cutscenes or blocking overlays.</summary>
        public void HideAllForOverlayOrCutscene()
        {
            HideAimedImmediate();
            SetHeldVisible(false);
            HideDirectionHint();
        }

        public void HideDirectionHint()
        {
            _hintTimer = 0f;
            if (_hintRoot != null) _hintRoot.SetActive(false);
        }

        private void Awake()
        {
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (_aimedVisible && _aimedAlpha < 1f)
            {
                _aimedAlpha = 1f;
                ApplyAimedAlpha();
            }
            else if (!_aimedVisible && _aimedAlpha > 0f)
            {
                _aimedAlpha = Mathf.Max(0f, _aimedAlpha - dt / FadeOutDuration);
                ApplyAimedAlpha();
                if (_aimedAlpha <= 0f && _aimedRoot != null) _aimedRoot.SetActive(false);
            }

            if (_hintTimer > 0f)
            {
                _hintTimer -= dt;
                LayoutDirectionHint();
                if (_hintTimer <= 0f) HideDirectionHint();
            }
        }

        private void EnsureBuilt(MinimalHudController hud)
        {
            if (_aimedRoot != null) return;

            Transform parent = hud != null ? hud.transform : transform;
            Canvas hostCanvas = parent.GetComponentInParent<Canvas>();
            if (hostCanvas != null)
            {
                _canvas = hostCanvas;
                _canvasRt = hostCanvas.GetComponent<RectTransform>();
            }
            else
            {
                GameObject canvasGo = new GameObject("SwordInfoOverlayCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
                canvasGo.transform.SetParent(parent, false);
                _canvas = canvasGo.GetComponent<Canvas>();
                _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                _canvas.sortingOrder = 80;
                _canvasRt = canvasGo.GetComponent<RectTransform>();
                CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1280f, 720f);
                scaler.matchWidthOrHeight = 0.5f;
            }

            Font font = ForgeFontProvider.GetFont();
            int bodySize = ResolveBodyFontSize();
            int valueSize = bodySize + 4;
            int metaSize = Mathf.Max(MinBodyFontSize, bodySize);

            // Aimed card: pivot top-center so top edge sits at y=-66 (clears reticle + AimPromptPill).
            _aimedRoot = CreatePanel("AimedSwordCard", parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, AimedCardOffsetY), new Vector2(AimedCardWidth, AimedCardHeight), new Vector2(0.5f, 1f));
            _aimedRt = _aimedRoot.GetComponent<RectTransform>();
            _aimedGroup = _aimedRoot.AddComponent<CanvasGroup>();
            _aimedGroup.blocksRaycasts = false;
            _aimedGroup.interactable = false;
            Image aimedBg = _aimedRoot.AddComponent<Image>();
            aimedBg.color = new Color(0.10f, 0.08f, 0.06f, 0.82f);
            aimedBg.raycastTarget = false;

            _aimedLine1Left = CreateLabel(_aimedRoot.transform, "NameLeft", font, bodySize, TextAnchor.MiddleLeft,
                new Color(0.98f, 0.94f, 0.86f), new Vector2(-24f, 20f), new Vector2(204f, 22f));
            _aimedLine1Right = CreateLabel(_aimedRoot.transform, "LevelRight", font, bodySize, TextAnchor.MiddleRight,
                new Color(1f, 0.82f, 0.36f), new Vector2(96f, 20f), new Vector2(68f, 22f));
            _aimedLine2 = CreateLabel(_aimedRoot.transform, "ValueLine", font, valueSize, TextAnchor.MiddleLeft,
                new Color(1f, 0.90f, 0.55f), new Vector2(0f, 0f), new Vector2(256f, 24f));
            _aimedLine2.fontStyle = FontStyle.Bold;
            _aimedLine3 = CreateLabel(_aimedRoot.transform, "MetaLine", font, metaSize, TextAnchor.MiddleLeft,
                new Color(0.82f, 0.78f, 0.70f), new Vector2(0f, -20f), new Vector2(256f, 20f));
            _aimedRoot.SetActive(false);
            _aimedAlpha = 0f;

            // Compact top-center held-sword pill (clear of top-left menu/status and bottom controls)
            _heldRoot = CreatePanel("HeldSwordCard", parent, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -16f), new Vector2(340f, 32f), new Vector2(0.5f, 1f));
            _heldRt = _heldRoot.GetComponent<RectTransform>();
            Image heldBg = _heldRoot.AddComponent<Image>();
            heldBg.color = new Color(0.08f, 0.06f, 0.04f, 0.62f);
            heldBg.raycastTarget = false;
            _heldText = CreateLabel(_heldRoot.transform, "HeldText", font, metaSize, TextAnchor.MiddleCenter,
                new Color(0.98f, 0.93f, 0.82f), Vector2.zero, new Vector2(324f, 26f));
            _heldRoot.SetActive(false);

            // Direction hint (edge arrow + label) — arrows use glyphs present in ForgeChinese.otf
            _hintRoot = CreatePanel("DirectionHint", parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(220f, 56f), new Vector2(0.5f, 0.5f));
            _hintRt = _hintRoot.GetComponent<RectTransform>();
            Image hintBg = _hintRoot.AddComponent<Image>();
            hintBg.color = new Color(0.08f, 0.07f, 0.05f, 0.72f);
            hintBg.raycastTarget = false;
            _hintArrow = CreateLabel(_hintRoot.transform, "HintArrow", font, 28, TextAnchor.MiddleLeft,
                new Color(1f, 0.84f, 0.40f), new Vector2(-70f, 0f), new Vector2(40f, 40f));
            _hintLabel = CreateLabel(_hintRoot.transform, "HintLabel", font, metaSize, TextAnchor.MiddleLeft,
                new Color(0.98f, 0.94f, 0.86f), new Vector2(10f, 0f), new Vector2(160f, 40f));
            _hintRoot.SetActive(false);
        }

        private static int ResolveBodyFontSize()
        {
            float aspect = Screen.height > 0 ? (float)Screen.width / Screen.height : 16f / 9f;
            return aspect >= PhoneAspectThreshold ? 22 : MinBodyFontSize;
        }

        private static GameObject CreatePanel(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 anchoredPos, Vector2 size, Vector2 pivot)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;
            return go;
        }

        private static Text CreateLabel(Transform parent, string name, Font font, int size, TextAnchor anchor, Color color, Vector2 pos, Vector2 sizeDelta)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            // Keep center pivot so caller positions match layout math.
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = sizeDelta;
            Text text = go.AddComponent<Text>();
            text.font = font;
            text.fontSize = size;
            text.alignment = anchor;
            text.color = color;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = 11;
            text.resizeTextMaxSize = size;
            text.raycastTarget = false;
            return text;
        }

        public static SwordOverlayInfo? ResolveAimed(ForgeGameController controller, WorkshopInteractable aimed)
        {
            if (controller == null || controller.Engine == null) return null;

            // When Track A plugs in a resolver, delegate completely (null = not aiming at a sword).
            if (ExternalAimedResolver != null)
            {
                try
                {
                    return ExternalAimedResolver(controller, aimed);
                }
                catch
                {
                    return null;
                }
            }

            ForgeEngine engine = controller.Engine;
            SwordCarryLocation loc = controller.SwordLocation;

            if (aimed == null) return null;

            if (aimed.kind == InteractableKind.SwordRack)
            {
                int swordId = -1;
                if (controller.swordRackStation != null)
                    swordId = controller.swordRackStation.GetSwordIdAtSlot(aimed.slotIndex);
                Sword rackSword = FindSwordById(engine, swordId);
                if (rackSword == null && loc == SwordCarryLocation.OnSwordRack)
                    rackSword = engine.GetSelectedSword();
                if (rackSword != null)
                    return BuildSwordInfo(engine, rackSword, ForgeUiText.LocWestSwordRack);
            }
            else if (aimed.kind == InteractableKind.Anvil && loc == SwordCarryLocation.OnAnvil)
            {
                Sword anvilSword = engine.GetSelectedSword();
                if (anvilSword != null && !anvilSword.OnAltar)
                    return BuildSwordInfo(engine, anvilSword, ForgeUiText.LocAnvil);
            }
            else if (aimed.kind == InteractableKind.DragonAltar || aimed.kind == InteractableKind.TributeBell)
            {
                return BuildAltarSummary(engine);
            }

            return null;
        }

        public static SwordOverlayInfo? ResolveHeld(ForgeGameController controller)
        {
            if (controller == null || controller.Engine == null) return null;
            if (controller.IsVisitingTeammate)
            {
                Sword carried = controller.CoopBridge != null ? controller.CoopBridge.CarriedVisitingSword : null;
                if (carried == null) return null;
                return BuildSwordInfo(controller.Engine, carried, ForgeUiText.LocInHand);
            }
            if (controller.SwordLocation != SwordCarryLocation.InPlayerHand) return null;
            Sword sw = controller.Engine.GetSelectedSword();
            if (sw == null || sw.OnAltar) return null;
            return BuildSwordInfo(controller.Engine, sw, ForgeUiText.LocInHand);
        }

        private static Sword FindSwordById(ForgeEngine engine, int swordId)
        {
            if (engine == null || engine.State == null || engine.State.Swords == null || swordId < 0) return null;
            for (int i = 0; i < engine.State.Swords.Count; i++)
            {
                Sword s = engine.State.Swords[i];
                if (s != null && s.Id == swordId) return s;
            }
            return null;
        }

        private static SwordOverlayInfo BuildSwordInfo(ForgeEngine engine, Sword sword, string locationLabel)
        {
            string name = ResolveSwordName(sword);
            return new SwordOverlayInfo
            {
                SwordId = sword.Id,
                Name = name,
                Level = sword.Level,
                Value = engine.GetSwordValue(sword),
                PreheatLeft = sword.PreheatLeft,
                Preheated = sword.Preheated || sword.PreheatLeft > 0,
                LocationLabel = locationLabel,
                IsAltarSummary = false,
                AltarSwordCount = 0,
                AltarTotalValue = 0,
                DailyQuota = 0,
                AltarDetailLines = null,
                ForgedBy = sword.ForgedBy ?? string.Empty
            };
        }

        private static string ResolveSwordName(Sword sword)
        {
            if (sword == null) return ForgeUiText.SwordFallbackName;
            SwordFormDef form = sword.GetCurrentForm();
            if (form != null && !string.IsNullOrEmpty(form.NameZh)) return form.NameZh;
            return ForgeData.GetSwordTierTitle(sword.Level);
        }

        private static SwordOverlayInfo? BuildAltarSummary(ForgeEngine engine)
        {
            if (engine == null || engine.State == null || engine.State.Swords == null) return null;
            AltarSummary sum = engine.GetAltarSummary();
            if (sum.AltarCount <= 0) return null;

            var lines = new StringBuilder(128);
            for (int i = 0; i < engine.State.Swords.Count; i++)
            {
                Sword s = engine.State.Swords[i];
                if (s == null || !s.OnAltar) continue;
                if (lines.Length > 0) lines.Append('\n');
                lines.Append(ResolveSwordName(s))
                    .Append(" +").Append(s.Level)
                    .Append(" · ")
                    .Append(ForgeUiText.FormatGoldWithUnit(engine.GetSwordValue(s)));
            }

            return new SwordOverlayInfo
            {
                SwordId = -1,
                Name = ForgeUiText.Altar,
                Level = 0,
                Value = sum.TotalTribute,
                PreheatLeft = 0,
                Preheated = false,
                LocationLabel = ForgeUiText.LocAltar,
                IsAltarSummary = true,
                AltarSwordCount = sum.AltarCount,
                AltarTotalValue = sum.TotalTribute,
                DailyQuota = sum.Target,
                AltarDetailLines = lines.ToString()
            };
        }

        private void ShowAimed(SwordOverlayInfo info)
        {
            if (_aimedRoot == null) return;

            bool contentChanged = !_hasLastAimed || !SameAimed(_lastAimed, info);
            _lastAimed = info;
            _hasLastAimed = true;

            _aimedVisible = true;
            _aimedAlpha = 1f;
            if (!_aimedRoot.activeSelf) _aimedRoot.SetActive(true);
            ApplyAimedAlpha();

            if (contentChanged)
            {
                if (info.IsAltarSummary)
                {
                    SetTextIfChanged(_aimedLine1Left, $"贡台 {info.AltarSwordCount} 把");
                    SetTextIfChanged(_aimedLine1Right, string.Empty);
                    SetTextIfChanged(_aimedLine2, $"合计 {ForgeUiText.FormatGoldWithUnit(info.AltarTotalValue)} / 今日贡额 {ForgeUiText.FormatGoldWithUnit(info.DailyQuota)}");
                    SetTextIfChanged(_aimedLine3, string.IsNullOrEmpty(info.AltarDetailLines)
                        ? ForgeUiText.LocAltar
                        : CompactAltarDetails(info.AltarDetailLines));
                }
                else
                {
                    SetTextIfChanged(_aimedLine1Left, info.Name ?? ForgeUiText.SwordFallbackName);
                    SetTextIfChanged(_aimedLine1Right, $"+{info.Level}");
                    SetTextIfChanged(_aimedLine2, $"价值 {ForgeUiText.FormatGoldWithUnit(info.Value)}");
                    SetTextIfChanged(_aimedLine3, BuildMetaLine(info));
                }
            }

            if (_aimedRt != null)
            {
                Vector2 targetPos = new Vector2(0f, AimedCardOffsetY);
                if ((_aimedRt.anchoredPosition - targetPos).sqrMagnitude > 0.01f)
                    _aimedRt.anchoredPosition = targetPos;
            }
        }

        private static bool SameAimed(SwordOverlayInfo a, SwordOverlayInfo b)
        {
            if (a.IsAltarSummary != b.IsAltarSummary) return false;
            if (a.IsAltarSummary)
            {
                return a.AltarSwordCount == b.AltarSwordCount
                    && a.AltarTotalValue == b.AltarTotalValue
                    && a.DailyQuota == b.DailyQuota
                    && string.Equals(a.AltarDetailLines, b.AltarDetailLines, StringComparison.Ordinal);
            }
            return a.SwordId == b.SwordId
                && a.Level == b.Level
                && a.Value == b.Value
                && a.PreheatLeft == b.PreheatLeft
                && a.Preheated == b.Preheated
                && string.Equals(a.Name, b.Name, StringComparison.Ordinal)
                && string.Equals(a.LocationLabel, b.LocationLabel, StringComparison.Ordinal)
                && string.Equals(a.ForgedBy, b.ForgedBy, StringComparison.Ordinal);
        }

        private static string CompactAltarDetails(string details)
        {
            if (string.IsNullOrEmpty(details)) return string.Empty;
            int nl = details.IndexOf('\n');
            if (nl < 0) return details;
            // Keep first two lines so the 96px card stays readable.
            int nl2 = details.IndexOf('\n', nl + 1);
            return nl2 < 0 ? details.Replace("\n", " · ") : details.Substring(0, nl2).Replace("\n", " · ");
        }

        private static string BuildMetaLine(SwordOverlayInfo info)
        {
            bool showPreheat = info.Preheated && info.PreheatLeft > 0;
            bool showLoc = !string.IsNullOrEmpty(info.LocationLabel);
            bool showForgedBy = !string.IsNullOrEmpty(info.ForgedBy);
            string baseLine;
            if (showPreheat && showLoc)
                baseLine = $"预热 剩{info.PreheatLeft}锤 · {info.LocationLabel}";
            else if (showPreheat)
                baseLine = $"预热保护 剩 {info.PreheatLeft} 锤";
            else if (showLoc)
                baseLine = $"所在：{info.LocationLabel}";
            else
                baseLine = string.Empty;

            if (showForgedBy)
            {
                string credit = $"锻造：{info.ForgedBy}";
                return string.IsNullOrEmpty(baseLine) ? credit : $"{credit} · {baseLine}";
            }
            return baseLine;
        }

        private void BeginAimedFadeOut()
        {
            _aimedVisible = false;
            _hasLastAimed = false;
        }

        private void HideAimedImmediate()
        {
            _aimedVisible = false;
            _aimedAlpha = 0f;
            _hasLastAimed = false;
            ApplyAimedAlpha();
            if (_aimedRoot != null) _aimedRoot.SetActive(false);
        }

        private void ApplyAimedAlpha()
        {
            if (_aimedGroup != null) _aimedGroup.alpha = _aimedAlpha;
        }

        private void ShowHeld(SwordOverlayInfo info)
        {
            if (_heldRoot == null || _heldText == null) return;

            bool changed = !_hasLastHeld
                || _lastHeld.SwordId != info.SwordId
                || _lastHeld.Level != info.Level
                || _lastHeld.Value != info.Value
                || _lastHeld.PreheatLeft != info.PreheatLeft
                || _lastHeld.Preheated != info.Preheated
                || !string.Equals(_lastHeld.Name, info.Name, StringComparison.Ordinal)
                || !string.Equals(_lastHeld.ForgedBy, info.ForgedBy, StringComparison.Ordinal);

            if (changed)
            {
                _lastHeld = info;
                _hasLastHeld = true;
                _sb.Length = 0;
                _sb.Append(info.Name ?? ForgeUiText.SwordFallbackName)
                    .Append(" +").Append(info.Level)
                    .Append(" · ").Append(ForgeUiText.FormatGoldWithUnit(info.Value));
                if (!string.IsNullOrEmpty(info.ForgedBy))
                    _sb.Append(" · 锻造：").Append(info.ForgedBy);
                if (info.Preheated && info.PreheatLeft > 0)
                    _sb.Append(" · 预热剩").Append(info.PreheatLeft).Append("锤");
                _heldText.text = _sb.ToString();
            }

            SetHeldVisible(true);
            LayoutHeldCard();
        }

        private void SetHeldVisible(bool visible)
        {
            if (!visible) _hasLastHeld = false;
            if (_heldRoot != null && _heldRoot.activeSelf != visible)
                _heldRoot.SetActive(visible);
        }

        private static void SetTextIfChanged(Text text, string value)
        {
            if (text == null) return;
            if (text.text != value) text.text = value;
        }

        private void LayoutHeldCard()
        {
            if (_heldRt == null) return;
            _heldRt.anchorMin = new Vector2(0.5f, 1f);
            _heldRt.anchorMax = new Vector2(0.5f, 1f);
            _heldRt.pivot = new Vector2(0.5f, 1f);
            float topInset = 0f;
            if (Screen.height > 0)
            {
                Rect sa = Screen.safeArea;
                topInset = Mathf.Max(0f, (Screen.height - sa.yMax) / Screen.height * 720f);
            }
            Vector2 targetPos = new Vector2(0f, -(16f + topInset));
            if ((_heldRt.anchoredPosition - targetPos).sqrMagnitude > 0.01f)
                _heldRt.anchoredPosition = targetPos;
        }

        private void LayoutDirectionHint()
        {
            if (_hintRoot == null || _hintRt == null || !_hintRoot.activeSelf) return;
            Camera cam = Camera.main;
            if (cam == null) return;

            Vector3 viewport = cam.WorldToViewportPoint(_hintWorldPos);
            bool behind = viewport.z < 0.05f;
            if (behind)
            {
                viewport.x = 1f - viewport.x;
                viewport.y = 1f - viewport.y;
            }

            float nx = (viewport.x - 0.5f) * 2f;
            float ny = (viewport.y - 0.5f) * 2f;
            if (behind || viewport.x < 0f || viewport.x > 1f || viewport.y < 0f || viewport.y > 1f)
            {
                float mag = Mathf.Max(0.001f, Mathf.Sqrt(nx * nx + ny * ny));
                nx /= mag;
                ny /= mag;
            }

            float edgeX = Mathf.Clamp(nx * 0.42f, -0.42f, 0.42f);
            float edgeY = Mathf.Clamp(ny * 0.36f, -0.36f, 0.36f);
            RectTransform canvasRt = _canvasRt != null ? _canvasRt : _hintRt.parent as RectTransform;
            float halfW = canvasRt != null ? canvasRt.rect.width * 0.5f : 640f;
            float halfH = canvasRt != null ? canvasRt.rect.height * 0.5f : 360f;
            _hintRt.anchoredPosition = new Vector2(edgeX * halfW * 2f, edgeY * halfH * 2f);

            if (_hintArrow != null)
            {
                // Prefer →/← (present in ForgeChinese.otf) over missing filled triangles.
                string arrow;
                if (Mathf.Abs(nx) >= Mathf.Abs(ny))
                    arrow = nx >= 0f ? "→" : "←";
                else
                    arrow = ny >= 0f ? "上" : "下";
                if (arrow != _lastHintArrow)
                {
                    _lastHintArrow = arrow;
                    _hintArrow.text = arrow;
                }
            }
        }
    }
}
