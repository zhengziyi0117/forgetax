using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using ForgeTax.Multiplayer;

namespace ForgeTax.UI
{
    /// <summary>
    /// Minimal in-workshop Co-op HUD overlay (visible ONLY while inside a room):
    /// - Top-center room pill (code, player count, RTT ping — tap to open lobby)
    /// - Latency-compensated Sync Resonance countdown bar when teammate just struck the anvil
    /// - Collapsible preset Quick Signals bar (6 preset workshop signals, zero free-text chat)
    /// - Screen-space projected nameplates &amp; emote bubbles above 3D RemoteBlacksmithAvatars
    /// </summary>
    public sealed class CoopHudOverlay : MonoBehaviour
    {
        private static readonly Color PanelBg = new Color(0.088f, 0.074f, 0.066f, 0.90f);
        private static readonly Color Brass = new Color(0.77f, 0.60f, 0.29f, 1f);
        private static readonly Color Ember = new Color(0.96f, 0.68f, 0.24f, 1f);
        private static readonly Color Parchment = new Color(0.96f, 0.91f, 0.84f, 1f);

        public static CoopHudOverlay Instance { get; private set; }

        private MinimalHudController _hud;
        private GameObject _root;
        private Font _font;
        private Text _roomPillText;
        private GameObject _resonanceRoot;
        private Image _resonanceFill;
        private Text _resonanceText;
        private GameObject _emotePanel;
        private bool _emotesExpanded;

        private readonly Dictionary<string, RectTransform> _nameplates = new Dictionary<string, RectTransform>();
        private RectTransform _canvasRect;

        public static CoopHudOverlay EnsureOn(MinimalHudController hud)
        {
            if (hud == null) return null;
            CoopHudOverlay overlay = Instance != null ? Instance : hud.GetComponent<CoopHudOverlay>();
            if (overlay == null) overlay = hud.gameObject.AddComponent<CoopHudOverlay>();
            overlay._hud = hud;
            overlay.EnsureBuilt(hud);
            return overlay;
        }

        private void Awake() => Instance = this;

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void EnsureBuilt(MinimalHudController hud)
        {
            if (_root != null) return;
            _font = ForgeFontProvider.GetFont();
            _canvasRect = hud.GetComponent<RectTransform>();

            _root = new GameObject("CoopHudOverlay", typeof(RectTransform));
            _root.transform.SetParent(hud.transform, false);
            RectTransform rt = _root.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
            _root.transform.SetSiblingIndex(Mathf.Max(0, hud.transform.childCount - 1));

            // Top-center Room Pill (below safe area / clear of objective banner & WeChat capsule)
            GameObject pillGo = new GameObject("CoopRoomPill", typeof(RectTransform), typeof(Image), typeof(Outline), typeof(Button));
            pillGo.transform.SetParent(_root.transform, false);
            RectTransform prt = pillGo.GetComponent<RectTransform>();
            prt.anchorMin = new Vector2(0.5f, 1f); prt.anchorMax = new Vector2(0.5f, 1f);
            prt.pivot = new Vector2(0.5f, 1f);
            prt.anchoredPosition = new Vector2(0f, -66f);
            prt.sizeDelta = new Vector2(284f, 32f);
            pillGo.GetComponent<Image>().color = PanelBg;
            Outline pOl = pillGo.GetComponent<Outline>();
            pOl.effectColor = Brass; pOl.effectDistance = new Vector2(1.2f, -1.2f);
            pillGo.GetComponent<Button>().onClick.AddListener(() => _hud?.OpenCoopLobbyOverlay());
            _roomPillText = AddText(pillGo.transform, "Label", "共锻 · ------", _font, 14, TextAnchor.MiddleCenter, Ember);
            Stretch(_roomPillText.rectTransform, 8f, 0f, -8f, 0f);
            _roomPillText.resizeTextForBestFit = true;
            _roomPillText.resizeTextMinSize = 11;
            _roomPillText.resizeTextMaxSize = 14;

            // Sync Resonance Countdown Strip (appears right under room pill when teammate struck recently)
            _resonanceRoot = new GameObject("CoopResonanceStrip", typeof(RectTransform), typeof(Image), typeof(Outline));
            _resonanceRoot.transform.SetParent(_root.transform, false);
            RectTransform rrt = _resonanceRoot.GetComponent<RectTransform>();
            rrt.anchorMin = new Vector2(0.5f, 1f); rrt.anchorMax = new Vector2(0.5f, 1f);
            rrt.pivot = new Vector2(0.5f, 1f);
            rrt.anchoredPosition = new Vector2(0f, -104f);
            rrt.sizeDelta = new Vector2(340f, 36f);
            _resonanceRoot.GetComponent<Image>().color = new Color(0.18f, 0.11f, 0.05f, 0.94f);
            Outline rOl = _resonanceRoot.GetComponent<Outline>();
            rOl.effectColor = Ember; rOl.effectDistance = new Vector2(1.5f, -1.5f);

            GameObject fillGo = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            fillGo.transform.SetParent(_resonanceRoot.transform, false);
            RectTransform frt = fillGo.GetComponent<RectTransform>();
            frt.anchorMin = new Vector2(0f, 0f); frt.anchorMax = new Vector2(1f, 0.18f);
            frt.offsetMin = Vector2.zero; frt.offsetMax = Vector2.zero;
            _resonanceFill = fillGo.GetComponent<Image>();
            _resonanceFill.color = Ember;
            _resonanceFill.raycastTarget = false;

            _resonanceText = AddText(_resonanceRoot.transform, "Label", "⚡ 立即接锤触发【双锤合鸣】！", _font, 15, TextAnchor.MiddleCenter, Parchment);
            _resonanceText.fontStyle = FontStyle.Bold;
            Stretch(_resonanceText.rectTransform, 8f, 4f, -8f, -2f);
            _resonanceRoot.SetActive(false);

            // Collapsible Quick Signals button (left edge, clear of joystick & right thumb column)
            GameObject toggleGo = new GameObject("CoopEmoteToggleBtn", typeof(RectTransform), typeof(Image), typeof(Outline), typeof(Button));
            toggleGo.transform.SetParent(_root.transform, false);
            RectTransform trt = toggleGo.GetComponent<RectTransform>();
            trt.anchorMin = new Vector2(0f, 0.5f); trt.anchorMax = new Vector2(0f, 0.5f);
            trt.pivot = new Vector2(0f, 0.5f);
            trt.anchoredPosition = new Vector2(20f, 0f);
            trt.sizeDelta = new Vector2(68f, 44f);
            toggleGo.GetComponent<Image>().color = PanelBg;
            Outline tOl = toggleGo.GetComponent<Outline>();
            tOl.effectColor = Brass; tOl.effectDistance = new Vector2(1.5f, -1.5f);
            toggleGo.GetComponent<Button>().onClick.AddListener(() =>
            {
                _emotesExpanded = !_emotesExpanded;
                if (_emotePanel != null) _emotePanel.SetActive(_emotesExpanded);
            });
            Text tTxt = AddText(toggleGo.transform, "Label", "信号", _font, 16, TextAnchor.MiddleCenter, Parchment);
            Stretch(tTxt.rectTransform, 4f, 0f, -4f, 0f);

            _emotePanel = new GameObject("CoopEmotePanel", typeof(RectTransform), typeof(Image), typeof(Outline), typeof(VerticalLayoutGroup));
            _emotePanel.transform.SetParent(_root.transform, false);
            RectTransform ert = _emotePanel.GetComponent<RectTransform>();
            ert.anchorMin = new Vector2(0f, 0.5f); ert.anchorMax = new Vector2(0f, 0.5f);
            ert.pivot = new Vector2(0f, 0.5f);
            ert.anchoredPosition = new Vector2(96f, 0f);
            ert.sizeDelta = new Vector2(138f, 240f);
            _emotePanel.GetComponent<Image>().color = PanelBg;
            Outline eOl = _emotePanel.GetComponent<Outline>();
            eOl.effectColor = Brass; eOl.effectDistance = new Vector2(1.5f, -1.5f);
            VerticalLayoutGroup vlg = _emotePanel.GetComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(6, 6, 6, 6);
            vlg.spacing = 4f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = true;

            for (int i = 0; i < CoopConstants.QuickEmotes.Length; i++)
            {
                int eid = i;
                GameObject eb = new GameObject($"Emote_{i}", typeof(RectTransform), typeof(Image), typeof(Button));
                eb.transform.SetParent(_emotePanel.transform, false);
                eb.GetComponent<Image>().color = new Color(0.16f, 0.13f, 0.11f, 0.96f);
                eb.GetComponent<Button>().onClick.AddListener(() =>
                {
                    CoopSessionManager.Instance?.SendQuickEmote(eid);
                    _emotesExpanded = false;
                    _emotePanel.SetActive(false);
                });
                Text et = AddText(eb.transform, "Label", CoopConstants.QuickEmotes[i], _font, 14, TextAnchor.MiddleCenter, Parchment);
                Stretch(et.rectTransform, 6f, 0f, -6f, 0f);
                et.resizeTextForBestFit = true;
                et.resizeTextMinSize = 11;
                et.resizeTextMaxSize = 14;
            }
            _emotePanel.SetActive(false);
            _root.SetActive(false);
        }

        private void LateUpdate()
        {
            if (_root == null) return;
            var s = CoopSessionManager.Instance;
            bool hideForMenu = _hud != null && _hud.IsMainMenuOrCodexOpen;
            bool active = s != null && s.IsInRoom && !hideForMenu;
            if (_root.activeSelf != active) _root.SetActive(active);
            if (!active) return;

            if (_roomPillText != null)
            {
                string ping = s.HasPing ? $"{Mathf.RoundToInt(s.PingMs)}ms" : "...";
                _roomPillText.text = $"共锻 {s.RoomCode} · {s.Players.Count}/4 · {ping}";
            }

            bool resActive = s.IsResonanceActiveForLocalPlayer;
            if (_resonanceRoot != null)
            {
                if (_resonanceRoot.activeSelf != resActive) _resonanceRoot.SetActive(resActive);
                if (resActive)
                {
                    float norm = s.ResonanceRemainingNormalized;
                    if (_resonanceFill != null)
                    {
                        var rt = _resonanceFill.rectTransform;
                        rt.anchorMax = new Vector2(Mathf.Clamp01(norm), 0.18f);
                    }
                    if (_resonanceText != null)
                    {
                        _resonanceText.text = $"⚡ {s.LastStrikerName} 余韵 · 快接锤触发双锤合鸣！";
                    }
                }
            }

            UpdateNameplates();
        }

        private void UpdateNameplates()
        {
            var bridge = CoopWorkshopBridge.Instance;
            Camera cam = Camera.main;
            if (bridge == null || cam == null || _canvasRect == null) return;

            var seen = new HashSet<string>();
            foreach (var kv in bridge.Avatars)
            {
                var av = kv.Value;
                if (av == null) continue;
                seen.Add(kv.Key);

                if (!_nameplates.TryGetValue(kv.Key, out RectTransform np) || np == null)
                {
                    GameObject go = new GameObject($"Nameplate_{kv.Key}", typeof(RectTransform), typeof(Image), typeof(Outline));
                    go.transform.SetParent(_root.transform, false);
                    go.transform.SetAsFirstSibling();
                    go.GetComponent<Image>().color = new Color(0.08f, 0.065f, 0.055f, 0.86f);
                    go.GetComponent<Image>().raycastTarget = false;
                    Outline ol = go.GetComponent<Outline>();
                    ol.effectColor = av.AccentColor; ol.effectDistance = new Vector2(1.2f, -1.2f);
                    np = go.GetComponent<RectTransform>();
                    np.sizeDelta = new Vector2(138f, 28f);
                    Text t = AddText(go.transform, "Label", av.Nickname, _font, 13, TextAnchor.MiddleCenter, Parchment);
                    Stretch(t.rectTransform, 6f, 0f, -6f, 0f);
                    t.resizeTextForBestFit = true;
                    t.resizeTextMinSize = 10;
                    t.resizeTextMaxSize = 13;
                    _nameplates[kv.Key] = np;
                }

                Vector3 sp = cam.WorldToScreenPoint(av.HeadWorldPosition);
                bool visible = sp.z > 0.25f && sp.x >= 0f && sp.x <= Screen.width && sp.y >= 0f && sp.y <= Screen.height;
                np.gameObject.SetActive(visible);
                if (visible && RectTransformUtility.ScreenPointToLocalPointInRectangle(_canvasRect, sp, null, out Vector2 localPt))
                {
                    np.anchoredPosition = localPt;
                    Text lbl = np.GetComponentInChildren<Text>(true);
                    if (lbl != null)
                    {
                        bool hasEmote = !string.IsNullOrEmpty(av.ActiveEmoteText);
                        lbl.text = hasEmote ? av.ActiveEmoteText : av.Nickname;
                        lbl.color = hasEmote ? Ember : Parchment;
                        np.sizeDelta = new Vector2(hasEmote ? 156f : 124f, hasEmote ? 32f : 26f);
                    }
                }
            }

            var stale = new List<string>();
            foreach (var kv in _nameplates)
            {
                if (!seen.Contains(kv.Key)) stale.Add(kv.Key);
            }
            for (int i = 0; i < stale.Count; i++)
            {
                if (_nameplates[stale[i]] != null) Destroy(_nameplates[stale[i]].gameObject);
                _nameplates.Remove(stale[i]);
            }
        }

        private static void Stretch(RectTransform rt, float l, float b, float r, float t)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(l, b); rt.offsetMax = new Vector2(r, t);
        }

        private static Text AddText(Transform parent, string name, string content, Font font, int size, TextAnchor align, Color color)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            Text t = go.GetComponent<Text>();
            t.font = font; t.fontSize = size; t.alignment = align;
            t.color = color; t.text = content; t.raycastTarget = false;
            return t;
        }
    }
}
