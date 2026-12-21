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
        private readonly string[] _slotModelKeys = new string[3];
        private readonly Dictionary<string, GameObject> _modelCache = new Dictionary<string, GameObject>();
        private readonly Dictionary<string, Material> _matCache = new Dictionary<string, Material>();
        private readonly List<string> _uniqueIds = new List<string>(3);

        private void Awake()
        {
            ForgeFontProvider.ApplyFontToHierarchy(gameObject, true);
            CaptureBasePositions();
        }

        private void OnDestroy()
        {
            foreach (var kv in _matCache)
            {
                if (kv.Value != null) Destroy(kv.Value);
            }
            _matCache.Clear();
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
                tableSignRoot.SetActive(false); // v19 P0: shelf front sign removed
            }
            else if (tableSignText != null)
            {
                tableSignText.text = _activeChoice
                    ? "第 1 天免费初始遗物台（点击 3D 底座拿取）"
                    : "今日初始遗物已领取";
            }

            // Build deduplicated list of up to 3 starter relics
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

            if (pedestalRoots == null) return;
            for (int i = 0; i < pedestalRoots.Length && i < 3; i++)
            {
                bool has = _activeChoice && i < _uniqueIds.Count;
                _slotRelicIds[i] = has ? _uniqueIds[i] : null;

                if (pedestalRoots[i] != null)
                {
                    pedestalRoots[i].SetActive(has);
                }
                if (pedestalLights != null && i < pedestalLights.Length && pedestalLights[i] != null)
                {
                    pedestalLights[i].enabled = has;
                }

                if (!has) continue;

                RelicDef def = ForgeData.GetRelic(_uniqueIds[i]);
                if (def == null) continue;

                ApplyRelicObjModel(i, _uniqueIds[i]);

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

        // -------------------- Independent sculpted .obj relic models --------------------

        /// <summary>Maps every ForgeTax relic id to its own sculpted .obj mesh key under Resources/Models/Relics/.</summary>
        public static string GetRelicMeshKey(string relicId)
        {
            switch (relicId)
            {
                case "bent_nail": return "bent_nail";
                case "worn_whetstone": return "worn_whetstone";
                case "iron_comb": return "iron_comb";
                case "black_knot": return "black_knot";
                case "inspection_stamp": return "stamp";
                case "golden_nail": return "gold_nail";
                case "sealing_stone": return "sealing_stone";
                case "double_knot": return "double_knot";
                case "thrice_forged_crown": return "crown";
                case "wirebound_scabbard": return "scabbard";
                case "echo_hammer": return "hammer";
                case "sleeping_ember": return "ember";
                case "iron_hoop": return "iron_hoop";
                case "scorched_charm": return "charm";
                case "undertakers_chalice": return "blood_chalice";
                case "phoenix_ash": return "ember";
                case "worn_grip": return "grip";
                case "supply_permit": return "scroll";
                case "cracked_splice": return "tablet";
                case "dragonscale_tongs": return "tongs";
                case "sealed_heart": return "heart";
                case "possessed_bellows": return "bellows";
                case "broken_holy_sword": return "sword_shard";
                case "ossuary_kings_scabbard": return "scabbard";
                case "cracked_crown": return "crown";
                case "giants_spine": return "spine";
                case "defeated_kings_seal": return "stamp";
                case "blind_die": return "cursed_die";
                case "chained_hourglass": return "chained_hourglass";
                case "split_twin_mirror": return "mirror";
                case "bound_idol": return "idol";
                case "headless_bell": return "bell";
                case "collectors_hook": return "hook";
                case "thorn_weight": return "weight";
                case "charcoal_pouch": return "pouch";
                case "iron_signet": return "forgemaster_ring";
                case "blunt_mallet": return "hammer";
                case "patient_weight": return "weight";
                case "heavy_paperweight": return "weight";
                case "patched_apron": return "apron";
                case "cold_teacup": return "teacup";
                case "bronze_cog": return "gear";
                case "little_wind_bell": return "bell";
                case "worn_voucher": return "scroll";
                case "ember_locket": return "locket";
                case "cracked_wristwatch": return "watch";
                case "bell_collar": return "collar";
                case "glass_hourglass": return "glass_hourglass";
                case "first_brand": return "brand";
                case "closed_third_eye": return "eye";
                case "tax_tally": return "tablet";
                case "wax_effigy": return "effigy";
                case "interlocking_weights": return "weights_pair";
                case "hungry_molar": return "dragon_tooth";
                case "royal_spike": return "gold_nail";
                case "unbroken_oath": return "oath";
                case "kings_empty_cup": return "blood_chalice";
                case "oracle_die": return "cursed_die";
                case "dragon_signet": return "forgemaster_ring";
                case "unyielding_cornerstone": return "sealing_stone";
                case "dawn_scabbard": return "scabbard";
                case "ceaseless_driveshaft": return "shaft";
                case "dragon_heart": return "heart";
                case "perfect_mana_core": return "pearl";
                case "seal_of_twins": return "forgemaster_ring";
                case "eternal_seed": return "seed";
                case "abyssal_pearl": return "pearl";
                case "undertakers_ledger": return "ledger";
                case "undying_wick": return "soul_lantern";
                case "royal_change": return "coin";
                case "dragons_pardon": return "scroll";
                case "wandering_ghosts_ledger": return "ledger";
                case "sickle_and_hammer": return "sickle_hammer";
                case "lifetime_contract": return "scroll";
                case "dawn_restored_holy_sword": return "sword_shard";
                case "ownerless_crystal_ball": return "pearl";
                case "chrysalis_on_the_brink": return "cocoon";
                case "two_faced_altar": return "altar";
                case "underworld_regular_pass": return "tablet";
                case "fate_carving_knife": return "knife";
                case "dopamine_syringe": return "syringe";
                default: return "charm";
            }
        }

        private void ApplyRelicObjModel(int slot, string relicId)
        {
            if (floatingCrystals == null || slot >= floatingCrystals.Length || floatingCrystals[slot] == null) return;
            string key = GetRelicMeshKey(relicId);
            if (_slotModelKeys[slot] == key) return;

            Transform anchor = floatingCrystals[slot];
            // Remove v16 primitive-stacked placeholder parts (keep nothing but the loaded .obj)
            for (int c = anchor.childCount - 1; c >= 0; c--)
            {
                GameObject child = anchor.GetChild(c).gameObject;
                if (Application.isPlaying) Destroy(child); else DestroyImmediate(child);
            }
            // The anchor itself may carry the old placeholder mesh renderer
            MeshRenderer selfMr = anchor.GetComponent<MeshRenderer>();
            if (selfMr != null) selfMr.enabled = false;
            MeshFilter selfMf = anchor.GetComponent<MeshFilter>();
            if (selfMf != null) selfMf.sharedMesh = null;

            GameObject prefab;
            if (!_modelCache.TryGetValue(key, out prefab) || prefab == null)
            {
                prefab = Resources.Load<GameObject>("Models/Relics/" + key);
                _modelCache[key] = prefab;
            }
            if (prefab == null)
            {
                Debug.LogWarning("[StarterRelicTable] Missing relic model Resources/Models/Relics/" + key);
                return;
            }

            GameObject inst = Instantiate(prefab, anchor, false);
            inst.name = "RelicObj_" + key;
            inst.transform.localPosition = Vector3.zero;
            inst.transform.localRotation = Quaternion.identity;
            inst.transform.localScale = Vector3.one;

            Renderer first = null;
            foreach (Renderer r in inst.GetComponentsInChildren<Renderer>(true))
            {
                string part = (r.gameObject.name + " " + (r.sharedMaterial != null ? r.sharedMaterial.name : "")).ToLowerInvariant();
                r.sharedMaterial = GetRelicPartMaterial(part);
                if (first == null) first = r;
                foreach (var col in r.GetComponents<Collider>()) col.enabled = false;
            }
            if (crystalRenderers != null && slot < crystalRenderers.Length && first != null) crystalRenderers[slot] = first;
            _slotModelKeys[slot] = key;
            SeatRelicOnPad(slot);
        }

        /// <summary>v19 P0: shift the relic so the exact rendered Bounds.min.y sits +0.002m above its flat pad top.</summary>
        private void SeatRelicOnPad(int slot)
        {
            Transform anchor = floatingCrystals[slot];
            Transform ped = anchor.parent;
            if (ped == null) return;
            Transform pad = ped.Find("StarterRelicPad_" + slot);
            float padTop;
            if (pad != null)
            {
                Renderer pr = pad.GetComponent<Renderer>();
                padTop = pr != null ? pr.bounds.max.y : pad.position.y;
            }
            else padTop = ped.position.y - 0.005f;

            bool any = false;
            Bounds b = new Bounds();
            foreach (Renderer r in anchor.GetComponentsInChildren<Renderer>(true))
            {
                if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
                if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
            }
            if (!any) return;
            float dy = (padTop + 0.002f) - b.min.y;
            anchor.position += new Vector3(0f, dy, 0f);
            if (slot < _baseCrystalLocalPos.Length) _baseCrystalLocalPos[slot] = anchor.localPosition;
        }

        private Material GetRelicPartMaterial(string part)
        {
            string kind;
            Color tint;
            string tex = "metal";
            float metallic = 0.7f, smooth = 0.45f;
            Color emission = Color.black;
            if (part.Contains("brass")) { kind = "brass"; tint = new Color(0.92f, 0.74f, 0.34f); metallic = 0.75f; smooth = 0.42f; }
            else if (part.Contains("gold")) { kind = "gold"; tint = new Color(1.0f, 0.82f, 0.36f); metallic = 0.78f; smooth = 0.44f; }
            else if (part.Contains("stone")) { kind = "stone"; tint = new Color(0.62f, 0.58f, 0.54f); tex = "brick"; metallic = 0.05f; smooth = 0.25f; }
            else if (part.Contains("wood")) { kind = "wood"; tint = new Color(0.70f, 0.50f, 0.32f); tex = "wood"; metallic = 0.02f; smooth = 0.32f; }
            else if (part.Contains("leather")) { kind = "leather"; tint = new Color(0.48f, 0.31f, 0.19f); tex = "wood"; metallic = 0.02f; smooth = 0.28f; }
            else if (part.Contains("cloth")) { kind = "cloth"; tint = new Color(0.36f, 0.30f, 0.30f); tex = "wood"; metallic = 0.0f; smooth = 0.18f; }
            else if (part.Contains("bone")) { kind = "bone"; tint = new Color(0.86f, 0.80f, 0.66f); metallic = 0.05f; smooth = 0.42f; }
            else if (part.Contains("glass")) { kind = "glass"; tint = new Color(0.62f, 0.80f, 0.92f); metallic = 0.1f; smooth = 0.9f; }
            else if (part.Contains("glow")) { kind = "glow"; tint = new Color(1.0f, 0.62f, 0.20f); metallic = 0.0f; smooth = 0.6f; emission = new Color(1.0f, 0.48f, 0.12f) * 1.1f; }
            else if (part.Contains("gem")) { kind = "gem"; tint = new Color(0.78f, 0.16f, 0.20f); metallic = 0.15f; smooth = 0.85f; emission = new Color(0.55f, 0.06f, 0.08f) * 0.8f; }
            else { kind = "iron"; tint = new Color(0.40f, 0.42f, 0.46f); metallic = 0.65f; smooth = 0.34f; }

            Material m;
            if (_matCache.TryGetValue(kind, out m) && m != null) return m;
            Shader shader = Shader.Find("ForgeTax/WorkshopLit");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Lit");
            m = new Material(shader);
            m.name = "Mat_RelicObj_" + kind;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", tint);
            if (m.HasProperty("_Color")) m.SetColor("_Color", tint);
            Texture2D albedo = Resources.Load<Texture2D>("RelicTex/" + tex + "_albedo");
            if (albedo != null && m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", albedo);
            Texture2D normal = Resources.Load<Texture2D>("RelicTex/" + tex + "_normal");
            if (normal != null && m.HasProperty("_BumpMap"))
            {
                m.SetTexture("_BumpMap", normal);
                if (m.HasProperty("_BumpScale")) m.SetFloat("_BumpScale", kind == "stone" ? 0.8f : 0.6f);
            }
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            if (emission.maxColorComponent > 0.001f && m.HasProperty("_EmissionColor"))
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emission);
            }
            _matCache[kind] = m;
            return m;
        }

        // v19 P0: relics rest statically flush on their pads (no bobbing / spinning).
    }
}
