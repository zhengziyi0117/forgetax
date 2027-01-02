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
        private bool _replaceHighlightActive;
        private MaterialPropertyBlock _ringPulseMpb;
        private static readonly int RingBaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int RingColorId = Shader.PropertyToID("_Color");
        private static readonly int RingEmissionColorId = Shader.PropertyToID("_EmissionColor");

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

        public void SetReplaceHighlightActive(bool active)
        {
            if (_replaceHighlightActive == active) return;
            _replaceHighlightActive = active;
            if (!active)
            {
                RestoreRarityRingColors();
            }
            else
            {
                ApplyReplacePulseRings(1f);
            }
        }

        private void Update()
        {
            if (!_replaceHighlightActive || !Application.isPlaying) return;
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 6.5f);
            ApplyReplacePulseRings(pulse);
        }

        private void ApplyReplacePulseRings(float pulse)
        {
            if (_ringPulseMpb == null) _ringPulseMpb = new MaterialPropertyBlock();
            Color col = Color.Lerp(new Color(0.95f, 0.58f, 0.14f, 1f), new Color(1.0f, 0.88f, 0.36f, 1f), pulse);
            float emit = Mathf.Lerp(0.85f, 2.2f, pulse);
            for (int i = 0; i < MaxEquippedDisplaySlots; i++)
            {
                Renderer r = _equippedRingRenderers[i];
                if (r == null || !r.gameObject.activeInHierarchy) continue;
                r.GetPropertyBlock(_ringPulseMpb);
                _ringPulseMpb.SetColor(RingBaseColorId, col);
                _ringPulseMpb.SetColor(RingColorId, col);
                _ringPulseMpb.SetColor(RingEmissionColorId, col * emit);
                r.SetPropertyBlock(_ringPulseMpb);
            }
        }

        private void RestoreRarityRingColors()
        {
            for (int i = 0; i < MaxEquippedDisplaySlots; i++)
            {
                Renderer r = _equippedRingRenderers[i];
                if (r == null || string.IsNullOrEmpty(_equippedRelicIds[i])) continue;
                RelicDef def = ForgeData.GetRelic(_equippedRelicIds[i]);
                if (def != null) RelicModelLibrary.ApplySlotRingColor(r, def.Rarity);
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

            // U-12: restyle all shelf pads to dark charcoal felt/stone & hang forged iron chain (no shelf position changes)
            ApplyDarkCharcoalPads();
            EnsureHangingIronChain();

            Transform lots = transform.Find("DrawLotsChart_Canvas");
            _shelfPolishDone = post != null || lots != null;
            UpdateLotteryChart(null);
        }

        private static Material _sDarkCharcoalPadMat;
        private static Texture2D _sDarkCharcoalPadTex;
        private static Material _sHangingChainIronMat;
        private static Mesh _sHangingChainMesh;

        private static Material GetDarkCharcoalPadMaterial()
        {
            if (_sDarkCharcoalPadMat != null) return _sDarkCharcoalPadMat;
            Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            _sDarkCharcoalPadMat = new Material(sh);
            _sDarkCharcoalPadMat.name = "U12_DarkCharcoalFeltPad_Mat";
            Color charcoal = new Color(0.145f, 0.140f, 0.135f, 1f);
            if (_sDarkCharcoalPadMat.HasProperty("_BaseColor")) _sDarkCharcoalPadMat.SetColor("_BaseColor", charcoal);
            _sDarkCharcoalPadMat.color = charcoal;
            if (_sDarkCharcoalPadMat.HasProperty("_Metallic")) _sDarkCharcoalPadMat.SetFloat("_Metallic", 0.02f);
            if (_sDarkCharcoalPadMat.HasProperty("_Smoothness")) _sDarkCharcoalPadMat.SetFloat("_Smoothness", 0.14f);

            // Subtle 64x64 fine-grain matte felt/slate texture (no grid-brick lines)
            if (_sDarkCharcoalPadTex == null)
            {
                _sDarkCharcoalPadTex = new Texture2D(64, 64, TextureFormat.RGBA32, false);
                _sDarkCharcoalPadTex.name = "U12_DarkCharcoalFelt_Tex";
                _sDarkCharcoalPadTex.wrapMode = TextureWrapMode.Repeat;
                Color32[] px = new Color32[64 * 64];
                for (int y = 0; y < 64; y++)
                {
                    for (int x = 0; x < 64; x++)
                    {
                        uint h = (uint)(x * 374761393 + y * 668265263);
                        h = (h ^ (h >> 13)) * 1274126177u;
                        float n = ((h ^ (h >> 16)) & 255) / 255f;
                        byte v = (byte)Mathf.RoundToInt(212f + (n - 0.5f) * 32f);
                        px[y * 64 + x] = new Color32(v, (byte)(v - 2), (byte)(v - 4), 255);
                    }
                }
                _sDarkCharcoalPadTex.SetPixels32(px);
                _sDarkCharcoalPadTex.Apply(false, true);
            }
            if (_sDarkCharcoalPadMat.HasProperty("_BaseMap")) _sDarkCharcoalPadMat.SetTexture("_BaseMap", _sDarkCharcoalPadTex);
            _sDarkCharcoalPadMat.mainTexture = _sDarkCharcoalPadTex;
            return _sDarkCharcoalPadMat;
        }

        private void ApplyDarkCharcoalPads()
        {
            Material padMat = GetDarkCharcoalPadMaterial();
            foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                string n = r.gameObject.name;
                if (n.StartsWith("RelicPad_T") || n.StartsWith("EquippedTopPad_") || n.StartsWith("StarterRelicPad_") || n == "CreditShelf_Pad")
                {
                    r.sharedMaterial = padMat;
                }
            }
        }

        private static Material GetHangingChainIronMaterial()
        {
            if (_sHangingChainIronMat != null) return _sHangingChainIronMat;
            Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            _sHangingChainIronMat = new Material(sh);
            _sHangingChainIronMat.name = "U12_HangingIronChain_Mat";
            Color iron = new Color(0.165f, 0.160f, 0.158f, 1f);
            if (_sHangingChainIronMat.HasProperty("_BaseColor")) _sHangingChainIronMat.SetColor("_BaseColor", iron);
            _sHangingChainIronMat.color = iron;
            if (_sHangingChainIronMat.HasProperty("_Metallic")) _sHangingChainIronMat.SetFloat("_Metallic", 0.58f);
            if (_sHangingChainIronMat.HasProperty("_Smoothness")) _sHangingChainIronMat.SetFloat("_Smoothness", 0.30f);
            return _sHangingChainIronMat;
        }

        private static Mesh GetOrCreateHangingChainMesh()
        {
            if (_sHangingChainMesh != null) return _sHangingChainMesh;
            const int linkCount = 12;
            const int ringSegs = 12;
            const int tubeSegs = 6;
            const float linkRx = 0.032f;
            const float linkRy = 0.056f;
            const float tubeR = 0.0115f;
            const float linkStepY = 0.088f;

            var verts = new System.Collections.Generic.List<Vector3>(linkCount * ringSegs * tubeSegs);
            var norms = new System.Collections.Generic.List<Vector3>(linkCount * ringSegs * tubeSegs);
            var tris = new System.Collections.Generic.List<int>(linkCount * ringSegs * tubeSegs * 6);

            for (int li = 0; li < linkCount; li++)
            {
                int baseV = verts.Count;
                float cy = -li * linkStepY;
                bool rot90 = (li & 1) == 1;

                for (int i = 0; i < ringSegs; i++)
                {
                    float a = 2f * Mathf.PI * i / ringSegs;
                    float ca = Mathf.Cos(a);
                    float sa = Mathf.Sin(a);
                    // Oval center point & outward radial unit normal in link plane
                    float ox = linkRx * ca;
                    float oy = linkRy * sa;
                    Vector2 out2 = new Vector2(ca / linkRx, sa / linkRy).normalized;

                    for (int j = 0; j < tubeSegs; j++)
                    {
                        float b = 2f * Mathf.PI * j / tubeSegs;
                        float cb = Mathf.Cos(b);
                        float sb = Mathf.Sin(b);

                        float lx = ox + out2.x * tubeR * cb;
                        float ly = cy + oy + out2.y * tubeR * cb;
                        float lz = tubeR * sb;

                        float nx = out2.x * cb;
                        float ny = out2.y * cb;
                        float nz = sb;

                        if (rot90)
                        {
                            float tmpX = lx; lx = -lz; lz = tmpX;
                            float tmpN = nx; nx = -nz; nz = tmpN;
                        }
                        verts.Add(new Vector3(lx, ly, lz));
                        norms.Add(new Vector3(nx, ny, nz).normalized);
                    }
                }

                for (int i = 0; i < ringSegs; i++)
                {
                    int inx = (i + 1) % ringSegs;
                    for (int j = 0; j < tubeSegs; j++)
                    {
                        int jnx = (j + 1) % tubeSegs;
                        int a00 = baseV + i * tubeSegs + j;
                        int a01 = baseV + i * tubeSegs + jnx;
                        int a10 = baseV + inx * tubeSegs + j;
                        int a11 = baseV + inx * tubeSegs + jnx;
                        tris.Add(a00); tris.Add(a10); tris.Add(a11);
                        tris.Add(a00); tris.Add(a11); tris.Add(a01);
                    }
                }
            }

            _sHangingChainMesh = new Mesh { name = "U12_HangingIronChain_Mesh" };
            _sHangingChainMesh.SetVertices(verts);
            _sHangingChainMesh.SetNormals(norms);
            _sHangingChainMesh.SetTriangles(tris, 0);
            _sHangingChainMesh.RecalculateBounds();
            return _sHangingChainMesh;
        }

        private void EnsureHangingIronChain()
        {
            Transform existing = transform.Find("RelicShelf_HangingChain_U12");
            if (existing != null) return;
            GameObject chainGo = new GameObject("RelicShelf_HangingChain_U12");
            chainGo.transform.SetParent(transform, false);
            // Hangs from ceiling beam in front of upper-right of 抽签表 (local -Z faces east into room)
            chainGo.transform.localPosition = new Vector3(0.62f, 3.12f, -0.05f);
            chainGo.transform.localRotation = Quaternion.identity;
            MeshFilter mf = chainGo.AddComponent<MeshFilter>();
            mf.sharedMesh = GetOrCreateHangingChainMesh();
            MeshRenderer mr = chainGo.AddComponent<MeshRenderer>();
            mr.sharedMaterial = GetHangingChainIronMaterial();
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }


        // ---- v25 review 34c3627: 抽签表 symbols follow the live lottery counts ----
        // Each row shows exactly as many symbols as the number printed at its right. Base tickets are
        // □; tickets removed from 破坏 show as red ×; tickets added to a row show as a + inside a dark
        // green square (small child Images, runtime only). Long rows wrap onto a second line.
        private static readonly int[] LotBase = { 9, 3, 5, 11, 2 };
        private readonly System.Collections.Generic.List<GameObject>[] _lotMarks = new System.Collections.Generic.List<GameObject>[5];
        private readonly string[] _lotLastKey = new string[5];

        /// <summary>Current deck ticket counts (base counts, before the 1000-lot allocation), mirroring ForgeEngine.GetEffectiveTickets.</summary>
        public static int[] ComputeLotCounts(ForgeEngine engine)
        {
            int[] c = (int[])LotBase.Clone();
            if (engine == null || engine.State == null) return c;
            var st = engine.State;
            c[1] += st.OssuaryTicketDamage;
            c[2] += st.OssuaryTicketMaintain;
            c[3] += st.OssuaryTicketSuccess;
            c[4] += st.OssuaryTicketGreat;
            Sword sw = engine.GetSelectedSword();
            bool inFrenzy = sw != null && engine.IsFrenzyActiveOn(sw);
            bool shatterImmune = sw != null && (sw.PreheatLeft > 0 || (inFrenzy && !engine.HasRelic("dopamine_syringe")));
            if (shatterImmune) c[0] = 0;
            if (st.FateKnifeRemoved == 1) c[0] = System.Math.Max(0, c[0] - 1);
            else if (st.FateKnifeRemoved >= 2 && st.FateKnifeRemoved <= 5) c[st.FateKnifeRemoved - 1] = System.Math.Max(0, c[st.FateKnifeRemoved - 1] - 1);
            if (!shatterImmune)
            {
                if (engine.HasRelic("iron_comb")) c[0] = System.Math.Max(0, c[0] - 1);
                if (engine.HasRelic("iron_hoop")) c[0] = System.Math.Max(0, c[0] - 2);
                if (engine.HasRelic("lifetime_contract")) c[0] = System.Math.Max(0, c[0] - 1);
            }
            if (engine.HasRelic("abyssal_pearl")) { c[1] += 4; c[3] = System.Math.Max(0, c[3] - 4); }
            if (engine.HasRelic("bent_nail")) c[3] += 4;
            if (engine.HasRelic("golden_nail")) c[4] += 2;
            if (engine.HasRelic("defeated_kings_seal") && sw != null && sw.StoredGreatLevels >= 10) c[4] += 4;
            if (sw != null && sw.HungryMolarBuff) c[3] += 6;
            if (engine.HasRelic("perfect_mana_core") && inFrenzy) c[4] += 10;
            if (engine.HasRelic("worn_whetstone")) { int mv = System.Math.Min(2, c[2]); c[2] -= mv; c[3] += mv; }
            if (engine.HasRelic("thorn_weight")) { int mv = System.Math.Min(2, c[2]); c[2] -= mv; c[1] += mv; }
            if (engine.HasRelic("sealing_stone")) c[2] += 2;
            if (engine.HasRelic("blunt_mallet")) { int mv = System.Math.Min(1, c[1]); c[1] -= mv; c[3] += mv; }
            if (engine.HasRelic("patient_weight")) { c[1] = System.Math.Max(0, c[1] - 2); c[2] += 4; }
            if (engine.HasRelic("royal_spike")) c[3] += 6;
            if (engine.HasRelic("oracle_die")) c[4] += 4;
            if (engine.HasRelic("eternal_seed")) c[2] += 2;
            if (engine.HasRelic("sickle_and_hammer") && !shatterImmune) { for (int i = 0; i < 5; i++) c[i] = 6; }
            if (sw != null && sw.BlindDieGreatBoost) c[4] += 3;
            if (sw != null && sw.ClosedThirdEyeBoost) c[3] += 8;
            if (engine.HasRelic("kings_empty_cup") && sw != null && sw.EchoPending > 0) c[4] += sw.EchoPending;
            if (engine.HasRelic("bronze_cog") && sw != null && sw.BronzeCogSuccesses >= 2) c[3] += sw.BronzeCogSuccesses / 2;
            if (engine.HasRelic("dopamine_syringe") && inFrenzy) { c[1] = 0; c[2] = 0; c[3] = 0; }
            return c;
        }

        private static readonly string[] LotLabels = { "破坏", "损伤", "维持", "成功", "大成功" };

        public void UpdateLotteryChart(ForgeEngine engine)
        {
            Transform lots = transform.Find("DrawLotsChart_Canvas");
            if (lots == null) return;
            RestoreLotsLegendText(lots);
            int[] counts = ComputeLotCounts(engine);
            int total = 0;
            for (int r = 0; r < 5; r++)
            {
                total += counts[r];
                Transform row = lots.Find("LotRow_" + r);
                UnityEngine.UI.Text t = row != null ? row.GetComponent<UnityEngine.UI.Text>() : null;
                if (t == null) continue;
                int count = counts[r];
                int removed = 0, added = 0, baseShown;
                if (r == 0)
                {
                    // 破坏: removed base tickets stay visible as red ×, so □ + × = 9 unless immunity zeroes the row
                    removed = count < LotBase[0] && count > 0 ? LotBase[0] - count : 0;
                    if (count == 0 && LotBase[0] > 0) removed = 0;
                    baseShown = count;
                }
                else
                {
                    added = System.Math.Max(0, count - LotBase[r]);
                    baseShown = count - added;
                }
                int symbols = baseShown + removed + added;
                string key = count + "/" + removed + "/" + added;
                if (_lotLastKey[r] == key) continue;
                _lotLastKey[r] = key;

                t.supportRichText = true;
                t.alignment = TextAnchor.MiddleLeft;
                t.horizontalOverflow = HorizontalWrapMode.Overflow;
                t.verticalOverflow = VerticalWrapMode.Overflow;
                string label = LotLabels[r];
                // layout in canvas units: label column 0..118, symbols start at 124, number right-aligned near 600
                const float symStart = 124f;
                const float numLeft = 575f;
                // v25 review c297f2a: lay out like ref_04. Up to 17 symbols stay on one line at the full size;
                // longer rows use two lines and shrink the cell so the line holds ceil(symbols/2) (45 -> 23 + 22).
                // Only if two lines would need unreadably small symbols do we fall back to 3+ lines, each placed
                // on its own y (previously line 3+ was drawn on top of line 2).
                const float avail = numLeft - 8f - symStart;
                const float cellFull = 25f;
                int fitFull = Mathf.Max(1, Mathf.FloorToInt(avail / cellFull));
                int lines, perLine;
                float cell;
                if (symbols <= fitFull) { lines = 1; perLine = fitFull; cell = cellFull; }
                else
                {
                    lines = 2;
                    perLine = Mathf.Max(fitFull, Mathf.CeilToInt(symbols / 2f));
                    cell = Mathf.Min(cellFull, avail / perLine);
                    while (cell < 9f && lines < 4)
                    {
                        lines++;
                        perLine = Mathf.CeilToInt(symbols / (float)lines);
                        cell = Mathf.Min(cellFull, avail / perLine);
                    }
                }
                bool twoLines = lines > 1;
                var sb = new System.Text.StringBuilder();
                sb.Append(label);
                // symbols themselves are drawn as children; reserve nothing in text
                t.text = sb.ToString();

                if (_lotMarks[r] == null) _lotMarks[r] = new System.Collections.Generic.List<GameObject>();
                foreach (GameObject g in _lotMarks[r]) if (g != null) { if (Application.isPlaying) Destroy(g); else DestroyImmediate(g); }
                _lotMarks[r].Clear();
                Transform old = row.Find("LotNum_v25");
                if (old != null) { if (Application.isPlaying) Destroy(old.gameObject); else DestroyImmediate(old.gameObject); }
                Transform oldc = row.Find("LotCells_v25");
                if (oldc != null) { if (Application.isPlaying) Destroy(oldc.gameObject); else DestroyImmediate(oldc.gameObject); }

                GameObject cells = new GameObject("LotCells_v25", typeof(RectTransform));
                cells.transform.SetParent(row, false);
                RectTransform crt = cells.GetComponent<RectTransform>();
                crt.anchorMin = crt.anchorMax = new Vector2(0f, 0.5f);
                crt.pivot = new Vector2(0f, 0.5f);
                crt.anchoredPosition = Vector2.zero;
                crt.sizeDelta = row.GetComponent<RectTransform>().sizeDelta;
                _lotMarks[r].Add(cells);

                float rowH = row.GetComponent<RectTransform>().rect.height;
                if (rowH <= 1f) rowH = 44f;
                float lineGap = lines > 1 ? Mathf.Min(22f, (rowH - 2f) / lines) : 0f;
                float symSize = lines == 1 ? 23f : Mathf.Min(19f, Mathf.Min(cell * 0.80f, lineGap - 1.5f));
                float boxSize = symSize * 0.86f;
                for (int i = 0; i < symbols; i++)
                {
                    int line = i / perLine;
                    int col = i % perLine;
                    float x = symStart + col * cell + cell * 0.5f;
                    float y = lines > 1 ? ((lines - 1) * 0.5f - line) * lineGap : 0f;
                    if (i < baseShown) MakeLotIcon(cells.transform, "LotBase", GetLotBaseSprite(), x, y, boxSize);
                    else if (i < baseShown + removed) MakeLotIcon(cells.transform, "LotRemoved", GetLotRemovedSprite(), x, y, boxSize);
                    else MakeLotIcon(cells.transform, "LotPlus", GetLotPlusSprite(), x, y, boxSize);
                }

                GameObject num = new GameObject("LotNum_v25", typeof(RectTransform));
                num.transform.SetParent(row, false);
                RectTransform nrt = num.GetComponent<RectTransform>();
                nrt.anchorMin = nrt.anchorMax = new Vector2(0f, 0.5f);
                nrt.pivot = new Vector2(1f, 0.5f);
                nrt.anchoredPosition = new Vector2(624f, 0f);
                nrt.sizeDelta = new Vector2(60f, 40f);
                UnityEngine.UI.Text nt = num.AddComponent<UnityEngine.UI.Text>();
                nt.font = t.font;
                nt.fontSize = t.fontSize;
                nt.alignment = TextAnchor.MiddleRight;
                nt.color = t.color;
                nt.horizontalOverflow = HorizontalWrapMode.Overflow;
                nt.verticalOverflow = VerticalWrapMode.Overflow;
                nt.raycastTarget = false;
                nt.text = symbols.ToString();
                _lotMarks[r].Add(num);
            }
            Transform footer = lots.Find("LotsFooter");
            UnityEngine.UI.Text ft = footer != null ? footer.GetComponent<UnityEngine.UI.Text>() : null;
            if (ft != null && !string.IsNullOrEmpty(ft.text))
            {
                int dot = ft.text.IndexOf('·');
                ft.text = "共 " + total + " 张" + (dot >= 0 ? " " + ft.text.Substring(dot) : "");
            }
        }

        /// <summary>
        /// Keep the 抽签表 legend as main's unboxed text "× 移除   + 增加" (ref_04).
        /// The boxed cell sprites stay on the table cells only. If an older runtime
        /// built LotsLegend_Sprites, remove it and put the original legend text back.
        /// </summary>
        private static void RestoreLotsLegendText(Transform lots)
        {
            if (lots == null) return;
            Transform sprites = lots.Find("LotsLegend_Sprites");
            if (sprites != null)
            {
                UnityEngine.Object.DestroyImmediate(sprites.gameObject);
            }
            Transform legacy = lots.Find("LotsLegend");
            UnityEngine.UI.Text legacyTx = legacy != null ? legacy.GetComponent<UnityEngine.UI.Text>() : null;
            const string legend = "× 移除   + 增加";
            if (legacyTx != null && legacyTx.text != legend)
                legacyTx.text = legend;
        }

        private static Sprite _lotBaseSprite;
        private static Sprite _lotRemovedSprite;
        private static Sprite _lotPlusSprite;

        private static void MakeLotIcon(Transform parent, string name, Sprite sprite, float x, float y, float size)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(size, size);
            UnityEngine.UI.Image img = go.AddComponent<UnityEngine.UI.Image>();
            img.sprite = sprite;
            img.color = Color.white;
            img.preserveAspect = true;
            img.raycastTarget = false;
        }

        private static Sprite GetLotBaseSprite()
        {
            if (_lotBaseSprite != null) return _lotBaseSprite;
            const int S = 32;
            Texture2D tex = new Texture2D(S, S, TextureFormat.RGBA32, false);
            tex.name = "LotBase_ProcTex";
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 ink = new Color32(51, 46, 41, 255);
            Color32[] px = new Color32[S * S];
            const int pad = 2;
            const int border = 3;
            for (int y = 0; y < S; y++)
            {
                for (int x = 0; x < S; x++)
                {
                    bool inBox = x >= pad && x < S - pad && y >= pad && y < S - pad;
                    bool onBorder = inBox && (x < pad + border || x >= S - pad - border || y < pad + border || y >= S - pad - border);
                    px[y * S + x] = onBorder ? ink : clear;
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, false);
            _lotBaseSprite = Sprite.Create(tex, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), S);
            return _lotBaseSprite;
        }

        private static Sprite GetLotRemovedSprite()
        {
            if (_lotRemovedSprite != null) return _lotRemovedSprite;
            const int S = 32;
            Texture2D tex = new Texture2D(S, S, TextureFormat.RGBA32, false);
            tex.name = "LotRemoved_ProcTex";
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 ink = new Color32(51, 46, 41, 255);
            Color32 red = new Color32(186, 46, 38, 255);
            Color32[] px = new Color32[S * S];
            const int pad = 2;
            const int border = 3;
            for (int y = 0; y < S; y++)
            {
                for (int x = 0; x < S; x++)
                {
                    bool inBox = x >= pad && x < S - pad && y >= pad && y < S - pad;
                    if (!inBox) { px[y * S + x] = clear; continue; }
                    float d1 = Mathf.Abs(x - y);
                    float d2 = Mathf.Abs((x + y) - (S - 1));
                    bool onCross = (d1 <= 2.3f || d2 <= 2.3f);
                    bool onBorder = x < pad + border || x >= S - pad - border || y < pad + border || y >= S - pad - border;
                    px[y * S + x] = onCross ? red : (onBorder ? ink : clear);
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, false);
            _lotRemovedSprite = Sprite.Create(tex, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), S);
            return _lotRemovedSprite;
        }

        private static Sprite GetLotPlusSprite()
        {
            if (_lotPlusSprite != null) return _lotPlusSprite;
            const int S = 32;
            Texture2D tex = new Texture2D(S, S, TextureFormat.RGBA32, false);
            tex.name = "LotPlus_ProcTex";
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 green = new Color32(26, 92, 61, 255);
            Color32 plus = new Color32(238, 242, 224, 255);
            Color32[] px = new Color32[S * S];
            const int pad = 2;
            float mid = (S - 1) * 0.5f;
            for (int y = 0; y < S; y++)
            {
                for (int x = 0; x < S; x++)
                {
                    bool inBox = x >= pad && x < S - pad && y >= pad && y < S - pad;
                    if (!inBox) { px[y * S + x] = clear; continue; }
                    float dx = Mathf.Abs(x - mid);
                    float dy = Mathf.Abs(y - mid);
                    bool onPlus = (dx <= 2.2f && dy <= 8.5f) || (dy <= 2.2f && dx <= 8.5f);
                    px[y * S + x] = onPlus ? plus : green;
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, false);
            _lotPlusSprite = Sprite.Create(tex, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), S);
            return _lotPlusSprite;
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
            Material stoneMat = GetDarkCharcoalPadMaterial();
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
            UpdateLotteryChart(engine);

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
                        RelicModelLibrary.FaceIronCombToShelfViewer(inst, relicId);
                    }
                }

                if (_equippedModelAnchors[i] != null)
                {
                    _equippedModelAnchors[i].gameObject.SetActive(!_pendingArrival[i]);
                }

                if (_equippedRingRenderers[i] != null)
                {
                    _equippedRingRenderers[i].gameObject.SetActive(!_pendingArrival[i]);
                    if (!_replaceHighlightActive && def != null) RelicModelLibrary.ApplySlotRingColor(_equippedRingRenderers[i], def.Rarity);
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
            RelicModelLibrary.FaceIronCombToShelfViewer(inst, relicId);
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
