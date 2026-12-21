using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using ForgeTax.Core;
using ForgeTax.UI;

namespace ForgeTax.Workshop
{
    /// <summary>
    /// Physical 3D Starter Relic Offering Table inside the workshop.
    /// Displays the 3 deduplicated Day-1 starter relics on glowing 3D pedestals with
    /// crisp Chinese world-space plaques (ForgeChinese.otf), replacing the old fullscreen black modal.
    /// </summary>
    public sealed class StarterRelicTableStation : MonoBehaviour
    {
        public GameObject tableVisualRoot;
        public GameObject tableSignRoot;
        public Text tableSignText;
        public GameObject[] pedestalRoots;
        public Transform[] floatingCrystals;
        public Renderer[] crystalRenderers;
        public Light[] pedestalLights;
        public Text[] nameTexts;
        public Text[] descTexts;
        public WorkshopInteractable[] interactables;

        private readonly string[] _slotRelicIds = new string[3];
        private readonly Vector3[] _baseCrystalLocalPos = new Vector3[3];
        private bool _basePosCaptured;
        private bool _activeChoice;

        private void Awake()
        {
            ForgeFontProvider.ApplyFontToHierarchy(gameObject, true);
            CaptureBasePositions();
        }

        private void Start()
        {
            if (!_activeChoice)
            {
                ForgeGameController ctrl = FindObjectOfType<ForgeGameController>();
                if (ctrl != null && ctrl.Engine != null)
                {
                    Refresh(ctrl.Engine);
                }
            }
        }

        private void CaptureBasePositions()
        {
            if (_basePosCaptured || floatingCrystals == null) return;
            for (int i = 0; i < floatingCrystals.Length && i < _baseCrystalLocalPos.Length; i++)
            {
                if (floatingCrystals[i] != null)
                {
                    _baseCrystalLocalPos[i] = floatingCrystals[i].localPosition;
                }
            }
            _basePosCaptured = true;
        }

        public string GetRelicIdForSlot(int slotIndex)
        {
            if (slotIndex < 0 || slotIndex >= _slotRelicIds.Length) return null;
            return _slotRelicIds[slotIndex];
        }

        public void Refresh(ForgeEngine engine)
        {
            if (engine == null) return;
            CaptureBasePositions();

            _activeChoice = engine.State.StarterRelicChoices != null && engine.State.StarterRelicChoices.Count > 0;

            // Once the starter relic is claimed, stop prompting to pick one.
            if (tableSignRoot != null)
            {
                tableSignRoot.SetActive(_activeChoice);
            }
            else if (tableSignText != null)
            {
                tableSignText.text = _activeChoice
                    ? "第 1 天免费初始遗物台（点击 3D 底座拿取）"
                    : "今日初始遗物已领取";
            }

            // Build deduplicated list of up to 3 starter relics
            var uniqueIds = new List<string>(3);
            if (_activeChoice && engine.State.StarterRelicChoices != null)
            {
                for (int i = 0; i < engine.State.StarterRelicChoices.Count; i++)
                {
                    string id = engine.State.StarterRelicChoices[i];
                    if (!string.IsNullOrEmpty(id) && !uniqueIds.Contains(id) && ForgeData.GetRelic(id) != null)
                    {
                        uniqueIds.Add(id);
                    }
                    if (uniqueIds.Count >= 3) break;
                }
            }

            if (pedestalRoots == null) return;
            for (int i = 0; i < pedestalRoots.Length && i < 3; i++)
            {
                bool has = _activeChoice && i < uniqueIds.Count;
                _slotRelicIds[i] = has ? uniqueIds[i] : null;

                if (pedestalRoots[i] != null)
                {
                    pedestalRoots[i].SetActive(has);
                }
                if (pedestalLights != null && i < pedestalLights.Length && pedestalLights[i] != null)
                {
                    pedestalLights[i].enabled = has;
                }

                if (!has) continue;

                RelicDef def = ForgeData.GetRelic(uniqueIds[i]);
                if (def == null) continue;

                if (nameTexts != null && i < nameTexts.Length && nameTexts[i] != null)
                {
                    nameTexts[i].text = def.Name;
                }
                if (descTexts != null && i < descTexts.Length && descTexts[i] != null)
                {
                    descTexts[i].text = def.ShortDesc;
                }
                if (interactables != null && i < interactables.Length && interactables[i] != null)
                {
                    interactables[i].kind = InteractableKind.StarterRelic;
                    interactables[i].slotIndex = i;
                    interactables[i].displayName = def.Name;
                    interactables[i].actionHint = $"{def.Name} · {def.ShortDesc}";
                }
            }
        }

        private void Update()
        {
            if (!_activeChoice || floatingCrystals == null) return;
            float t = Time.time;
            for (int i = 0; i < floatingCrystals.Length && i < _baseCrystalLocalPos.Length; i++)
            {
                Transform tr = floatingCrystals[i];
                if (tr == null || !tr.gameObject.activeInHierarchy) continue;
                Vector3 p = _baseCrystalLocalPos[i];
                p.y += Mathf.Sin(t * 2.2f + i * 1.4f) * 0.045f;
                tr.localPosition = p;
                tr.Rotate(0f, 38f * Time.deltaTime, 0f, Space.Self);
            }
        }
    }
}
