using System.Collections.Generic;
using UnityEngine;
using ForgeTax.Core;

namespace ForgeTax.Workshop
{
    /// <summary>
    /// Unified static 3D model & shared-material library for all 81 ForgeTax relics
    /// (81 unique .obj mesh keys, 0 sharing) and all 10 Ghost Merchant goods.
    /// Uses a single shared material pool + MaterialPropertyBlock for zero per-instance material leaks.
    /// </summary>
    public static class RelicModelLibrary
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        private static readonly Dictionary<string, GameObject> PrefabCache = new Dictionary<string, GameObject>();
        private static readonly Dictionary<string, Material> SharedMatCache = new Dictionary<string, Material>();
        private static readonly Dictionary<string, Vector3> BaseMatParams = new Dictionary<string, Vector3>(); // (metallic, smoothness, bumpScale)
        public static bool HighQualityMaterials { get; private set; }

        public static void ApplyVisualProfile(bool highQuality)
        {
            HighQualityMaterials = highQuality;
            foreach (var kv in SharedMatCache)
            {
                if (kv.Value == null) continue;
                if (BaseMatParams.TryGetValue(kv.Key, out Vector3 p))
                {
                    ApplyMatProfile(kv.Value, p.x, p.y, p.z, highQuality);
                }
            }
        }

        private static void ApplyMatProfile(Material m, float baseMetal, float baseSmooth, float baseBump, bool highQuality)
        {
            float metal = highQuality ? Mathf.Clamp01(baseMetal + 0.08f) : baseMetal;
            float smooth = highQuality ? Mathf.Clamp01(baseSmooth + 0.14f) : baseSmooth;
            float bump = highQuality ? Mathf.Clamp(baseBump + 0.22f, 0.1f, 1.3f) : baseBump;
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metal);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            if (m.HasProperty("_BumpScale")) m.SetFloat("_BumpScale", bump);
        }
        private static Material _slotRingMat;
        private static Mesh _slotRingMesh;
        private static MaterialPropertyBlock _mpb;

        /// <summary>
        /// Maps every ForgeTax relic id (all 81 in ForgeData.Relics) to a unique .obj key
        /// under Resources/Models/Relics/. Zero duplicates.
        /// </summary>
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
                case "phoenix_ash": return "phoenix_ash";
                case "worn_grip": return "grip";
                case "supply_permit": return "scroll";
                case "cracked_splice": return "cracked_splice";
                case "dragonscale_tongs": return "tongs";
                case "sealed_heart": return "heart";
                case "possessed_bellows": return "bellows";
                case "broken_holy_sword": return "sword_shard";
                case "ossuary_kings_scabbard": return "ossuary_scabbard";
                case "cracked_crown": return "cracked_crown";
                case "giants_spine": return "spine";
                case "defeated_kings_seal": return "broken_seal";
                case "blind_die": return "cursed_die";
                case "chained_hourglass": return "chained_hourglass";
                case "split_twin_mirror": return "mirror";
                case "bound_idol": return "idol";
                case "headless_bell": return "bell";
                case "collectors_hook": return "hook";
                case "thorn_weight": return "thorn_weight";
                case "charcoal_pouch": return "pouch";
                case "iron_signet": return "forgemaster_ring";
                case "blunt_mallet": return "blunt_mallet";
                case "patient_weight": return "weight";
                case "heavy_paperweight": return "paperweight";
                case "patched_apron": return "apron";
                case "cold_teacup": return "teacup";
                case "bronze_cog": return "gear";
                case "little_wind_bell": return "wind_bell";
                case "worn_voucher": return "voucher";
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
                case "royal_spike": return "royal_spike";
                case "unbroken_oath": return "oath";
                case "kings_empty_cup": return "empty_cup";
                case "oracle_die": return "oracle_die";
                case "dragon_signet": return "dragon_signet";
                case "unyielding_cornerstone": return "iron_wall";
                case "dawn_scabbard": return "dawn_scabbard";
                case "ceaseless_driveshaft": return "shaft";
                case "dragon_heart": return "dragon_heart";
                case "perfect_mana_core": return "mana_core";
                case "seal_of_twins": return "twin_seal";
                case "eternal_seed": return "seed";
                case "abyssal_pearl": return "pearl";
                case "undertakers_ledger": return "ledger";
                case "undying_wick": return "soul_lantern";
                case "royal_change": return "coin";
                case "dragons_pardon": return "pardon_scroll";
                case "wandering_ghosts_ledger": return "ghost_ledger";
                case "sickle_and_hammer": return "sickle_hammer";
                case "lifetime_contract": return "contract_pact";
                case "dawn_restored_holy_sword": return "dawn_holy_sword";
                case "ownerless_crystal_ball": return "crystal_ball";
                case "chrysalis_on_the_brink": return "cocoon";
                case "two_faced_altar": return "altar";
                case "underworld_regular_pass": return "underworld_pass";
                case "fate_carving_knife": return "knife";
                case "dopamine_syringe": return "syringe";
                default: return "worn_whetstone";
            }
        }

        /// <summary>
        /// Maps every Ghost Merchant item id (all 10 in ForgeData.GhostItems) to its 3D model key.
        /// Prefix "SWORD:" denotes reuse from SwordModelLibrary; otherwise Resources/Models/Relics/&lt;key&gt;.
        /// </summary>
        public static string GetGhostItemMeshKey(string ghostItemId)
        {
            switch (ghostItemId)
            {
                case "dragon_scale": return "Ghost/ghost_dragon_scale";
                case "regret_clock": return "Ghost/ghost_regret_clock";
                case "cool_stardust": return "Ghost/ghost_stardust";
                case "basic_iron_sword": return "SWORD:worn_sword";
                case "merchant_sword": return "Ghost/ghost_merchant_dagger"; // v25 review: ref_05 upper-right wide-bladed short dagger, not a longsword
                case "ticket_damage":
                case "ticket_hold":
                case "ticket_success":
                case "ticket_great":
                    return "Ghost/ghost_ticket";
                case "credit_stand": return "Ghost/ghost_credit_stand";
                default: return "Ghost/ghost_stardust";
            }
        }

        public static GameObject LoadRelicPrefab(string key)
        {
            if (string.IsNullOrEmpty(key)) return null;
            if (PrefabCache.TryGetValue(key, out GameObject cached) && cached != null) return cached;
            GameObject loaded = Resources.Load<GameObject>("Models/Relics/" + key);
            if (loaded != null) PrefabCache[key] = loaded;
            return loaded;
        }

        /// <summary>
        /// Instantiates the sculpted 3D model for a relic under <paramref name="parent"/>,
        /// assigns shared materials (zero new Material leaks), disables child colliders,
        /// and scales to fit within <paramref name="targetMaxExtent"/>.
        /// </summary>
        public static GameObject InstantiateRelic(string relicId, Transform parent, float targetMaxExtent = 0.34f)
        {
            string key = GetRelicMeshKey(relicId);
            GameObject prefab = LoadRelicPrefab(key);
            if (prefab == null)
            {
                Debug.LogWarning("[RelicModelLibrary] Missing relic model Resources/Models/Relics/" + key + " for " + relicId);
                return null;
            }

            GameObject inst = Object.Instantiate(prefab, parent, false);
            inst.name = "RelicObj_" + key;
            inst.transform.localPosition = Vector3.zero;
            inst.transform.localRotation = Quaternion.identity;
            inst.transform.localScale = Vector3.one;

            ApplySharedRelicMaterials(inst);
            ApplyReadabilityLift(inst);
            NormalizeScaleOnly(inst, targetMaxExtent);
            return inst;
        }

        /// <summary>
        /// Instantiates a 3D model for any of the 10 Ghost Merchant goods under <paramref name="parent"/>.
        /// Applies ghostly translucent cyan tint or ticket-kind MPB color with zero material allocations.
        /// </summary>
        /// <summary>
        /// v25 polish: dark parts (dark iron, leather...) get a small emission lift via MPB so relic
        /// silhouettes and details stay readable on the dim west shelf. Shared materials only.
        /// </summary>

        /// <summary>
        /// v25 review: the shelf 铁梳 (iron_comb.mtl iron Kd 0.30) reads as dull grey. Lift the iron parts to a
        /// lighter cool steel via MaterialPropertyBlock (shared materials untouched, model files untouched).
        /// </summary>
        private static Material _combIronMat;
        /// <summary>
        /// v25 review 70c4646: Unity's OBJ importer mirrors X, so the imported iron_comb shows its broken tooth
        /// 6th from the left when its local +Z faces the viewer (west shelf). Turn the shelf instance 180° about Y
        /// so the shelf view matches the icon. The card preview camera also sees the back, so RelicPreviewRig
        /// calls this too; the vending bays are seen from the front and already show the icon orientation.
        /// </summary>
        public static void FaceIronCombToShelfViewer(GameObject inst, string relicId)
        {
            if (inst == null || relicId != "iron_comb") return;
            inst.transform.localRotation = Quaternion.Euler(0f, 180f, 0f) * inst.transform.localRotation;
        }

        public static void ApplyIronCombShelfTint(GameObject inst, string relicId)
        {
            if (inst == null || relicId != "iron_comb") return;
            if (_combIronMat == null)
            {
                Material src = GetSharedPartMaterial("iron");
                _combIronMat = new Material(src) { name = "Mat_IronComb_PlainIron_v25" };
                // the shared iron material carries a patterned metal albedo that reads as noise on the thin teeth
                if (_combIronMat.HasProperty("_BaseMap")) _combIronMat.SetTexture("_BaseMap", null);
                if (_combIronMat.HasProperty("_MainTex")) _combIronMat.SetTexture("_MainTex", null);
                if (_combIronMat.HasProperty("_BumpMap")) _combIronMat.SetTexture("_BumpMap", null);
            }
            foreach (Renderer rr in inst.GetComponentsInChildren<Renderer>(true)) if (rr != null) rr.sharedMaterial = _combIronMat;
            if (_mpb == null) _mpb = new MaterialPropertyBlock();
            foreach (Renderer r in inst.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                string n = (r.gameObject.name + " " + (r.sharedMaterial != null ? r.sharedMaterial.name : "")).ToLowerInvariant();
                
                Color steel = new Color(0.24f, 0.25f, 0.27f, 1f); // dark iron grey, matching breakcomb.webp
                r.GetPropertyBlock(_mpb);
                _mpb.SetColor(BaseColorId, steel);
                _mpb.SetColor(ColorId, steel);
                _mpb.SetColor(EmissionColorId, new Color(0.045f, 0.048f, 0.052f, 1f));
                r.SetPropertyBlock(_mpb);
            }
        }

        /// <summary>v25 review: floating ghost sword — brighter steel so it reads as a sword against the dark wall.</summary>
        public static void ApplyGhostSwordBrighten(GameObject inst)
        {
            if (inst == null) return;
            if (_mpb == null) _mpb = new MaterialPropertyBlock();
            foreach (Renderer r in inst.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                Material m = r.sharedMaterial;
                Color c = m != null && m.HasProperty(BaseColorId) ? m.GetColor(BaseColorId) : (m != null && m.HasProperty(ColorId) ? m.GetColor(ColorId) : Color.gray);
                Color bright = Color.Lerp(c, new Color(0.92f, 0.93f, 0.96f, c.a), 0.75f);
                bright.a = c.a;
                r.GetPropertyBlock(_mpb);
                _mpb.SetColor(BaseColorId, bright);
                _mpb.SetColor(ColorId, bright);
                _mpb.SetColor(EmissionColorId, new Color(0.38f, 0.40f, 0.44f, 1f));
                r.SetPropertyBlock(_mpb);
            }
        }

        public static void ApplyReadabilityLift(GameObject inst)
        {
            if (inst == null) return;
            if (_mpb == null) _mpb = new MaterialPropertyBlock();
            foreach (Renderer r in inst.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null || r.sharedMaterial == null) continue;
                Material m = r.sharedMaterial;
                Color c = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : (m.HasProperty("_Color") ? m.GetColor("_Color") : Color.gray);
                float lum = 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;
                if (lum >= 0.55f) continue;
                float lift = Mathf.Lerp(0.55f, 0.10f, lum / 0.55f);
                Color e = m.HasProperty("_EmissionColor") ? m.GetColor("_EmissionColor") : Color.black;
                r.GetPropertyBlock(_mpb);
                _mpb.SetColor("_EmissionColor", e + new Color(c.r, c.g, c.b) * lift + new Color(lift, lift, lift) * 0.45f);
                r.SetPropertyBlock(_mpb);
            }
        }

        private static void ApplyGhostSheenMpb(GameObject inst)
        {
            foreach (Renderer r in inst.GetComponentsInChildren<Renderer>(true)) ApplyGhostSheenToRenderer(r);
        }

        /// <summary>Faint cool sheen on a ghost good without replacing its own colour.</summary>
        private static void ApplyGhostSheenToRenderer(Renderer r)
        {
            if (r == null) return;
            _mpb ??= new MaterialPropertyBlock();
            r.GetPropertyBlock(_mpb);
            _mpb.SetColor("_EmissionColor", new Color(0.05f, 0.10f, 0.13f));
            r.SetPropertyBlock(_mpb);
        }

        /// </summary>
        public static GameObject InstantiateGhostItem(string ghostItemId, Transform parent, float targetMaxExtent = 0.34f)
        {
            string key = GetGhostItemMeshKey(ghostItemId);
            GameObject inst;
            if (key.StartsWith("SWORD:"))
            {
                string swordFormId = key.Substring("SWORD:".Length);
                inst = new GameObject("GhostSword_" + ghostItemId);
                inst.transform.SetParent(parent, false);
                inst.transform.localPosition = Vector3.zero;
                inst.transform.localRotation = Quaternion.Euler(0f, 0f, 38f);
                inst.transform.localScale = Vector3.one;
                SwordModelLibrary.InstantiateSwordModel(swordFormId, inst.transform, out _);
                foreach (Collider col in inst.GetComponentsInChildren<Collider>(true)) col.enabled = false;
                NormalizeScaleOnly(inst, targetMaxExtent * 2.6f);
                ApplyGhostSwordBrighten(inst); // keep the sword's own colours, brightened so it reads on the dark wall
                return inst;
            }

            GameObject prefab = LoadRelicPrefab(key);
            if (prefab == null)
            {
                Debug.LogWarning("[RelicModelLibrary] Missing ghost model Resources/Models/Relics/" + key + " for " + ghostItemId);
                return null;
            }

            inst = Object.Instantiate(prefab, parent, false);
            inst.name = "GhostObj_" + ghostItemId;
            inst.transform.localPosition = Vector3.zero;
            // ref_05: the dagger floats diagonally, tip toward the upper left of the viewer.
            // Viewed from the front, this is the merchant's own upper right (+X).
            inst.transform.localRotation = ghostItemId == "merchant_sword" ? Quaternion.Euler(0f, 0f, -52f) : Quaternion.identity;
            inst.transform.localScale = Vector3.one;

            ApplySharedRelicMaterials(inst);
            if (ghostItemId == "merchant_sword")
            {
                // Scale by the true pommel-to-tip length rather than the projected diagonal extent.
                float length = 0f;
                foreach (MeshFilter mf in inst.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mf.sharedMesh == null) continue;
                    Bounds mb = mf.sharedMesh.bounds;
                    Vector3 size = inst.transform.InverseTransformVector(mf.transform.TransformVector(mb.size));
                    length = Mathf.Max(length, Mathf.Abs(size.x));
                    length = Mathf.Max(length, Mathf.Abs(size.y));
                    length = Mathf.Max(length, Mathf.Abs(size.z));
                }
                // The generated model is authored at 0.50 m; preserve the smaller scale for previews.
                if (targetMaxExtent >= 0.5f && length > 0.0001f)
                    inst.transform.localScale *= targetMaxExtent / length;
                else
                    NormalizeScaleOnly(inst, targetMaxExtent);
            }
            else
            {
                NormalizeScaleOnly(inst, targetMaxExtent);
            }

            // Ticket variants share ghost_ticket.obj and recolor via MaterialPropertyBlock
            Color ticketBase, ticketEmit;
            if (TryGetGhostTicketColors(ghostItemId, out ticketBase, out ticketEmit))
            {
                ApplyGhostTintMpb(inst, ticketBase, ticketEmit);
            }
            else
            {
                // Keep each good's own part colours (brass, gold, iron...); the "ghost_cyan" body part
                // gets an item-specific recognisable colour instead of one flat cyan for everything.
                Color body;
                switch (ghostItemId)
                {
                    case "cool_stardust": body = new Color(0.36f, 0.62f, 0.98f, 1f); break;   // blue pouch
                    case "dragon_scale": body = new Color(0.30f, 0.72f, 0.52f, 1f); break;    // green scale
                    case "regret_clock": body = new Color(0.86f, 0.70f, 0.40f, 1f); break;    // brass clock face
                    default: body = new Color(0.62f, 0.80f, 0.92f, 1f); break;
                }
                foreach (Renderer r in inst.GetComponentsInChildren<Renderer>(true))
                {
                    if (r == null || r.sharedMaterial == null) continue;
                    if (ghostItemId == "merchant_sword")
                    {
                        r.SetPropertyBlock(null);
                        continue;
                    }
                    if (!r.sharedMaterial.name.Contains("ghost")) { ApplyGhostSheenToRenderer(r); continue; }
                    _mpb ??= new MaterialPropertyBlock();
                    r.GetPropertyBlock(_mpb);
                    _mpb.SetColor("_BaseColor", body);
                    _mpb.SetColor("_Color", body);
                    _mpb.SetColor("_EmissionColor", body * 0.18f);
                    r.SetPropertyBlock(_mpb);
                }
            }
            return inst;
        }

        private static bool TryGetGhostTicketColors(string ghostItemId, out Color baseCol, out Color emitCol)
        {
            switch (ghostItemId)
            {
                case "ticket_damage":
                    baseCol = new Color(0.96f, 0.50f, 0.20f, 0.95f);
                    emitCol = new Color(0.65f, 0.26f, 0.06f);
                    return true;
                case "ticket_hold":
                    baseCol = new Color(0.66f, 0.72f, 0.78f, 0.95f);
                    emitCol = new Color(0.24f, 0.30f, 0.36f);
                    return true;
                case "ticket_success":
                    baseCol = new Color(0.32f, 0.88f, 0.46f, 0.95f);
                    emitCol = new Color(0.12f, 0.52f, 0.20f);
                    return true;
                case "ticket_great":
                    baseCol = new Color(1.00f, 0.82f, 0.26f, 0.95f);
                    emitCol = new Color(0.65f, 0.46f, 0.08f);
                    return true;
                default:
                    baseCol = Color.white;
                    emitCol = Color.black;
                    return false;
            }
        }

        private static void ApplyGhostTintMpb(GameObject inst, Color baseCol, Color emitCol)
        {
            if (_mpb == null) _mpb = new MaterialPropertyBlock();
            foreach (Renderer r in inst.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                r.GetPropertyBlock(_mpb);
                _mpb.SetColor(BaseColorId, baseCol);
                _mpb.SetColor(ColorId, baseCol);
                _mpb.SetColor(EmissionColorId, emitCol);
                r.SetPropertyBlock(_mpb);
            }
        }

        private static void ApplySharedRelicMaterials(GameObject inst)
        {
            foreach (Renderer r in inst.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                string part = (r.gameObject.name + " " + (r.sharedMaterial != null ? r.sharedMaterial.name : "")).ToLowerInvariant();
                bool isMerchantKnife = false;
                Material[] knifeMats = r.sharedMaterials;
                foreach (Material km in knifeMats)
                {
                    if (km != null && (km.name.Contains("merchant_knife_") || km.name.Contains("MerchantKnife_")))
                        isMerchantKnife = true;
                }
                if (isMerchantKnife)
                {
                    // Unity may merge the OBJ into one renderer; map every submesh independently.
                    for (int m = 0; m < knifeMats.Length; m++)
                    {
                        string n = knifeMats[m] != null ? knifeMats[m].name.ToLowerInvariant() : "";
                        string kind = n.Contains("edge") ? "edge" : n.Contains("guard") ? "guard" : n.Contains("wrap") ? "wrap" : n.Contains("grip") ? "grip" : "blade";
                        knifeMats[m] = GetMerchantKnifeMaterial(kind);
                    }
                    r.sharedMaterials = knifeMats;
                }
                else
                    r.sharedMaterial = GetSharedPartMaterial(part);
                r.shadowCastingMode = HighQualityMaterials
                    ? UnityEngine.Rendering.ShadowCastingMode.On
                    : UnityEngine.Rendering.ShadowCastingMode.Off;
                foreach (Collider col in r.GetComponents<Collider>()) col.enabled = false;
            }
        }

        /// <summary>
        /// v25 polish: flat/thin relics (combs, knives, tablets...) whose broad face points sideways are turned
        /// so the broad face looks toward the viewer (worldViewDir = direction from object toward camera).
        /// </summary>
        public static void FaceBroadSideToViewer(GameObject inst, Vector3 worldViewDir)
        {
            if (inst == null) return;
            MeshFilter[] mfs = inst.GetComponentsInChildren<MeshFilter>(true);
            if (mfs.Length == 0) return;
            // local bounds of the instance root
            Bounds lb = new Bounds(); bool any = false;
            Matrix4x4 toRoot = inst.transform.worldToLocalMatrix;
            foreach (MeshFilter mf in mfs)
            {
                if (mf == null || mf.sharedMesh == null) continue;
                Bounds mb = mf.sharedMesh.bounds;
                Matrix4x4 m = toRoot * mf.transform.localToWorldMatrix;
                for (int sx = -1; sx <= 1; sx += 2) for (int sy = -1; sy <= 1; sy += 2) for (int szz = -1; szz <= 1; szz += 2)
                {
                    Vector3 p = m.MultiplyPoint3x4(mb.center + Vector3.Scale(mb.extents, new Vector3(sx, sy, szz)));
                    if (!any) { lb = new Bounds(p, Vector3.zero); any = true; } else lb.Encapsulate(p);
                }
            }
            if (!any) return;
            Vector3 bsz = lb.size;
            // Only thin plate-like objects standing upright (thin horizontal axis, height not tiny)
            float thin = Mathf.Min(bsz.x, bsz.z);
            float wide = Mathf.Max(bsz.x, bsz.z);
            if (wide < 1e-4f || thin > wide * 0.45f) return;
            if (bsz.y < wide * 0.35f) return; // lying flat objects stay flat
            bool thinAlongX = bsz.x < bsz.z; // broad face normal is local X
            Vector3 normalWorld = inst.transform.TransformDirection(thinAlongX ? Vector3.right : Vector3.forward);
            normalWorld.y = 0f;
            Vector3 view = worldViewDir; view.y = 0f;
            if (normalWorld.sqrMagnitude < 1e-6f || view.sqrMagnitude < 1e-6f) return;
            float ang = Vector3.SignedAngle(normalWorld, view, Vector3.up);
            // choose the smaller turn (front or back face)
            if (ang > 90f) ang -= 180f;
            if (ang < -90f) ang += 180f;
            inst.transform.Rotate(Vector3.up, ang, Space.World);
        }

        public static void NormalizeScaleOnly(GameObject inst, float targetMaxExtent)
        {
            if (inst == null || targetMaxExtent <= 0.001f) return;
            if (!TryComputeWorldBounds(inst, out Bounds b)) return;
            float maxExt = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
            if (maxExt > 0.0001f)
            {
                float factor = targetMaxExtent / maxExt;
                // Keep within sensible bounds so already-proportioned relics look natural (0.28..0.36m)
                inst.transform.localScale *= factor;
            }
        }

        /// <summary>
        /// Normalizes the instance scale to <paramref name="targetMaxExtent"/> and translates it vertically
        /// so its exact rendered world Bounds.min.y sits flush at padTopWorldY + 0.002m.
        /// </summary>
        public static void NormalizeAndSeat(GameObject inst, float padTopWorldY, float targetMaxExtent = 0.34f)
        {
            if (inst == null) return;
            inst.transform.localPosition = Vector3.zero;
            inst.transform.localScale = Vector3.one;
            NormalizeScaleOnly(inst, targetMaxExtent);

            if (!TryComputeWorldBounds(inst, out Bounds b)) return;
            // Center X/Z on parent anchor and seat bottom flush at padTopWorldY + 0.002m
            Vector3 anchorPos = inst.transform.parent != null ? inst.transform.parent.position : inst.transform.position;
            float dx = anchorPos.x - b.center.x;
            float dz = anchorPos.z - b.center.z;
            float dy = (padTopWorldY + 0.002f) - b.min.y;
            inst.transform.position += new Vector3(dx, dy, dz);
        }

        public static bool TryComputeWorldBounds(GameObject root, out Bounds bounds)
        {
            bounds = new Bounds();
            if (root == null) return false;
            bool any = false;
            foreach (MeshFilter mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf == null || mf.sharedMesh == null) continue;
                Renderer mr = mf.GetComponent<Renderer>();
                if (mr != null && !mr.enabled) continue;
                Bounds lb = mf.sharedMesh.bounds;
                Matrix4x4 m = mf.transform.localToWorldMatrix;
                Vector3 c = lb.center;
                Vector3 e = lb.extents;
                for (int sx = -1; sx <= 1; sx += 2)
                for (int sy = -1; sy <= 1; sy += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    Vector3 wp = m.MultiplyPoint3x4(c + new Vector3(e.x * sx, e.y * sy, e.z * sz));
                    if (!any) { bounds = new Bounds(wp, Vector3.zero); any = true; }
                    else bounds.Encapsulate(wp);
                }
            }
            if (any) return true;
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null || !r.enabled) continue;
                Bounds rb = r.bounds;
                if (rb.size.sqrMagnitude <= 1e-9f) continue;
                if (!any) { bounds = rb; any = true; }
                else bounds.Encapsulate(rb);
            }
            return any;
        }

        public static Color GetRarityColor(RelicRarity rarity)
        {
            switch (rarity)
            {
                case RelicRarity.Legendary: return new Color(0.95f, 0.71f, 0.24f, 1f); // #F2B63D
                case RelicRarity.Rare:      return new Color(0.31f, 0.60f, 0.95f, 1f); // #4E9AF1
                default:                    return new Color(0.78f, 0.75f, 0.68f, 1f); // #C8BEAE
            }
        }

        public static float GetRarityGlowIntensity(RelicRarity rarity)
        {
            switch (rarity)
            {
                case RelicRarity.Legendary: return 0.85f;
                case RelicRarity.Rare:      return 0.55f;
                default:                    return 0.25f;
            }
        }

        public static Material GetSharedPartMaterial(string part)
        {
            string kind;
            Color tint;
            string tex = "metal";
            float metallic = 0.7f, smooth = 0.45f;
            Color emission = Color.black;

            if (part.Contains("ghost_cyan") || part.Contains("ghost"))
            {
                kind = "ghost_cyan";
                tint = new Color(0.42f, 0.88f, 1.00f, 0.92f);
                metallic = 0.1f; smooth = 0.75f;
                emission = new Color(0.22f, 0.62f, 0.88f) * 1.15f;
            }
            else if (part.Contains("brass")) { kind = "brass"; tint = new Color(0.92f, 0.74f, 0.34f); metallic = 0.75f; smooth = 0.42f; }
            else if (part.Contains("gold")) { kind = "gold"; tint = new Color(1.0f, 0.82f, 0.36f); metallic = 0.78f; smooth = 0.44f; }
            else if (part.Contains("stone")) { kind = "stone"; tint = new Color(0.62f, 0.58f, 0.54f); tex = "brick"; metallic = 0.05f; smooth = 0.25f; }
            else if (part.Contains("wood")) { kind = "wood"; tint = new Color(0.70f, 0.50f, 0.32f); tex = "wood"; metallic = 0.02f; smooth = 0.32f; }
            else if (part.Contains("leather")) { kind = "leather"; tint = new Color(0.48f, 0.31f, 0.19f); tex = "wood"; metallic = 0.02f; smooth = 0.28f; }
            else if (part.Contains("cloth")) { kind = "cloth"; tint = new Color(0.78f, 0.72f, 0.58f); tex = "wood"; metallic = 0.0f; smooth = 0.18f; }
            else if (part.Contains("bone")) { kind = "bone"; tint = new Color(0.86f, 0.80f, 0.66f); metallic = 0.05f; smooth = 0.42f; }
            else if (part.Contains("glass")) { kind = "glass"; tint = new Color(0.62f, 0.80f, 0.92f); metallic = 0.1f; smooth = 0.9f; emission = new Color(0.14f, 0.28f, 0.42f) * 0.65f; }
            else if (part.Contains("glow")) { kind = "glow"; tint = new Color(1.0f, 0.62f, 0.20f); metallic = 0.0f; smooth = 0.6f; emission = new Color(1.0f, 0.48f, 0.12f) * 1.1f; }
            else if (part.Contains("gem")) { kind = "gem"; tint = new Color(0.78f, 0.16f, 0.20f); metallic = 0.15f; smooth = 0.85f; emission = new Color(0.55f, 0.06f, 0.08f) * 0.8f; }
            else { kind = "iron"; tint = new Color(0.44f, 0.46f, 0.50f); metallic = 0.65f; smooth = 0.36f; }

            if (SharedMatCache.TryGetValue(kind, out Material m) && m != null) return m;

            Shader shader = Shader.Find("ForgeTax/WorkshopLit");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            m = new Material(shader);
            m.name = "Mat_RelicLib_" + kind;
            if (m.HasProperty(BaseColorId)) m.SetColor(BaseColorId, tint);
            if (m.HasProperty(ColorId)) m.SetColor(ColorId, tint);

            float baseBump = kind == "stone" ? 0.8f : 0.6f;
            if (kind != "ghost_cyan")
            {
                Texture2D albedo = Resources.Load<Texture2D>("RelicTex/" + tex + "_albedo");
                if (albedo != null && m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", albedo);
                Texture2D normal = Resources.Load<Texture2D>("RelicTex/" + tex + "_normal");
                if (normal != null && m.HasProperty("_BumpMap"))
                {
                    m.SetTexture("_BumpMap", normal);
                }
            }
            BaseMatParams[kind] = new Vector3(metallic, smooth, baseBump);
            ApplyMatProfile(m, metallic, smooth, baseBump, HighQualityMaterials);
            if (m.HasProperty(EmissionColorId))
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor(EmissionColorId, emission);
            }
            SharedMatCache[kind] = m;
            return m;
        }

        private static Material GetMerchantKnifeMaterial(string part)
        {
            string key = "MerchantKnife_" + part;
            if (SharedMatCache.TryGetValue(key, out Material cached) && cached != null) return cached;

            Shader shader = Shader.Find("ForgeTax/WorkshopLit");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Lit");
            Color color;
            float metallic = 0.15f, smoothness = 0.25f;
            switch (part)
            {
                case "edge": color = new Color(0.180f, 0.255f, 0.260f, 1f); break;
                case "guard": color = new Color(0.100f, 0.150f, 0.130f, 1f); break;
                case "grip":
                    color = new Color(0.065f, 0.060f, 0.052f, 1f);
                    metallic = 0f; smoothness = 0.15f;
                    break;
                case "wrap":
                    color = new Color(0.105f, 0.140f, 0.115f, 1f);
                    metallic = 0f; smoothness = 0.15f;
                    break;
                default: color = new Color(0.110f, 0.190f, 0.155f, 1f); break;
            }
            Material mat = new Material(shader) { name = "Mat_RelicLib_" + key };
            if (mat.HasProperty(BaseColorId)) mat.SetColor(BaseColorId, color);
            if (mat.HasProperty(ColorId)) mat.SetColor(ColorId, color);
            if (mat.HasProperty(EmissionColorId))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor(EmissionColorId, color * 0.08f); // minimal readability, still dark metal
            }
            if (mat.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", 0f);
            BaseMatParams[key] = new Vector3(metallic, smoothness, 0f);
            ApplyMatProfile(mat, metallic, smoothness, 0f, HighQualityMaterials);
            SharedMatCache[key] = mat;
            return mat;
        }

        public static Material GetSharedSlotRingMaterial()
        {
            if (_slotRingMat != null) return _slotRingMat;
            Shader shader = Shader.Find("ForgeTax/WorkshopLit");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            _slotRingMat = new Material(shader);
            _slotRingMat.name = "Mat_RelicSlotRing_Shared";
            if (_slotRingMat.HasProperty(BaseColorId)) _slotRingMat.SetColor(BaseColorId, Color.white);
            if (_slotRingMat.HasProperty(ColorId)) _slotRingMat.SetColor(ColorId, Color.white);
            if (_slotRingMat.HasProperty("_Metallic")) _slotRingMat.SetFloat("_Metallic", 0.5f);
            if (_slotRingMat.HasProperty("_Smoothness")) _slotRingMat.SetFloat("_Smoothness", 0.6f);
            if (_slotRingMat.HasProperty(EmissionColorId))
            {
                _slotRingMat.EnableKeyword("_EMISSION");
                _slotRingMat.SetColor(EmissionColorId, Color.white * 0.4f);
            }
            return _slotRingMat;
        }

        public static Mesh GetOrCreateSlotRingMesh()
        {
            if (_slotRingMesh != null) return _slotRingMesh;
            const int segs = 28;
            const float rIn = 0.165f;
            const float rOut = 0.195f;
            const float h = 0.006f;

            var verts = new Vector3[segs * 2];
            var norms = new Vector3[segs * 2];
            var tris = new int[segs * 6];
            for (int i = 0; i < segs; i++)
            {
                float a = (Mathf.PI * 2f * i) / segs;
                float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                verts[i * 2] = new Vector3(ca * rIn, h, sa * rIn);
                verts[i * 2 + 1] = new Vector3(ca * rOut, h, sa * rOut);
                norms[i * 2] = Vector3.up;
                norms[i * 2 + 1] = Vector3.up;

                int ni = (i + 1) % segs;
                int t = i * 6;
                tris[t] = i * 2;
                tris[t + 1] = ni * 2 + 1;
                tris[t + 2] = i * 2 + 1;
                tris[t + 3] = i * 2;
                tris[t + 4] = ni * 2;
                tris[t + 5] = ni * 2 + 1;
            }
            _slotRingMesh = new Mesh { name = "RelicSlotRingMesh" };
            _slotRingMesh.vertices = verts;
            _slotRingMesh.normals = norms;
            _slotRingMesh.triangles = tris;
            _slotRingMesh.RecalculateBounds();
            return _slotRingMesh;
        }

        public static void ApplySlotRingColor(Renderer ringRenderer, RelicRarity rarity)
        {
            if (ringRenderer == null) return;
            if (_mpb == null) _mpb = new MaterialPropertyBlock();
            Color col = GetRarityColor(rarity);
            float intensity = GetRarityGlowIntensity(rarity);
            ringRenderer.GetPropertyBlock(_mpb);
            _mpb.SetColor(BaseColorId, col);
            _mpb.SetColor(ColorId, col);
            _mpb.SetColor(EmissionColorId, col * intensity);
            ringRenderer.SetPropertyBlock(_mpb);
        }
    }
}

namespace ForgeTax.Workshop
{
    /// <summary>
    /// v25 polish (Track A side): while the relic / vending / ghost shop modal is open, hide in-game HUD
    /// elements that overlap it (starter guide banner, aim prompt pill, bottom-right gameplay buttons that
    /// duplicate the panel's own controls). Only hides objects that were visible; restores them on close.
    /// </summary>
    public sealed class ModalHudOcclusionGuard : MonoBehaviour
    {
        private readonly System.Collections.Generic.List<GameObject> _hidden = new System.Collections.Generic.List<GameObject>();
        private ForgeTax.UI.RelicPanelOverlay _panel;
        private ForgeTax.UI.MinimalHudController _hud;
        private ForgeGameController _ctrl;
        private WorkshopCameraRig _camRig;
        private Camera _viewCam;
        private Transform _badgeTransform;
        private UnityEngine.UI.Text _badgeLabel;
        private UnityEngine.UI.LayoutElement _badgeLe;
        private RectTransform _badgeRow;
        private Canvas _cachedPillCanvas;
        private Camera _cachedPillUiCam;
        private string _lastBadgeText;
        private int _lastAppliedFrame = -1;
        private bool _wasOpen;

        private void OnEnable() { Canvas.willRenderCanvases += Apply; Camera.onPreRender += OnCamPreRender; }
        private void OnCamPreRender(Camera c)
        {
            if (c != null && c.targetTexture != null) return;
            Apply();
        }
        private void OnDestroy() { Canvas.willRenderCanvases -= Apply; Camera.onPreRender -= OnCamPreRender; }

        // Runs in play mode and in edit-mode batch captures (LateUpdate does not run outside play mode).
        private void LateUpdate() { Apply(); }

        public void ApplyNow()
        {
            _lastAppliedFrame = -1;
            Apply();
        }

        private void Apply()
        {
            if (Application.isPlaying)
            {
                int f = Time.frameCount;
                if (_lastAppliedFrame == f) return;
                _lastAppliedFrame = f;
            }
            if (_panel == null) _panel = FindObjectOfType<ForgeTax.UI.RelicPanelOverlay>(true);
            if (_hud == null) _hud = FindObjectOfType<ForgeTax.UI.MinimalHudController>(true);
            if (_ctrl == null) _ctrl = FindObjectOfType<ForgeGameController>(true);
            bool open = _panel != null && _panel.IsOpen;
            FixSlotBadge();
            if (open)
            {
                if (_hud != null)
                {
                    HideIfVisible(_hud.starterHintBanner);
                    HideIfVisible(_hud.aimPromptRoot);
                    if (_hud.bottomActionBarRect != null) HideIfVisible(_hud.bottomActionBarRect.gameObject);
                    if (_hud.relicActionBarRect != null) HideIfVisible(_hud.relicActionBarRect.gameObject);
                }
                if (_pillRect == null)
                {
                    GameObject pill = GameObject.Find("AimPromptPill");
                    if (pill != null) CachePillRefs(pill);
                }
                if (_pillRect != null) HideIfVisible(_pillRect.gameObject);
            }
            else if (_wasOpen)
            {
                foreach (GameObject go in _hidden)
                {
                    if (go == null) continue;
                    // Never resurrect the legacy starter banner after closing a modal.
                    if (_hud != null && go == _hud.starterHintBanner) continue;
                    go.SetActive(true);
                }
                _hidden.Clear();
            }
            _wasOpen = open;
        }

        private void CachePillRefs(GameObject pill)
        {
            _pillRect = pill.GetComponent<RectTransform>();
            if (_pillRect == null) return;
            _pillBasePos = _pillRect.anchoredPosition;
            _pillBaseSize = _pillRect.sizeDelta;
            _pillText = pill.GetComponentInChildren<UnityEngine.UI.Text>(true);
            _cachedPillCanvas = _pillRect.GetComponentInParent<Canvas>();
            _cachedPillUiCam = _cachedPillCanvas != null && _cachedPillCanvas.renderMode != RenderMode.ScreenSpaceOverlay
                ? _cachedPillCanvas.worldCamera
                : null;
        }


        // ---- v25 review: top slot badge wraps/clips; equipped-relic hover covers shelf models ----
        private RectTransform _pillRect;
        private Vector2 _pillBasePos;
        private Vector2 _pillBaseSize;
        private bool _pillMoved;
        private UnityEngine.UI.Text _pillText;

        private static float row0Height(Transform badge)
        {
            RectTransform row = badge.parent as RectTransform;
            return row != null ? row.rect.height : 0f;
        }

        private void FixSlotBadge()
        {
            if (_panel == null) return;
            if (_badgeTransform == null)
            {
                foreach (Transform t in _panel.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name == "BadgeSlots") { _badgeTransform = t; break; }
                }
                if (_badgeTransform == null) return;
                _badgeLabel = _badgeTransform.GetComponentInChildren<UnityEngine.UI.Text>(true);
                _badgeLe = _badgeTransform.GetComponent<UnityEngine.UI.LayoutElement>();
                _badgeRow = _badgeTransform.parent as RectTransform;
            }
            if (_badgeLabel == null || _badgeLe == null) return;
            string currentText = _badgeLabel.text ?? string.Empty;
            bool textChanged = currentText != _lastBadgeText;
            if (!textChanged && Application.isPlaying) return;
            _lastBadgeText = currentText;

            _badgeLabel.horizontalOverflow = HorizontalWrapMode.Overflow;
            _badgeLabel.verticalOverflow = VerticalWrapMode.Overflow;
            float need = _badgeLabel.preferredWidth + 28f;
            float w = Mathf.Max(210f, need);
            bool layoutDirty = textChanged;
            if (!Mathf.Approximately(_badgeLe.preferredWidth, w)) { _badgeLe.preferredWidth = w; _badgeLe.minWidth = w; layoutDirty = true; }
            RectTransform brt = _badgeTransform as RectTransform;
            if (brt != null && brt.rect.width < w - 0.5f) { brt.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, w); layoutDirty = true; }
            RectTransform lrt = _badgeLabel.rectTransform;
            if (brt != null && lrt.rect.width < w - 8f)
            {
                lrt.anchorMin = new Vector2(0f, 0f); lrt.anchorMax = new Vector2(1f, 1f);
                lrt.offsetMin = new Vector2(4f, 0f); lrt.offsetMax = new Vector2(-4f, 0f);
                layoutDirty = true;
            }
            float rowH = row0Height(_badgeTransform);
            if (brt != null && rowH > 0f && brt.rect.height > rowH + 0.5f)
            {
                brt.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, rowH);
                layoutDirty = true;
            }
            _badgeLabel.verticalOverflow = VerticalWrapMode.Overflow;
            _badgeLabel.alignment = TextAnchor.MiddleCenter;
            _badgeLabel.resizeTextForBestFit = false;
            _badgeLabel.fontSize = 16;
            if (layoutDirty && _badgeRow != null) UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate(_badgeRow);
        }

        private Camera FindViewCamera()
        {
            if (_viewCam != null) return _viewCam;
            if (_camRig == null) _camRig = FindObjectOfType<WorkshopCameraRig>();
            if (_camRig != null)
            {
                _viewCam = _camRig.GetComponentInChildren<Camera>(true);
                if (_viewCam != null) return _viewCam;
            }
            _viewCam = Camera.main;
            return _viewCam;
        }

        /// <summary>
        /// Moves the equipped-relic inspect strip off the shelf models: below the lowest slot model if there is
        /// room, otherwise into the empty wall area right of the shelf. Restores the default placement otherwise.
        /// </summary>
        private void PlaceEquippedRelicHover()
        {
            // v28: disabled — AimPromptPill placement is owned exclusively by MinimalHudController.
            return;
        }


        private void HideIfVisible(GameObject go)
        {
            if (go == null || !go.activeSelf) return;
            go.SetActive(false);
            if (!_hidden.Contains(go)) _hidden.Add(go);
        }

        private void OnDisable()
        {
            foreach (GameObject go in _hidden) if (go != null) go.SetActive(true);
            _hidden.Clear();
        }
    }
}
