using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using ForgeTax.Multiplayer;

namespace ForgeTax.UI
{
    /// <summary>
    /// Minimal diegetic-first Blacksmith Street HUD overlay (visible ONLY while inside a room):
    /// - Top-center room &amp; bell-ready status pill (tap to open lobby/invite)
    /// - Left-edge compact 信号 &amp; 亮剑 controls (zero visit popup modals — walking through 3D doors handles visiting!)
    /// - Screen-space projected nameplates &amp; showcase/emote bubbles above 3D RemoteBlacksmithAvatars
    /// </summary>
    public sealed class CoopHudOverlay : MonoBehaviour
    {
        private static readonly Color PanelBg = new Color(0.088f, 0.074f, 0.066f, 0.92f);
        private static readonly Color RowBg = new Color(0.125f, 0.106f, 0.094f, 0.95f);
        private static readonly Color Brass = new Color(0.77f, 0.60f, 0.29f, 1f);
        private static readonly Color Ember = new Color(0.91f, 0.72f, 0.38f, 1f);
        private static readonly Color Parchment = new Color(0.96f, 0.91f, 0.84f, 1f);
        private static readonly Color Muted = new Color(0.70f, 0.64f, 0.56f, 1f);
        private static readonly Color ReadyGreen = new Color(0.32f, 0.75f, 0.50f, 1f);

        public static CoopHudOverlay Instance { get; private set; }

        private MinimalHudController _hud;
        private GameObject _root;
        private Font _font;
        private Text _roomPillText;
        private GameObject _emotePanel;
        private bool _emotesExpanded;
        private Button _showcaseBtn;
        private Image _showcaseBtnBg;
        private Text _showcaseBtnLabel;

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

            // Top-center Room / Bell-Ready Pill
            GameObject pillGo = new GameObject("CoopRoomPill", typeof(RectTransform), typeof(Image), typeof(Outline), typeof(Button));
            pillGo.transform.SetParent(_root.transform, false);
            RectTransform prt = pillGo.GetComponent<RectTransform>();
            prt.anchorMin = new Vector2(0.5f, 1f); prt.anchorMax = new Vector2(0.5f, 1f);
            prt.pivot = new Vector2(0.5f, 1f);
            prt.anchoredPosition = new Vector2(0f, -66f);
            prt.sizeDelta = new Vector2(360f, 34f);
            pillGo.GetComponent<Image>().color = PanelBg;
            Outline pOl = pillGo.GetComponent<Outline>();
            pOl.effectColor = Brass; pOl.effectDistance = new Vector2(1.4f, -1.4f);
            pillGo.GetComponent<Button>().onClick.AddListener(() => _hud?.OpenCoopLobbyOverlay());
            _roomPillText = AddText(pillGo.transform, "Label", "铁匠街 · ------", _font, 14, TextAnchor.MiddleCenter, Ember);
            Stretch(_roomPillText.rectTransform, 10f, 3f, -10f, -3f);
            _roomPillText.resizeTextForBestFit = true;
            _roomPillText.resizeTextMinSize = 11;
            _roomPillText.resizeTextMaxSize = 15;

            // Left-edge compact LayoutGroup stack (信号 + 亮剑 only; walking through doors replaces all teleport menus)
            GameObject stackGo = new GameObject("CoopLeftStack", typeof(RectTransform), typeof(VerticalLayoutGroup));
            stackGo.transform.SetParent(_root.transform, false);
            RectTransform srt = stackGo.GetComponent<RectTransform>();
            srt.anchorMin = new Vector2(0f, 0.5f); srt.anchorMax = new Vector2(0f, 0.5f);
            srt.pivot = new Vector2(0f, 0.5f);
            srt.anchoredPosition = new Vector2(20f, 10f);
            srt.sizeDelta = new Vector2(74f, 102f);
            VerticalLayoutGroup stackVlg = stackGo.GetComponent<VerticalLayoutGroup>();
            stackVlg.spacing = 8f;
            stackVlg.childControlWidth = true;
            stackVlg.childControlHeight = true;
            stackVlg.childForceExpandWidth = true;
            stackVlg.childForceExpandHeight = false;

            CreateLeftButton(stackGo.transform, "CoopEmoteToggleBtn", "信号", PanelBg, Brass, Parchment, out _, out _, out _, () =>
            {
                _emotesExpanded = !_emotesExpanded;
                if (_emotePanel != null) _emotePanel.SetActive(_emotesExpanded);
            });

            CreateLeftButton(stackGo.transform, "CoopShowcaseBtn", "亮剑", PanelBg, Brass, Ember, out _showcaseBtn, out _showcaseBtnBg, out _showcaseBtnLabel, () =>
            {
                CoopWorkshopBridge.Instance?.ShowcaseHeldSword();
            });

            _emotePanel = new GameObject("CoopEmotePanel", typeof(RectTransform), typeof(Image), typeof(Outline), typeof(VerticalLayoutGroup));
            _emotePanel.transform.SetParent(_root.transform, false);
            RectTransform ert = _emotePanel.GetComponent<RectTransform>();
            ert.anchorMin = new Vector2(0f, 0.5f); ert.anchorMax = new Vector2(0f, 0.5f);
            ert.pivot = new Vector2(0f, 0.5f);
            ert.anchoredPosition = new Vector2(102f, 10f);
            ert.sizeDelta = new Vector2(152f, 256f);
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
                eb.GetComponent<Image>().color = RowBg;
                eb.GetComponent<Button>().onClick.AddListener(() =>
                {
                    CoopSessionManager.Instance?.SendQuickEmote(eid);
                    _emotesExpanded = false;
                    _emotePanel.SetActive(false);
                });
                Text et = AddText(eb.transform, "Label", CoopConstants.QuickEmotes[i], _font, 14, TextAnchor.MiddleCenter, Parchment);
                Stretch(et.rectTransform, 8f, 3f, -8f, -3f);
                et.resizeTextForBestFit = true;
                et.resizeTextMinSize = 11;
                et.resizeTextMaxSize = 14;
            }
            _emotePanel.SetActive(false);
            _root.SetActive(false);
        }

        private void CreateLeftButton(
            Transform parent, string name, string label, Color bg, Color border, Color textColor,
            out Button btn, out Image img, out Text txt, UnityEngine.Events.UnityAction onClick)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Outline), typeof(Button), typeof(LayoutElement));
            go.transform.SetParent(parent, false);
            LayoutElement le = go.GetComponent<LayoutElement>();
            le.minHeight = 46f;
            le.preferredHeight = 46f;
            img = go.GetComponent<Image>();
            img.color = bg;
            Outline ol = go.GetComponent<Outline>();
            ol.effectColor = border; ol.effectDistance = new Vector2(1.5f, -1.5f);
            btn = go.GetComponent<Button>();
            btn.onClick.AddListener(onClick);
            txt = AddText(go.transform, "Label", label, _font, 16, TextAnchor.MiddleCenter, textColor);
            txt.fontStyle = FontStyle.Bold;
            Stretch(txt.rectTransform, 6f, 3f, -6f, -3f);
            txt.resizeTextForBestFit = true;
            txt.resizeTextMinSize = 12;
            txt.resizeTextMaxSize = 16;
        }

        private void LateUpdate()
        {
            if (_root == null) return;
            var s = CoopSessionManager.Instance;
            bool hideForMenu = _hud != null && _hud.IsMainMenuOrCodexOpen;
            bool active = s != null && s.IsInRoom && !hideForMenu;
            if (_root.activeSelf != active) _root.SetActive(active);
            if (!active) return;

            var bridge = CoopWorkshopBridge.Instance;
            bool hasHeldSword = bridge != null && bridge.GetLocalHeldSword() != null;

            if (_roomPillText != null)
            {
                string ping = s.HasPing ? $"{Mathf.RoundToInt(s.PingMs)}ms" : "...";
                int ready = s.ReadyPlayerCount;
                int total = Mathf.Max(1, s.Players.Count);
                _roomPillText.text = $"铁匠街 {s.RoomCode} · {total}/4 · 敲钟 {ready}/{total} · {ping}";
                _roomPillText.color = ready > 0 ? ReadyGreen : Ember;
            }

            if (_showcaseBtn != null && _showcaseBtnBg != null && _showcaseBtnLabel != null)
            {
                _showcaseBtn.interactable = hasHeldSword;
                _showcaseBtnBg.color = hasHeldSword ? new Color(0.24f, 0.17f, 0.08f, 0.96f) : new Color(0.08f, 0.07f, 0.06f, 0.72f);
                _showcaseBtnLabel.color = hasHeldSword ? Ember : Muted;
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
                    go.GetComponent<Image>().color = new Color(0.08f, 0.065f, 0.055f, 0.88f);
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
                bool visible = sp.z > 0.25f && sp.z < 26f && sp.x >= 0f && sp.x <= Screen.width && sp.y >= 0f && sp.y <= Screen.height;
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
                        np.sizeDelta = new Vector2(hasEmote ? 236f : 124f, hasEmote ? 34f : 26f);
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
