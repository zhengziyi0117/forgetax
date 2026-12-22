using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using ForgeTax.Core;
using ForgeTax.UI;

namespace ForgeTax.Workshop
{
    /// <summary>
    /// Dual-mode West-Wall 2-Tier 8+1 Slot Wooden Relic Shelf:
    /// - Day-1 Starter Choice Mode: 3 deduplicated starter relics on slots 0..2 for picking 1.
    /// - Equipped Relic Showcase Mode: displays all equipped relics (slots 0..7 on the 2x4 shelf,
    ///   plus slot 8 on the right-side credit-stand extension bracket when ExtraRelicSlots > 0)
    ///   with their unique 3D sculpted models seated flush (+0.002m) on stone pads, rarity glow rings
    ///   via MaterialPropertyBlock (zero material leaks), and 2 warm shelf lights.
    /// </summary>
    public sealed class StarterRelicTableStation : MonoBehaviour
    {
        public const int MaxEquippedDisplaySlots = 9;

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
        private readonly string[] _slotModelKeys = new string[3];
        private readonly Vector3[] _baseCrystalLocalPos = new Vector3[3];
        private bool _basePosCaptured;
        private bool _activeChoice;
        private readonly List<string> _uniqueIds = new List<string>(3);

        // v25 Equipped 8+1 Shelf runtime state (attached without modifying WorkshopMain.unity)
        private GameObject _equippedShelfRoot;
        private readonly GameObject[] _equippedSlotRoots = new GameObject[MaxEquippedDisplaySlots];
        private readonly Transform[] _equippedModelAnchors = new Transform[MaxEquippedDisplaySlots];
        private readonly Renderer[] _equippedRingRenderers = new Renderer[MaxEquippedDisplaySlots];
        private readonly WorkshopInteractable[] _equippedInteractables = new WorkshopInteractable[MaxEquippedDisplaySlots];
        private readonly BoxCollider[] _equippedColliders = new BoxCollider[MaxEquippedDisplaySlots];
        private readonly string[] _equippedRelicIds = new string[MaxEquippedDisplaySlots];
        private readonly bool[] _pendingArrival = new bool[MaxEquippedDisplaySlots];
        private readonly Coroutine[] _popRoutines = new Coroutine[MaxEquippedDisplaySlots];
        private readonly GameObject[] _persistentTopPads = new GameObject[3];
        private const float ShelfRelicExtent = 0.50f; // larger on-shelf display so claimed relics read clearly
        // v25 review: iron_comb is wide and low; scale it so its width nearly fills the 0.46 m stone pad and its
        // teeth read clearly (relative to the pad, like the relics in ref_04_relic).
        private const float ShelfIronCombExtent = 0.80f;

        private static float ShelfExtentFor(string relicId)
        {
            return relicId == "iron_comb" ? ShelfIronCombExtent : ShelfRelicExtent;
        }
        private GameObject _creditStandExtensionRoot;
        private Light _topShelfLight;
        private Light _botShelfLight;
        private Light _frontFillLight;
        private bool _equippedShelfBuilt;

        private static readonly Vector3[] SlotLocalPadTops = new Vector3[MaxEquippedDisplaySlots]
        {
            new Vector3(-0.84f, 1.368f, 0f), // 0 top-left
            new Vector3(-0.28f, 1.368f, 0f), // 1 top-mid-left
            new Vector3( 0.28f, 1.368f, 0f), // 2 top-mid-right
            new Vector3( 0.84f, 1.368f, 0f), // 3 top-right
            new Vector3(-0.84f, 0.748f, 0f), // 4 bot-left
            new Vector3(-0.28f, 0.748f, 0f), // 5 bot-mid-left
            new Vector3( 0.28f, 0.748f, 0f), // 6 bot-mid-right
            new Vector3( 0.84f, 0.748f, 0f), // 7 bot-right
            new Vector3( 1.36f, 1.368f, 0f), // 8 credit stand extension
        };

        private void Awake()
        {
            ForgeFontProvider.ApplyFontToHierarchy(gameObject, true);
            CaptureBasePositions();
            EnsureEquippedShelfBuilt();
            ApplyShelfPolish();
        }


        private void Start()
        {
            ForgeGameController ctrl = FindObjectOfType<ForgeGameController>();
            if (ctrl != null && ctrl.Engine != null)
            {
                Refresh(ctrl.Engine);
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

        public static string GetRelicMeshKey(string relicId) => RelicModelLibrary.GetRelicMeshKey(relicId);

        public string GetRelicIdForSlot(int slotIndex)
        {
            if (slotIndex < 0 || slotIndex >= _slotRelicIds.Length) return null;
            return _slotRelicIds[slotIndex];
        }

        public string GetEquippedRelicIdAtSlot(int slotIndex)
        {
            if (slotIndex < 0 || slotIndex >= _equippedRelicIds.Length) return null;
            return _equippedRelicIds[slotIndex];
        }

        public GameObject GetEquippedSlotRoot(int slotIndex)
        {
            if (slotIndex < 0 || slotIndex >= _equippedSlotRoots.Length) return null;
            return _equippedSlotRoots[slotIndex];
        }

        /// <summary>Returns the world-space center on top of the stone pad for shelf slot 0..8.</summary>
        public Vector3 GetSlotWorldPosition(int slotIndex)
        {
            int idx = Mathf.Clamp(slotIndex, 0, MaxEquippedDisplaySlots - 1);
            return transform.TransformPoint(SlotLocalPadTops[idx]);
        }

        /// <summary>Temporarily hides a slot's 3D model while the purchase orb is in flight.</summary>
        public void SetSlotPendingArrival(int slotIndex, bool pending)
        {
            if (slotIndex < 0 || slotIndex >= MaxEquippedDisplaySlots) return;
            _pendingArrival[slotIndex] = pending;
            if (_equippedModelAnchors[slotIndex] != null)
            {
                _equippedModelAnchors[slotIndex].gameObject.SetActive(!pending && !string.IsNullOrEmpty(_equippedRelicIds[slotIndex]));
            }
        }

        /// <summary>Plays a crisp 0.22s elastic scale pop (0 -> 1.12 -> 1.0) when a purchased relic lands on its pad.</summary>
        public void PlaySlotArrivalPop(int slotIndex)
        {
            if (slotIndex < 0 || slotIndex >= MaxEquippedDisplaySlots) return;
            Transform anchor = _equippedModelAnchors[slotIndex];
            if (anchor == null) return;
            anchor.gameObject.SetActive(true);
            if (!Application.isPlaying || !isActiveAndEnabled)
            {
                anchor.localScale = Vector3.one;
                return;
            }
            if (_popRoutines[slotIndex] != null) StopCoroutine(_popRoutines[slotIndex]);
            _popRoutines[slotIndex] = StartCoroutine(ArrivalPopRoutine(slotIndex, anchor));
        }

        private IEnumerator ArrivalPopRoutine(int slotIndex, Transform anchor)
        {
            const float dur = 0.22f;
            float elapsed = 0f;
            while (elapsed < dur)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / dur);
                float sc = t < 0.68f
                    ? Mathf.Lerp(0.05f, 1.12f, t / 0.68f)
                    : Mathf.Lerp(1.12f, 1.0f, (t - 0.68f) / 0.32f);
                if (anchor != null) anchor.localScale = Vector3.one * sc;
                yield return null;
            }
            if (anchor != null) anchor.localScale = Vector3.one;
            _popRoutines[slotIndex] = null;
        }


        // ---- v25 review fixes: reddish post top -> shelf wood colour; 抽签表 cells show × / + ----
        private bool _shelfPolishDone;
        private static MaterialPropertyBlock _shelfPolishMpb;

        private bool _postRTrimmed;
        private void ApplyShelfPolish()
        {
            if (_shelfPolishDone) return;
            Transform post = transform.Find("RelicShelf_PostR");
            Transform plank = transform.Find("RelicShelf_TopPlank");
            if (post != null && plank != null)
            {
                Renderer postR = post.GetComponent<Renderer>();
                Renderer plankR = plank.GetComponent<Renderer>();
                if (postR != null && plankR != null && plankR.sharedMaterial != null)
                {
                    // share the plank's wood material, and neutralise any warm tint via MPB
                    postR.sharedMaterial = plankR.sharedMaterial;
                    if (_shelfPolishMpb == null) _shelfPolishMpb = new MaterialPropertyBlock();
                    plankR.GetPropertyBlock(_shelfPolishMpb);
                    postR.SetPropertyBlock(_shelfPolishMpb);
                }
                // The post top sticks out above the top plank and its lit top face reads reddish.
                // Lower it at runtime so it ends flush with the plank top (scene untouched).
                if (plank != null && !_postRTrimmed)
                {
                    _postRTrimmed = true;
                    float plankTop = plank.localPosition.y + plank.localScale.y * 0.5f;
                    float postBottom = post.localPosition.y - post.localScale.y * 0.5f;
                    float postTop = post.localPosition.y + post.localScale.y * 0.5f;
                    if (postTop > plankTop + 0.001f)
                    {
                        float newH = plankTop - postBottom;
                        Vector3 sc = post.localScale; sc.y = newH; post.localScale = sc;
                        Vector3 lp = post.localPosition; lp.y = postBottom + newH * 0.5f; post.localPosition = lp;
                    }
                }
            }

            Transform lots = transform.Find("DrawLotsChart_Canvas");
            if (lots != null)
            {
                // Reference ref_04_relic: 破坏 ends with red ×, other rows end with green + marks.
                string[] marks =
                {
                    "□□□□□<color=#B8322A>×</color><color=#B8322A>×</color><color=#B8322A>×</color><color=#B8322A>×</color>",
                    "□□<color=#2E8B57>＋</color>",
                    "□□□□□<color=#2E8B57>＋</color><color=#2E8B57>＋</color><color=#2E8B57>＋</color><color=#2E8B57>＋</color><color=#2E8B57>＋</color>",
                    "□□□□□□□□□□□□<color=#2E8B57>＋</color>",
                    "□□<color=#2E8B57>＋</color><color=#2E8B57>＋</color><color=#2E8B57>＋</color><color=#2E8B57>＋</color><color=#2E8B57>＋</color><color=#2E8B57>＋</color><color=#2E8B57>＋</color><color=#2E8B57>＋</color><color=#2E8B57>＋</color><color=#2E8B57>＋</color><color=#2E8B57>＋</color><color=#2E8B57>＋</color><color=#2E8B57>＋</color><color=#2E8B57>＋</color><color=#2E8B57>＋</color><color=#2E8B57>＋</color><color=#2E8B57>＋</color><color=#2E8B57>＋</color><color=#2E8B57>＋</color>",
                };
                for (int r = 0; r < marks.Length; r++)
                {
                    Transform row = lots.Find("LotRow_" + r);
                    UnityEngine.UI.Text t = row != null ? row.GetComponent<UnityEngine.UI.Text>() : null;
                    if (t == null || string.IsNullOrEmpty(t.text) || t.text.Contains("<color")) continue;
                    string src = t.text;
                    int first = src.IndexOf('□');
                    int last = src.LastIndexOf('□');
                    if (first < 0) continue;
                    t.supportRichText = true;
                    t.text = src.Substring(0, first) + marks[r] + src.Substring(last + 1);
                }
            }
            _shelfPolishDone = post != null || lots != null;
        }

        private void EnsureEquippedShelfBuilt()
        {
            if (_equippedShelfBuilt && _equippedShelfRoot != null) return;

            Transform existing = transform.Find("EquippedRelicShelf_v25");
            if (existing != null)
            {
                if (Application.isPlaying) Destroy(existing.gameObject);
                else DestroyImmediate(existing.gameObject);
            }

            _equippedShelfRoot = new GameObject("EquippedRelicShelf_v25");
            _equippedShelfRoot.transform.SetParent(transform, false);

            // Reuse exact shared stone & wood materials already on the shelf so zero materials are leaked.
            Material stoneMat = FindSharedMatOnChild("RelicPad_T0_S3") ?? RelicModelLibrary.GetSharedPartMaterial("stone");
            Material woodMat = FindSharedMatOnChild("RelicShelf_TopPlank") ?? RelicModelLibrary.GetSharedPartMaterial("wood");

            // Persistent stone pads for top slots 0..2 (WorkshopSceneBuilder skipped them because starter pedestals had their own).
            for (int i = 0; i < 3; i++)
            {
                GameObject pad = GameObject.CreatePrimitive(PrimitiveType.Cube);
                pad.name = "EquippedTopPad_" + i;
                pad.transform.SetParent(_equippedShelfRoot.transform, false);
                pad.transform.localPosition = new Vector3(-0.84f + i * 0.56f, 1.355f, 0f);
                pad.transform.localScale = new Vector3(0.46f, 0.025f, 0.42f);
                Collider pc = pad.GetComponent<Collider>();
                if (pc != null) pc.enabled = false;
                Renderer pr = pad.GetComponent<Renderer>();
                if (pr != null) pr.sharedMaterial = stoneMat;
                _persistentTopPads[i] = pad;
            }

            // Slot 8 credit-stand extension bracket on upper right (activated only when ExtraRelicSlots > 0)
            _creditStandExtensionRoot = new GameObject("CreditStandExtension_Slot8");
            _creditStandExtensionRoot.transform.SetParent(_equippedShelfRoot.transform, false);
            GameObject extPlank = GameObject.CreatePrimitive(PrimitiveType.Cube);
            extPlank.name = "CreditShelf_Plank";
            extPlank.transform.SetParent(_creditStandExtensionRoot.transform, false);
            extPlank.transform.localPosition = new Vector3(1.36f, 1.30f, 0f);
            extPlank.transform.localScale = new Vector3(0.48f, 0.08f, 0.52f);
            if (extPlank.GetComponent<Collider>() != null) extPlank.GetComponent<Collider>().enabled = false;
            if (extPlank.GetComponent<Renderer>() != null) extPlank.GetComponent<Renderer>().sharedMaterial = woodMat;

            GameObject extPad = GameObject.CreatePrimitive(PrimitiveType.Cube);
            extPad.name = "CreditShelf_Pad";
            extPad.transform.SetParent(_creditStandExtensionRoot.transform, false);
            extPad.transform.localPosition = new Vector3(1.36f, 1.355f, 0f);
            extPad.transform.localScale = new Vector3(0.44f, 0.025f, 0.40f);
            if (extPad.GetComponent<Collider>() != null) extPad.GetComponent<Collider>().enabled = false;
            if (extPad.GetComponent<Renderer>() != null) extPad.GetComponent<Renderer>().sharedMaterial = stoneMat;
            _creditStandExtensionRoot.SetActive(false);

            // 2 warm shelf lights (top + bottom tier) — no per-slot lights
            _topShelfLight = CreateShelfLight("ShelfWarmLight_Top", new Vector3(0f, 1.92f, -0.45f));
            _botShelfLight = CreateShelfLight("ShelfWarmLight_Bot", new Vector3(0f, 1.18f, -0.45f));
            // v25 polish: front fill so dark iron relics (e.g. 铁梳) read clearly against the dark west wall
            _frontFillLight = CreateShelfLight("ShelfFrontFillLight_v25", new Vector3(1.25f, 1.55f, 0f));
            _frontFillLight.intensity = 5.0f;
            _frontFillLight.range = 4.2f;

            Mesh ringMesh = RelicModelLibrary.GetOrCreateSlotRingMesh();
            Material ringMat = RelicModelLibrary.GetSharedSlotRingMaterial();

            for (int i = 0; i < MaxEquippedDisplaySlots; i++)
            {
                GameObject slotRoot = new GameObject("EquippedRelicSlot_" + i);
                slotRoot.transform.SetParent(_equippedShelfRoot.transform, false);
                slotRoot.transform.localPosition = SlotLocalPadTops[i];
                slotRoot.transform.localRotation = Quaternion.identity;

                // Rarity glow base ring
                GameObject ringGo = new GameObject("RelicSlotRing_" + i);
                ringGo.transform.SetParent(slotRoot.transform, false);
                ringGo.transform.localPosition = Vector3.zero;
                MeshFilter rmf = ringGo.AddComponent<MeshFilter>();
                rmf.sharedMesh = ringMesh;
                MeshRenderer rmr = ringGo.AddComponent<MeshRenderer>();
                rmr.sharedMaterial = ringMat;
                rmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                rmr.receiveShadows = false;
                ringGo.SetActive(false);

                // Model anchor
                GameObject anchor = new GameObject("ModelAnchor");
                anchor.transform.SetParent(slotRoot.transform, false);
                anchor.transform.localPosition = Vector3.zero;
                anchor.transform.localRotation = Quaternion.identity;

                // Interactive hover/tap collider
                BoxCollider bc = slotRoot.AddComponent<BoxCollider>();
                bc.center = new Vector3(0f, 0.24f, 0f);
                bc.size = i == 8 ? new Vector3(0.44f, 0.56f, 0.44f) : new Vector3(0.48f, 0.56f, 0.44f);
                bc.enabled = false;

                WorkshopInteractable wi = slotRoot.AddComponent<WorkshopInteractable>();
                wi.kind = InteractableKind.EquippedRelicSlot;
                wi.slotIndex = i;

                _equippedSlotRoots[i] = slotRoot;
                _equippedModelAnchors[i] = anchor.transform;
                _equippedRingRenderers[i] = rmr;
                _equippedColliders[i] = bc;
                _equippedInteractables[i] = wi;
                slotRoot.SetActive(false);
            }

            _equippedShelfBuilt = true;
        }

        private Light CreateShelfLight(string lightName, Vector3 localPos)
        {
            GameObject go = new GameObject(lightName);
            go.transform.SetParent(_equippedShelfRoot.transform, false);
            go.transform.localPosition = localPos;
            Light lt = go.AddComponent<Light>();
            lt.type = LightType.Point;
            lt.color = new Color(1.0f, 0.894f, 0.737f); // #FFE4BC
            lt.intensity = 2.4f;
            lt.range = 3.6f;
            lt.shadows = LightShadows.None;
            return lt;
        }

        private Material FindSharedMatOnChild(string childName)
        {
            Transform t = transform.Find(childName);
            if (t == null) return null;
            Renderer r = t.GetComponent<Renderer>();
            return r != null ? r.sharedMaterial : null;
        }

        public void Refresh(ForgeEngine engine)
        {
            if (engine == null) return;
            CaptureBasePositions();
            EnsureEquippedShelfBuilt();
            ApplyShelfPolish();

            _activeChoice = engine.State.StarterRelicChoices != null && engine.State.StarterRelicChoices.Count > 0;

            if (tableSignRoot != null)
            {
                tableSignRoot.SetActive(false); // v19 P0: shelf front sign removed
            }

            // 1. Starter Relic 3-pick mode (Day 1 before claiming)
            _uniqueIds.Clear();
            if (_activeChoice && engine.State.StarterRelicChoices != null)
            {
                for (int i = 0; i < engine.State.StarterRelicChoices.Count; i++)
                {
                    string id = engine.State.StarterRelicChoices[i];
                    if (!string.IsNullOrEmpty(id) && !_uniqueIds.Contains(id) && ForgeData.GetRelic(id) != null)
                    {
                        _uniqueIds.Add(id);
                    }
                    if (_uniqueIds.Count >= 3) break;
                }
            }

            if (pedestalRoots != null)
            {
                for (int i = 0; i < pedestalRoots.Length && i < 3; i++)
                {
                    bool has = _activeChoice && i < _uniqueIds.Count;
                    _slotRelicIds[i] = has ? _uniqueIds[i] : null;

                    if (pedestalRoots[i] != null) pedestalRoots[i].SetActive(has);
                    if (pedestalLights != null && i < pedestalLights.Length && pedestalLights[i] != null)
                    {
                        pedestalLights[i].enabled = has;
                    }
                    if (!has) continue;

                    RelicDef def = ForgeData.GetRelic(_uniqueIds[i]);
                    if (def == null) continue;

                    ApplyStarterRelicObjModel(i, _uniqueIds[i]);

                    if (nameTexts != null && i < nameTexts.Length && nameTexts[i] != null) nameTexts[i].text = def.Name;
                    if (descTexts != null && i < descTexts.Length && descTexts[i] != null) descTexts[i].text = def.ShortDesc;
                    if (interactables != null && i < interactables.Length && interactables[i] != null)
                    {
                        interactables[i].kind = InteractableKind.StarterRelic;
                        interactables[i].slotIndex = i;
                        interactables[i].relicId = _uniqueIds[i];
                        interactables[i].displayName = def.Name;
                        interactables[i].actionHint = $"{def.Name} · {def.ShortDesc}";
                    }
                }
            }

            // 2. Equipped Relic 8+1 Showcase Mode (whenever not picking starter relic, or for slots >= 3)
            RefreshEquippedShelf(engine);
        }

        private void RefreshEquippedShelf(ForgeEngine engine)
        {
            List<string> equipped = engine.State.Relics;
            int equippedCount = equipped != null ? equipped.Count : 0;
            int maxSlots = ForgeData.GetMaxRelicSlots(engine.State.ExtraRelicSlots);
            bool showCreditSlot = engine.State.ExtraRelicSlots > 0 || equippedCount > 8;

            // Show persistent stone pads for top slots 0..2 whenever starter pedestals are hidden
            for (int i = 0; i < 3; i++)
            {
                if (_persistentTopPads[i] != null) _persistentTopPads[i].SetActive(!_activeChoice);
            }
            if (_creditStandExtensionRoot != null) _creditStandExtensionRoot.SetActive(showCreditSlot);

            bool anyEquippedVisible = !_activeChoice && equippedCount > 0;
            if (_topShelfLight != null) _topShelfLight.enabled = anyEquippedVisible || _activeChoice;
            if (_frontFillLight != null) _frontFillLight.enabled = anyEquippedVisible || _activeChoice || equippedCount > 0;
            if (_botShelfLight != null) _botShelfLight.enabled = equippedCount > 4;

            for (int i = 0; i < MaxEquippedDisplaySlots; i++)
            {
                bool blockedByStarter = _activeChoice && i < 3;
                bool hasRelic = !blockedByStarter && i < equippedCount && !string.IsNullOrEmpty(equipped[i]);
                GameObject slotRoot = _equippedSlotRoots[i];
                if (slotRoot == null) continue;

                if (!hasRelic)
                {
                    _equippedRelicIds[i] = null;
                    ClearAnchorChildren(_equippedModelAnchors[i]);
                    if (_equippedRingRenderers[i] != null) _equippedRingRenderers[i].gameObject.SetActive(false);
                    if (_equippedColliders[i] != null) _equippedColliders[i].enabled = false;
                    slotRoot.SetActive(false);
                    continue;
                }

                string relicId = equipped[i];
                RelicDef def = ForgeData.GetRelic(relicId);
                slotRoot.SetActive(true);

                if (_equippedRelicIds[i] != relicId || _equippedModelAnchors[i].childCount == 0)
                {
                    _equippedRelicIds[i] = relicId;
                    ClearAnchorChildren(_equippedModelAnchors[i]);
                    GameObject inst = RelicModelLibrary.InstantiateRelic(relicId, _equippedModelAnchors[i], ShelfExtentFor(relicId));
                    if (inst != null)
                    {
                        float padTopWorldY = GetSlotWorldPosition(i).y;
                        RelicModelLibrary.FaceBroadSideToViewer(inst, transform.TransformDirection(Vector3.forward));
                        RelicModelLibrary.NormalizeAndSeat(inst, padTopWorldY, ShelfExtentFor(relicId));
                        RelicModelLibrary.ApplyIronCombShelfTint(inst, relicId);
                    }
                }

                if (_equippedModelAnchors[i] != null)
                {
                    _equippedModelAnchors[i].gameObject.SetActive(!_pendingArrival[i]);
                }

                if (_equippedRingRenderers[i] != null)
                {
                    _equippedRingRenderers[i].gameObject.SetActive(!_pendingArrival[i]);
                    if (def != null) RelicModelLibrary.ApplySlotRingColor(_equippedRingRenderers[i], def.Rarity);
                }

                if (_equippedColliders[i] != null) _equippedColliders[i].enabled = !_pendingArrival[i];
                if (_equippedInteractables[i] != null && def != null)
                {
                    _equippedInteractables[i].kind = InteractableKind.EquippedRelicSlot;
                    _equippedInteractables[i].slotIndex = i;
                    _equippedInteractables[i].relicId = relicId;
                    _equippedInteractables[i].displayName = $"{def.Name}（#{i + 1}/{maxSlots}）";
                    _equippedInteractables[i].actionHint = $"{def.Name} · {def.ShortDesc}";
                }
            }
        }

        private static void ClearAnchorChildren(Transform anchor)
        {
            if (anchor == null) return;
            for (int c = anchor.childCount - 1; c >= 0; c--)
            {
                GameObject child = anchor.GetChild(c).gameObject;
                if (Application.isPlaying) Destroy(child);
                else DestroyImmediate(child);
            }
        }

        private void ApplyStarterRelicObjModel(int slot, string relicId)
        {
            if (floatingCrystals == null || slot >= floatingCrystals.Length || floatingCrystals[slot] == null) return;
            string key = RelicModelLibrary.GetRelicMeshKey(relicId);
            if (_slotModelKeys[slot] == key && floatingCrystals[slot].childCount > 0) return;

            Transform anchor = floatingCrystals[slot];
            ClearAnchorChildren(anchor);

            MeshRenderer selfMr = anchor.GetComponent<MeshRenderer>();
            if (selfMr != null) selfMr.enabled = false;
            MeshFilter selfMf = anchor.GetComponent<MeshFilter>();
            if (selfMf != null) selfMf.sharedMesh = null;

            GameObject inst = RelicModelLibrary.InstantiateRelic(relicId, anchor, ShelfExtentFor(relicId));
            if (inst == null) return;

            Renderer first = inst.GetComponentInChildren<Renderer>(true);
            if (crystalRenderers != null && slot < crystalRenderers.Length && first != null) crystalRenderers[slot] = first;
            _slotModelKeys[slot] = key;

            float padTopY = ResolveStarterPadTopY(slot, anchor);
            RelicModelLibrary.FaceBroadSideToViewer(inst, transform.TransformDirection(Vector3.forward));
            RelicModelLibrary.NormalizeAndSeat(inst, padTopY, ShelfExtentFor(relicId));
            RelicModelLibrary.ApplyIronCombShelfTint(inst, relicId);
        }

        private float ResolveStarterPadTopY(int slot, Transform anchor)
        {
            Transform ped = anchor.parent;
            if (ped != null)
            {
                Transform pad = ped.Find("StarterRelicPad_" + slot);
                if (pad != null)
                {
                    Renderer pr = pad.GetComponent<Renderer>();
                    return pr != null ? pr.bounds.max.y : pad.position.y;
                }
            }
            return GetSlotWorldPosition(slot).y;
        }
    }
}
