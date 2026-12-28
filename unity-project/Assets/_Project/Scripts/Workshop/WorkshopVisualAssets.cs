using System;
using ForgeTax.Multiplayer;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace ForgeTax.Workshop
{
    // References are attached to the native build's scene copy only. Nothing here lives in Resources.
    [Serializable]
    public sealed class WorkshopVisualAssets
    {
        public UniversalRenderPipelineAsset highPipeline;
        public GameObject anvil;
        public GameObject hammer;
        public GameObject chain;
        public GameObject lantern;
        public GameObject barrel;
        public GameObject[] smithParts;
        public Texture2D[] normals;

        internal static GameObject InstantiateModel(GameObject prefab, Transform parent)
        {
            var model = UnityEngine.Object.Instantiate(prefab, parent, false);
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            {
                r.sharedMaterial = SwordModelLibrary.GetMaterialForPart(r);
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
            return model;
        }

#if UNITY_EDITOR
        public const string HighPipelinePath = "Assets/_Project/Settings/ForgeTax_URP_AppHigh.asset";

        public static WorkshopVisualAssets LoadForApp()
        {
            T Required<T>(string path) where T : UnityEngine.Object
            {
                var asset = UnityEditor.AssetDatabase.LoadAssetAtPath<T>(path);
                if (asset == null) throw new InvalidOperationException("Missing workshop asset: " + path);
                return asset;
            }

            const string models = "Assets/_Project/Models/";
            var parts = new System.Collections.Generic.List<GameObject>();
            foreach (var smith in BlacksmithModelLibrary.Archetypes)
            {
                foreach (string part in BlacksmithModelLibrary.PartNames)
                    parts.Add(Required<GameObject>($"{models}Characters/{smith.Id}/{part}.obj"));
            }
            return new WorkshopVisualAssets
            {
                highPipeline = Required<UniversalRenderPipelineAsset>(HighPipelinePath),
                anvil = Required<GameObject>(models + "ArtisanAnvil.obj"),
                hammer = Required<GameObject>(models + "ArtisanHammer.obj"),
                chain = Required<GameObject>(models + "ArtisanChain.obj"),
                lantern = Required<GameObject>(models + "ArtisanLantern.obj"),
                barrel = Required<GameObject>(models + "ArtisanBarrel.obj"),
                smithParts = parts.ToArray(),
                normals = Array.ConvertAll(new[] { "metal", "wood", "brick", "slate" },
                    key => Required<Texture2D>($"Assets/_Project/Textures/RelicTex/{key}_normal.jpg"))
            };
        }
#endif
    }
}
