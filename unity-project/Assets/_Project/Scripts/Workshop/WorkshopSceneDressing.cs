using System.Collections.Generic;
using UnityEngine;

namespace ForgeTax.Workshop
{
    /// <summary>
    /// Runtime-only workshop scene dressing reproducing Steam ForgeTax's architectural detail
    /// (docs/original_refs/ref_01..ref_06) without touching WorkshopMain.unity on disk:
    /// - 3 wrought-iron hanging ceiling lamps on CeilingBeam_0/1/2
    /// - 4 beveled stone corner pilasters, dark timber baseboards, and beam corbel brackets
    /// - Wooden quench barrel beside the Anvil/Door, stacked forged ingots near the Furnace
    /// - Upgraded 10-link forged iron hanging chain + forge hook replacing placeholder NW cylinders
    /// - 3 carved stone backing blocks behind DragonClaw_0/1/2 &amp; subtle counter corner moldings
    /// Zero colliders added; all materials shared &amp; destroyed cleanly on OnDestroy.
    /// </summary>
    public sealed class WorkshopSceneDressing : MonoBehaviour
    {
        private GameObject _root;
        private readonly List<Material> _ownedMaterials = new List<Material>(8);
        private bool _built;

        private Material _ironMat;
        private Material _darkTimberMat;
        private Material _stoneTrimMat;
        private Material _lampGlowMat;
        private Material _waterMat;
        private Material _steelIngotMat;

        private void Start()
        {
            BuildDressingIfNeeded();
        }

        public void BuildDressingIfNeeded()
        {
            if (_built) return;
            _built = true;

            _root = new GameObject("WorkshopSceneDressing_v29");
            _root.transform.SetParent(transform, false);

            CreateSharedMaterials();

            BuildHangingLamps();
            BuildCornerPilasters();
            BuildWallBaseboards();
            BuildBeamCorbelBrackets();
            BuildQuenchBarrel();
            BuildIngotStack();
            BuildUpgradedNwChain();
            BuildDragonStrikeBackingBlocks();
            BuildCounterCornerMoldings();
            ApplyRuntimeLightingLift();
        }

        private void OnDestroy()
        {
            for (int i = 0; i < _ownedMaterials.Count; i++)
            {
                if (_ownedMaterials[i] != null)
                {
                    if (Application.isPlaying) Destroy(_ownedMaterials[i]);
                    else DestroyImmediate(_ownedMaterials[i]);
                }
            }
            _ownedMaterials.Clear();
            if (_root != null)
            {
                if (Application.isPlaying) Destroy(_root);
                else DestroyImmediate(_root);
                _root = null;
            }
        }

        private Material MakeLitMaterial(string name, Color color, float metallic, float smoothness, Color? emission = null)
        {
            Shader s = Shader.Find("ForgeTax/WorkshopLit") ?? Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var m = new Material(s) { name = name };
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            if (m.HasProperty("_Color")) m.SetColor("_Color", color);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            if (emission.HasValue && m.HasProperty("_EmissionColor"))
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emission.Value);
            }
            _ownedMaterials.Add(m);
            return m;
        }

        private void CreateSharedMaterials()
        {
            _ironMat = MakeLitMaterial("Dress_Iron", new Color(0.22f, 0.22f, 0.25f, 1f), 0.78f, 0.40f);
            _darkTimberMat = MakeLitMaterial("Dress_DarkTimber", new Color(0.32f, 0.22f, 0.15f, 1f), 0.04f, 0.20f);
            _stoneTrimMat = MakeLitMaterial("Dress_StoneTrim", new Color(0.36f, 0.33f, 0.30f, 1f), 0.0f, 0.15f);
            _lampGlowMat = MakeLitMaterial("Dress_LampGlow", new Color(1.0f, 0.84f, 0.50f, 1f), 0.0f, 0.5f, new Color(1.0f, 0.78f, 0.45f) * 2.4f);
            _waterMat = MakeLitMaterial("Dress_QuenchWater", new Color(0.08f, 0.14f, 0.19f, 1f), 0.15f, 0.88f);
            _steelIngotMat = MakeLitMaterial("Dress_SteelIngot", new Color(0.38f, 0.40f, 0.45f, 1f), 0.86f, 0.52f);
        }

        private GameObject AddPrim(PrimitiveType type, Transform parent, string name, Vector3 localPos, Vector3 localScale, Vector3 localEuler, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            go.transform.localEulerAngles = localEuler;
            var col = go.GetComponent<Collider>();
            if (col != null)
            {
                if (Application.isPlaying) Destroy(col);
                else DestroyImmediate(col);
            }
            var r = go.GetComponent<Renderer>();
            if (r != null)
            {
                r.sharedMaterial = mat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            return go;
        }

        private void BuildHangingLamps()
        {
            Vector3[] anchors =
            {
                new Vector3(-0.74f, 3.84f, 2.15f), // Above Anvil
                new Vector3( 0.35f, 3.84f, 0.00f), // Center aisle
                new Vector3(-0.35f, 3.84f,-2.15f), // South-West / Vending aisle
            };

            for (int i = 0; i < anchors.Length; i++)
            {
                var lamp = new GameObject("HangingLamp_" + i);
                lamp.transform.SetParent(_root.transform, false);
                lamp.transform.position = anchors[i];

                // Beam mount collar + vertical suspension rod (y=0 -> -0.78)
                AddPrim(PrimitiveType.Cube, lamp.transform, "Mount", new Vector3(0f, -0.04f, 0f), new Vector3(0.11f, 0.08f, 0.11f), Vector3.zero, _ironMat);
                AddPrim(PrimitiveType.Cylinder, lamp.transform, "Rod", new Vector3(0f, -0.40f, 0f), new Vector3(0.025f, 0.36f, 0.025f), Vector3.zero, _ironMat);
                // Forged suspension ring
                AddPrim(PrimitiveType.Cylinder, lamp.transform, "Ring", new Vector3(0f, -0.76f, 0f), new Vector3(0.08f, 0.025f, 0.08f), new Vector3(90f, 0f, 0f), _ironMat);
                // Flared octagonal-style iron hood
                AddPrim(PrimitiveType.Cylinder, lamp.transform, "HoodCap", new Vector3(0f, -0.82f, 0f), new Vector3(0.24f, 0.03f, 0.24f), Vector3.zero, _ironMat);
                AddPrim(PrimitiveType.Cylinder, lamp.transform, "HoodRim", new Vector3(0f, -0.88f, 0f), new Vector3(0.42f, 0.028f, 0.42f), Vector3.zero, _ironMat);
                // Warm filament core
                AddPrim(PrimitiveType.Sphere, lamp.transform, "Bulb", new Vector3(0f, -0.96f, 0f), new Vector3(0.15f, 0.18f, 0.15f), Vector3.zero, _lampGlowMat);
                // 4 cage bars around bulb
                for (int b = 0; b < 4; b++)
                {
                    float ang = (b * 90f + 45f) * Mathf.Deg2Rad;
                    Vector3 bp = new Vector3(Mathf.Cos(ang) * 0.135f, -0.97f, Mathf.Sin(ang) * 0.135f);
                    AddPrim(PrimitiveType.Cylinder, lamp.transform, "Cage_" + b, bp, new Vector3(0.016f, 0.11f, 0.016f), Vector3.zero, _ironMat);
                }
                AddPrim(PrimitiveType.Cylinder, lamp.transform, "CageBottom", new Vector3(0f, -1.07f, 0f), new Vector3(0.22f, 0.018f, 0.22f), Vector3.zero, _ironMat);

                var lampLightGo = new GameObject("LampLight");
                lampLightGo.transform.SetParent(lamp.transform, false);
                lampLightGo.transform.localPosition = new Vector3(0f, -1.12f, 0f);
                Light lampLight = lampLightGo.AddComponent<Light>();
                lampLight.type = LightType.Point;
                lampLight.color = new Color(1.0f, 0.87f, 0.68f, 1f);
                lampLight.intensity = i == 0 ? 7.5f : 6.5f;
                lampLight.range = 10.5f;
                lampLight.shadows = LightShadows.None;
            }
        }

        private static void ApplyRuntimeLightingLift()
        {
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.48f, 0.42f, 0.35f, 1f);
            RenderSettings.ambientEquatorColor = new Color(0.36f, 0.31f, 0.26f, 1f);
            RenderSettings.ambientGroundColor = new Color(0.22f, 0.18f, 0.15f, 1f);
            RenderSettings.ambientIntensity = 1.0f;

            RetuneSceneLight("Workshop_MainFillLight", 1.35f, new Color(1.0f, 0.90f, 0.78f, 1f), -1f, disableShadows: true);
            RetuneSceneLight("Anvil_HeroSpotLight", 13.5f, new Color(1.0f, 0.89f, 0.72f, 1f), 10.5f);
            RetuneSceneLight("Anvil_RimSpotLight", 14.0f, new Color(1.0f, 0.86f, 0.66f, 1f), 12.5f);
            RetuneSceneLight("SwordRack_WarmKeyLight", 7.5f, new Color(1.0f, 0.88f, 0.70f, 1f), 8.5f);
            RetuneSceneLight("RelicShelf_WarmKeyLight", 8.0f, new Color(1.0f, 0.88f, 0.70f, 1f), 8.5f);
            RetuneSceneLight("Vending_WarmShowcaseLight", 9.5f, new Color(1.0f, 0.92f, 0.75f, 1f), 8.0f);
            RetuneSceneLight("Dragon_CounterFillLight", 7.5f, new Color(1.0f, 0.86f, 0.68f, 1f), 8.0f);
            RetuneSceneLight("NorthWall_ForgeGlow", 7.0f, new Color(1.0f, 0.80f, 0.56f, 1f), 10.5f);
        }

        private static void RetuneSceneLight(string name, float intensity, Color color, float range, bool disableShadows = false)
        {
            GameObject go = GameObject.Find(name);
            if (go == null) return;
            Light l = go.GetComponent<Light>();
            if (l == null) return;
            l.intensity = intensity;
            l.color = color;
            if (range > 0f && l.type != LightType.Directional) l.range = range;
            if (disableShadows)
            {
                l.shadows = LightShadows.None;
                l.shadowStrength = 0f;
            }
        }

        private void BuildCornerPilasters()
        {
            Vector3[] corners =
            {
                new Vector3(-4.02f, 2.0f,  4.02f),
                new Vector3( 4.02f, 2.0f,  4.02f),
                new Vector3(-4.02f, 2.0f, -4.02f),
                new Vector3( 4.02f, 2.0f, -4.02f),
            };
            for (int i = 0; i < corners.Length; i++)
            {
                AddPrim(PrimitiveType.Cube, _root.transform, "CornerPilaster_" + i, corners[i], new Vector3(0.34f, 4.0f, 0.34f), Vector3.zero, _stoneTrimMat);
                AddPrim(PrimitiveType.Cube, _root.transform, "CornerPlinth_" + i, new Vector3(corners[i].x, 0.18f, corners[i].z), new Vector3(0.44f, 0.36f, 0.44f), Vector3.zero, _stoneTrimMat);
                AddPrim(PrimitiveType.Cube, _root.transform, "CornerCap_" + i, new Vector3(corners[i].x, 3.84f, corners[i].z), new Vector3(0.42f, 0.24f, 0.42f), Vector3.zero, _stoneTrimMat);
            }
        }

        private void BuildWallBaseboards()
        {
            // Run along inner face of all 4 walls (x/z = ±4.06), leaving arched door gap on North wall (x in [1.0, 2.55])
            AddPrim(PrimitiveType.Cube, _root.transform, "Baseboard_North_L", new Vector3(-1.52f, 0.08f, 4.06f), new Vector3(4.95f, 0.16f, 0.06f), Vector3.zero, _darkTimberMat);
            AddPrim(PrimitiveType.Cube, _root.transform, "Baseboard_North_R", new Vector3( 3.30f, 0.08f, 4.06f), new Vector3(1.50f, 0.16f, 0.06f), Vector3.zero, _darkTimberMat);
            AddPrim(PrimitiveType.Cube, _root.transform, "Baseboard_South",   new Vector3( 0.00f, 0.08f,-4.06f), new Vector3(8.10f, 0.16f, 0.06f), Vector3.zero, _darkTimberMat);
            AddPrim(PrimitiveType.Cube, _root.transform, "Baseboard_East",    new Vector3( 4.06f, 0.08f, 0.00f), new Vector3(0.06f, 0.16f, 8.10f), Vector3.zero, _darkTimberMat);
            AddPrim(PrimitiveType.Cube, _root.transform, "Baseboard_West",    new Vector3(-4.06f, 0.08f, 0.00f), new Vector3(0.06f, 0.16f, 8.10f), Vector3.zero, _darkTimberMat);
        }

        private void BuildBeamCorbelBrackets()
        {
            float[] beamZs = { -2.15f, 0f, 2.15f };
            for (int i = 0; i < beamZs.Length; i++)
            {
                float z = beamZs[i];
                // West wall bracket
                AddPrim(PrimitiveType.Cube, _root.transform, $"Corbel_W_{i}", new Vector3(-3.84f, 3.55f, z), new Vector3(0.46f, 0.14f, 0.22f), new Vector3(0f, 0f, 38f), _darkTimberMat);
                AddPrim(PrimitiveType.Cube, _root.transform, $"CorbelPost_W_{i}", new Vector3(-4.00f, 3.45f, z), new Vector3(0.14f, 0.62f, 0.22f), Vector3.zero, _darkTimberMat);
                // East wall bracket
                AddPrim(PrimitiveType.Cube, _root.transform, $"Corbel_E_{i}", new Vector3( 3.84f, 3.55f, z), new Vector3(0.46f, 0.14f, 0.22f), new Vector3(0f, 0f, -38f), _darkTimberMat);
                AddPrim(PrimitiveType.Cube, _root.transform, $"CorbelPost_E_{i}", new Vector3( 4.00f, 3.45f, z), new Vector3(0.14f, 0.62f, 0.22f), Vector3.zero, _darkTimberMat);
            }
        }

        private void BuildQuenchBarrel()
        {
            var barrel = new GameObject("QuenchBarrel_v29");
            barrel.transform.SetParent(_root.transform, false);
            barrel.transform.position = new Vector3(0.55f, 0.0f, 2.88f);

            // Tapered wooden stave barrel built from 3 stacked smooth sections + recessed dark water surface
            AddPrim(PrimitiveType.Cylinder, barrel.transform, "Lower", new Vector3(0f, 0.16f, 0f), new Vector3(0.56f, 0.16f, 0.56f), Vector3.zero, _darkTimberMat);
            AddPrim(PrimitiveType.Cylinder, barrel.transform, "Belly", new Vector3(0f, 0.42f, 0f), new Vector3(0.64f, 0.16f, 0.64f), Vector3.zero, _darkTimberMat);
            AddPrim(PrimitiveType.Cylinder, barrel.transform, "Upper", new Vector3(0f, 0.64f, 0f), new Vector3(0.60f, 0.10f, 0.60f), Vector3.zero, _darkTimberMat);
            // 2 matte iron barrel hoops
            AddPrim(PrimitiveType.Cylinder, barrel.transform, "HoopBot", new Vector3(0f, 0.18f, 0f), new Vector3(0.59f, 0.025f, 0.59f), Vector3.zero, _ironMat);
            AddPrim(PrimitiveType.Cylinder, barrel.transform, "HoopTop", new Vector3(0f, 0.62f, 0f), new Vector3(0.62f, 0.025f, 0.62f), Vector3.zero, _ironMat);
            // Top rim ring + recessed dark blue-black reflective water
            AddPrim(PrimitiveType.Cylinder, barrel.transform, "Rim", new Vector3(0f, 0.72f, 0f), new Vector3(0.61f, 0.018f, 0.61f), Vector3.zero, _darkTimberMat);
            AddPrim(PrimitiveType.Cylinder, barrel.transform, "Water", new Vector3(0f, 0.735f, 0f), new Vector3(0.53f, 0.006f, 0.53f), Vector3.zero, _waterMat);
        }

        private void BuildIngotStack()
        {
            var stack = new GameObject("IngotStack_v29");
            stack.transform.SetParent(_root.transform, false);
            stack.transform.position = new Vector3(2.68f, 0.0f, 2.95f);

            // Small timber skid
            AddPrim(PrimitiveType.Cube, stack.transform, "SkidL", new Vector3(-0.16f, 0.03f, 0f), new Vector3(0.08f, 0.06f, 0.36f), Vector3.zero, _darkTimberMat);
            AddPrim(PrimitiveType.Cube, stack.transform, "SkidR", new Vector3( 0.16f, 0.03f, 0f), new Vector3(0.08f, 0.06f, 0.36f), Vector3.zero, _darkTimberMat);
            AddPrim(PrimitiveType.Cube, stack.transform, "Deck",  new Vector3( 0.00f, 0.07f, 0f), new Vector3(0.52f, 0.025f, 0.38f), Vector3.zero, _darkTimberMat);

            // 4 stacked dark steel ingots
            AddPrim(PrimitiveType.Cube, stack.transform, "Ingot_0", new Vector3(-0.11f, 0.12f, -0.04f), new Vector3(0.18f, 0.075f, 0.30f), new Vector3(0f, 4f, 0f), _steelIngotMat);
            AddPrim(PrimitiveType.Cube, stack.transform, "Ingot_1", new Vector3( 0.11f, 0.12f,  0.03f), new Vector3(0.18f, 0.075f, 0.30f), new Vector3(0f,-3f, 0f), _steelIngotMat);
            AddPrim(PrimitiveType.Cube, stack.transform, "Ingot_2", new Vector3(-0.04f, 0.195f, 0.00f), new Vector3(0.18f, 0.075f, 0.30f), new Vector3(0f, 88f, 0f), _steelIngotMat);
            AddPrim(PrimitiveType.Cube, stack.transform, "Ingot_3", new Vector3( 0.02f, 0.27f, -0.02f), new Vector3(0.17f, 0.07f, 0.28f), new Vector3(0f, 12f, 0f), _steelIngotMat);
        }

        private void BuildUpgradedNwChain()
        {
            Transform firstLink = FindTransformByName("NW_ChainLink_0");
            if (firstLink == null) return;

            Vector3 topPos = firstLink.position;
            // Hide legacy bare cylinders NW_ChainLink_0..5
            for (int i = 0; i < 6; i++)
            {
                Transform t = FindTransformByName("NW_ChainLink_" + i);
                if (t != null) t.gameObject.SetActive(false);
            }

            var chain = new GameObject("NW_ForgedChain_v29");
            chain.transform.SetParent(_root.transform, false);
            chain.transform.position = topPos + new Vector3(0f, 0.10f, 0f);

            // Ceiling eye-bolt plate
            AddPrim(PrimitiveType.Cylinder, chain.transform, "EyePlate", Vector3.zero, new Vector3(0.14f, 0.025f, 0.14f), Vector3.zero, _ironMat);

            // 10 alternating 90°-rotated elongated iron links
            const int linkCount = 10;
            const float stepY = 0.135f;
            for (int i = 0; i < linkCount; i++)
            {
                var linkGo = new GameObject("Link_" + i);
                linkGo.transform.SetParent(chain.transform, false);
                linkGo.transform.localPosition = new Vector3(0f, -0.09f - i * stepY, 0f);
                linkGo.transform.localEulerAngles = new Vector3(0f, (i % 2 == 0) ? 0f : 90f, 0f);

                AddPrim(PrimitiveType.Cube, linkGo.transform, "SideL", new Vector3(-0.042f, 0f, 0f), new Vector3(0.022f, 0.13f, 0.022f), Vector3.zero, _ironMat);
                AddPrim(PrimitiveType.Cube, linkGo.transform, "SideR", new Vector3( 0.042f, 0f, 0f), new Vector3(0.022f, 0.13f, 0.022f), Vector3.zero, _ironMat);
                AddPrim(PrimitiveType.Cube, linkGo.transform, "Top",   new Vector3( 0f,  0.068f, 0f), new Vector3(0.105f, 0.022f, 0.022f), Vector3.zero, _ironMat);
                AddPrim(PrimitiveType.Cube, linkGo.transform, "Bot",   new Vector3( 0f, -0.068f, 0f), new Vector3(0.105f, 0.022f, 0.022f), Vector3.zero, _ironMat);
            }

            // Curved iron forge hook at bottom
            float hookY = -0.09f - linkCount * stepY - 0.04f;
            AddPrim(PrimitiveType.Cylinder, chain.transform, "HookStem", new Vector3(0f, hookY, 0f), new Vector3(0.028f, 0.08f, 0.028f), Vector3.zero, _ironMat);
            AddPrim(PrimitiveType.Cube, chain.transform, "HookBend", new Vector3(0.045f, hookY - 0.085f, 0f), new Vector3(0.09f, 0.026f, 0.026f), new Vector3(0f, 0f, -22f), _ironMat);
            AddPrim(PrimitiveType.Cube, chain.transform, "HookTip", new Vector3(0.095f, hookY - 0.035f, 0f), new Vector3(0.024f, 0.11f, 0.024f), new Vector3(0f, 0f, -12f), _ironMat);
        }

        private void BuildDragonStrikeBackingBlocks()
        {
            for (int i = 0; i < 3; i++)
            {
                Transform claw = FindTransformByName("DragonClaw_" + i);
                if (claw == null) continue;
                Vector3 pos = claw.position + claw.forward * 0.025f;
                var block = AddPrim(PrimitiveType.Cube, _root.transform, "DragonStrikeBlock_" + i, pos, new Vector3(0.24f, 0.28f, 0.045f), claw.eulerAngles, _stoneTrimMat);
                // Nudge slightly behind claw toward south wall (-Z)
                block.transform.position = new Vector3(claw.position.x, claw.position.y, claw.position.z - 0.032f);
            }
        }

        private void BuildCounterCornerMoldings()
        {
            Transform dragonBars = FindTransformByName("DragonBars");
            if (dragonBars == null) return;
            Vector3 c = dragonBars.position;
            // Subtle dark timber corner moldings flanking the tribute counter front
            AddPrim(PrimitiveType.Cube, _root.transform, "CounterMold_L", new Vector3(c.x - 1.38f, 0.45f, c.z + 1.05f), new Vector3(0.10f, 0.90f, 0.10f), Vector3.zero, _darkTimberMat);
            AddPrim(PrimitiveType.Cube, _root.transform, "CounterMold_R", new Vector3(c.x + 1.38f, 0.45f, c.z + 1.05f), new Vector3(0.10f, 0.90f, 0.10f), Vector3.zero, _darkTimberMat);
            AddPrim(PrimitiveType.Cube, _root.transform, "CounterLip_Front", new Vector3(c.x, 0.89f, c.z + 1.08f), new Vector3(2.86f, 0.055f, 0.08f), Vector3.zero, _darkTimberMat);
        }

        private static Transform FindTransformByName(string name)
        {
            GameObject active = GameObject.Find(name);
            if (active != null) return active.transform;
            return null;
        }
    }
}
