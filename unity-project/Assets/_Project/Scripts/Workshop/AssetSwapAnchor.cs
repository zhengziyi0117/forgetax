using UnityEngine;

namespace ForgeTax.Workshop
{
    /// <summary>
    /// Attach to every workshop station root (Anvil, Hammer, Sword, Furnace, VendingMachine,
    /// DragonBars, TributeBell, GhostMerchant, WorkshopRoom).
    /// Supports both a pre-bound scene model (boundSceneModel, never duplicated at runtime)
    /// and an optional drag-and-drop customModelPrefab override.
    /// </summary>
    [ExecuteAlways]
    public sealed class AssetSwapAnchor : MonoBehaviour
    {
        [Header("Drop Real 3D Model Prefab Here (Optional Override)")]
        public GameObject customModelPrefab;

        [Header("Pre-bound Scene Model (Prevents Duplicate Spawn)")]
        public GameObject boundSceneModel;

        [Header("Auto-hidden Graybox Root")]
        public GameObject placeholderRoot;

        [Header("Custom Model Transform Offset")]
        public Vector3 modelLocalPosition = Vector3.zero;
        public Vector3 modelLocalEulerAngles = Vector3.zero;
        public Vector3 modelLocalScale = Vector3.one;

        [SerializeField, HideInInspector] private GameObject _spawnedInstance;
        [SerializeField, HideInInspector] private GameObject _lastPrefab;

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
            // When no override prefab is set, show boundSceneModel (if present) or placeholderRoot,
            // and destroy any stale override instance.
            if (customModelPrefab == null)
            {
                if (_spawnedInstance != null)
                {
                    if (Application.isPlaying) Destroy(_spawnedInstance);
                    else DestroyImmediate(_spawnedInstance);
                    _spawnedInstance = null;
                }
                _lastPrefab = null;

                bool hasBound = boundSceneModel != null;
                if (boundSceneModel != null) boundSceneModel.SetActive(true);
                if (placeholderRoot != null) placeholderRoot.SetActive(!hasBound);
                return;
            }

            // Override prefab path: hide both placeholder and pre-bound model
            if (placeholderRoot != null) placeholderRoot.SetActive(false);
            if (boundSceneModel != null) boundSceneModel.SetActive(false);

            if (customModelPrefab == _lastPrefab && _spawnedInstance != null)
            {
                _spawnedInstance.transform.localPosition = modelLocalPosition;
                _spawnedInstance.transform.localEulerAngles = modelLocalEulerAngles;
                _spawnedInstance.transform.localScale = modelLocalScale;
                return;
            }

            if (_spawnedInstance != null)
            {
                if (Application.isPlaying) Destroy(_spawnedInstance);
                else DestroyImmediate(_spawnedInstance);
                _spawnedInstance = null;
            }

            _lastPrefab = customModelPrefab;
            _spawnedInstance = Instantiate(customModelPrefab, transform);
            _spawnedInstance.name = customModelPrefab.name + "_CustomModel";
            _spawnedInstance.transform.localPosition = modelLocalPosition;
            _spawnedInstance.transform.localEulerAngles = modelLocalEulerAngles;
            _spawnedInstance.transform.localScale = modelLocalScale;
        }
    }
}
