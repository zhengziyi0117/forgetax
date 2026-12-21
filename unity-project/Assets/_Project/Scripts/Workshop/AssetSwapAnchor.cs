using UnityEngine;

namespace ForgeTax.Workshop
{
    /// <summary>
    /// Attach to every workshop station root (Anvil, Hammer, Sword, Furnace, VendingMachine,
    /// DragonBars, TributeBell, GhostMerchant, WorkshopRoom).
    /// Drop any Unity Asset Store / Sketchfab .fbx/.glb prefab into Custom Model Prefab
    /// and the graybox placeholder is automatically hidden at runtime (and in Editor preview).
    /// </summary>
    [ExecuteAlways]
    public sealed class AssetSwapAnchor : MonoBehaviour
    {
        [Header("Drop Real 3D Model Prefab Here (FBX / GLB / Prefab)")]
        public GameObject customModelPrefab;

        [Header("Auto-hidden Graybox Root")]
        public GameObject placeholderRoot;

        [Header("Custom Model Transform Offset")]
        public Vector3 modelLocalPosition = Vector3.zero;
        public Vector3 modelLocalEulerAngles = Vector3.zero;
        public Vector3 modelLocalScale = Vector3.one;

        private GameObject _spawnedInstance;
        private GameObject _lastPrefab;

        private void OnEnable()
        {
            SyncVisual();
        }

        private void OnValidate()
        {
            SyncVisual();
        }

        public void SyncVisual()
        {
            if (customModelPrefab == _lastPrefab && (_spawnedInstance != null || customModelPrefab == null))
            {
                if (placeholderRoot != null)
                {
                    placeholderRoot.SetActive(customModelPrefab == null);
                }
                if (_spawnedInstance != null)
                {
                    _spawnedInstance.transform.localPosition = modelLocalPosition;
                    _spawnedInstance.transform.localEulerAngles = modelLocalEulerAngles;
                    _spawnedInstance.transform.localScale = modelLocalScale;
                }
                return;
            }

            if (_spawnedInstance != null)
            {
                if (Application.isPlaying) Destroy(_spawnedInstance);
                else DestroyImmediate(_spawnedInstance);
                _spawnedInstance = null;
            }

            _lastPrefab = customModelPrefab;

            if (placeholderRoot != null)
            {
                placeholderRoot.SetActive(customModelPrefab == null);
            }

            if (customModelPrefab != null)
            {
                _spawnedInstance = Instantiate(customModelPrefab, transform);
                _spawnedInstance.name = customModelPrefab.name + "_CustomModel";
                _spawnedInstance.transform.localPosition = modelLocalPosition;
                _spawnedInstance.transform.localEulerAngles = modelLocalEulerAngles;
                _spawnedInstance.transform.localScale = modelLocalScale;
            }
        }
    }
}
