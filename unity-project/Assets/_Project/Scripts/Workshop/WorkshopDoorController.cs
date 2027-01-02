using UnityEngine;
using UnityEngine.UI;
using ForgeTax.UI;

namespace ForgeTax.Workshop
{
    /// <summary>
    /// Turns NorthWall_ArchedDoor into a real 3D physical doorway &amp; swinging wooden door:
    /// - Splits solid Wall_North_Anvil into Left/Right/Lintel stone panels around the archway when the street is active.
    /// - Hides Door_Recess so the open archway is a real see-through 3D portal onto Blacksmith Street.
    /// - Mounts Door_WoodLower/ArchCap/RingPull onto a left-jamb DoorHingePivot that swings smoothly 0 <-> -106 deg.
    /// - Displays a street-facing 3D hanging wooden signboard showing owner nickname, day, and golden bell-ready status.
    /// </summary>
    public sealed class WorkshopDoorController : MonoBehaviour
    {
        private const float OpenAngleDeg = -106f;

        public string OwnerPlayerId { get; private set; } = "";
        public string OwnerName { get; private set; } = "铁匠";
        public bool IsOpen { get; private set; }
        public bool IsPortalActive => _portalCut;
        public bool IsTraversable => _portalCut && IsOpen;
        public WorkshopInteractable DoorInteractable { get; private set; }

        private Transform _roomPlaceholder;
        private Transform _doorRoot;
        private GameObject _solidNorthWall;
        private GameObject _cutoutRoot;
        private GameObject _doorRecess;
        private Transform _hingePivot;
        private GameObject _signboardRoot;
        private Text _signTitleText;
        private Text _signMetaText;
        private Image _signBorderImg;
        private float _currentAngle;
        private bool _portalCut;
        private bool _hingeMounted;

        public void Initialize(Transform roomPlaceholder, Transform northWallArchedDoor, string ownerPlayerId, string ownerName)
        {
            _roomPlaceholder = roomPlaceholder;
            _doorRoot = northWallArchedDoor;
            OwnerPlayerId = ownerPlayerId ?? "";
            OwnerName = string.IsNullOrEmpty(ownerName) ? "铁匠" : ownerName;

            if (_roomPlaceholder != null && _solidNorthWall == null)
            {
                Transform w = _roomPlaceholder.Find("Wall_North_Anvil");
                if (w != null) _solidNorthWall = w.gameObject;
            }
            if (_doorRoot != null && _doorRecess == null)
            {
                Transform r = _doorRoot.Find("Door_Recess");
                if (r != null) _doorRecess = r.gameObject;
            }

            MountHingeAndInteractable();
        }

        public void SetOwnerInfo(string ownerPlayerId, string ownerName, int day, bool bellReady)
        {
            OwnerPlayerId = ownerPlayerId ?? OwnerPlayerId;
            if (!string.IsNullOrEmpty(ownerName)) OwnerName = ownerName;
            if (DoorInteractable != null)
            {
                DoorInteractable.ownerPlayerId = OwnerPlayerId;
                DoorInteractable.displayName = $"{OwnerName}的工坊大门";
            }
            UpdateSignboard(day, bellReady);
        }

        public void SetPortalActive(bool active)
        {
            if (_portalCut == active) return;
            _portalCut = active;

            if (active)
            {
                BuildNorthWallCutout();
                if (_solidNorthWall != null) _solidNorthWall.SetActive(false);
                if (_doorRecess != null) _doorRecess.SetActive(false);
                EnsureSignboardBuilt();
                if (_signboardRoot != null) _signboardRoot.SetActive(true);
            }
            else
            {
                IsOpen = false;
                _currentAngle = 0f;
                if (_hingePivot != null) _hingePivot.localRotation = Quaternion.identity;
                if (_solidNorthWall != null) _solidNorthWall.SetActive(true);
                if (_doorRecess != null) _doorRecess.SetActive(true);
                if (_cutoutRoot != null) _cutoutRoot.SetActive(false);
                if (_signboardRoot != null) _signboardRoot.SetActive(false);
            }
            RefreshDoorHint();
        }

        public void SetOpen(bool open, bool immediate = false)
        {
            if (!_portalCut) open = false;
            IsOpen = open;
            if (immediate)
            {
                _currentAngle = IsOpen ? OpenAngleDeg : 0f;
                if (_hingePivot != null) _hingePivot.localRotation = Quaternion.Euler(0f, _currentAngle, 0f);
            }
            RefreshDoorHint();
        }

        private void Update()
        {
            if (_hingePivot == null) return;
            float target = (_portalCut && IsOpen) ? OpenAngleDeg : 0f;
            if (Mathf.Abs(Mathf.DeltaAngle(_currentAngle, target)) > 0.08f)
            {
                float t = 1f - Mathf.Exp(-9.5f * Time.deltaTime);
                _currentAngle = Mathf.LerpAngle(_currentAngle, target, t);
                _hingePivot.localRotation = Quaternion.Euler(0f, _currentAngle, 0f);
            }
        }

        private void MountHingeAndInteractable()
        {
            if (_hingeMounted || _doorRoot == null) return;
            _hingeMounted = true;

            // Remove any pre-existing WorkshopInteractable directly on _doorRoot so only the moving leaf carries it
            WorkshopInteractable oldRootWi = _doorRoot.GetComponent<WorkshopInteractable>();
            if (oldRootWi != null) Destroy(oldRootWi);
            BoxCollider oldRootBox = _doorRoot.GetComponent<BoxCollider>();
            if (oldRootBox != null) Destroy(oldRootBox);

            Transform existingHinge = _doorRoot.Find("DoorHingePivot");
            if (existingHinge != null)
            {
                _hingePivot = existingHinge;
            }
            else
            {
                GameObject hingeGo = new GameObject("DoorHingePivot");
                hingeGo.transform.SetParent(_doorRoot, false);
                hingeGo.transform.localPosition = new Vector3(-0.59f, 0f, 0f);
                hingeGo.transform.localRotation = Quaternion.identity;
                _hingePivot = hingeGo.transform;

                string[] leafNames = { "Door_WoodLower", "Door_WoodArchCap", "Door_RingBase", "Door_RingPull" };
                for (int i = 0; i < leafNames.Length; i++)
                {
                    Transform part = _doorRoot.Find(leafNames[i]);
                    if (part != null) part.SetParent(_hingePivot, true);
                }

                // Add matching exterior iron/brass ring pull on the street side (+Z)
                Transform innerBase = _hingePivot.Find("Door_RingBase");
                Transform innerPull = _hingePivot.Find("Door_RingPull");
                if (innerBase != null)
                {
                    GameObject extBase = Instantiate(innerBase.gameObject, _hingePivot);
                    extBase.name = "Door_RingBase_Exterior";
                    Vector3 lp = innerBase.localPosition;
                    extBase.transform.localPosition = new Vector3(lp.x, lp.y, -lp.z);
                }
                if (innerPull != null)
                {
                    GameObject extPull = Instantiate(innerPull.gameObject, _hingePivot);
                    extPull.name = "Door_RingPull_Exterior";
                    Vector3 lp = innerPull.localPosition;
                    extPull.transform.localPosition = new Vector3(lp.x, lp.y, -lp.z);
                }
            }

            // Attach clean interactable + collider onto the door leaf (spans localX [0..1.18], Y [0..2.45])
            GameObject leafHitGo = _hingePivot.Find("DoorLeafInteractable")?.gameObject;
            if (leafHitGo == null)
            {
                leafHitGo = new GameObject("DoorLeafInteractable");
                leafHitGo.transform.SetParent(_hingePivot, false);
                leafHitGo.transform.localPosition = new Vector3(0.59f, 1.22f, 0f);
                BoxCollider box = leafHitGo.AddComponent<BoxCollider>();
                box.size = new Vector3(1.22f, 2.46f, 0.34f);
            }

            DoorInteractable = leafHitGo.GetComponent<WorkshopInteractable>();
            if (DoorInteractable == null) DoorInteractable = leafHitGo.AddComponent<WorkshopInteractable>();
            DoorInteractable.kind = InteractableKind.WorkshopDoor;
            DoorInteractable.ownerPlayerId = OwnerPlayerId;
            DoorInteractable.doorController = this;
            DoorInteractable.displayName = $"{OwnerName}的工坊大门";
            RefreshDoorHint();
        }

        private void RefreshDoorHint()
        {
            if (DoorInteractable == null) return;
            DoorInteractable.actionHint = !_portalCut
                ? "多人铁匠街"
                : (IsOpen ? "关上大门" : "推开大门");
        }

        private void BuildNorthWallCutout()
        {
            if (_roomPlaceholder == null || _solidNorthWall == null) return;
            if (_cutoutRoot != null)
            {
                _cutoutRoot.SetActive(true);
                return;
            }

            Renderer wallRend = _solidNorthWall.GetComponent<Renderer>();
            Material wallMat = wallRend != null ? wallRend.sharedMaterial : null;

            _cutoutRoot = new GameObject("Wall_North_PortalCutout");
            _cutoutRoot.transform.SetParent(_roomPlaceholder, false);
            _cutoutRoot.transform.localPosition = Vector3.zero;
            _cutoutRoot.transform.localRotation = Quaternion.identity;

            // Wall_North_Anvil spans X [-4.70..+4.70], Y [-0.10..+4.10], Z = +4.20 (thickness 0.24)
            // Doorway clear opening at X [+1.18..+2.38], Y [0..+2.42]
            CreateWallSegment("NorthWall_Left", new Vector3(-1.76f, 2.0f, 4.2f), new Vector3(5.88f, 4.2f, 0.24f), wallMat);
            CreateWallSegment("NorthWall_Right", new Vector3(3.54f, 2.0f, 4.2f), new Vector3(2.32f, 4.2f, 0.24f), wallMat);
            CreateWallSegment("NorthWall_Lintel", new Vector3(1.78f, 3.26f, 4.2f), new Vector3(1.20f, 1.68f, 0.24f), wallMat);
            // Exterior stone threshold lip bridging wall thickness seamlessly onto the street
            CreateWallSegment("NorthWall_Threshold", new Vector3(1.78f, 0.01f, 4.20f), new Vector3(1.36f, 0.04f, 0.42f), wallMat);
        }

        private void CreateWallSegment(string segName, Vector3 localPos, Vector3 localScale, Material mat)
        {
            GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.name = segName;
            cube.transform.SetParent(_cutoutRoot.transform, false);
            cube.transform.localPosition = localPos;
            cube.transform.localScale = localScale;
            Renderer r = cube.GetComponent<Renderer>();
            if (r != null && mat != null) r.sharedMaterial = mat;
        }

        private void EnsureSignboardBuilt()
        {
            if (_signboardRoot != null || _doorRoot == null) return;

            _signboardRoot = new GameObject("DoorStreetSignboard", typeof(RectTransform), typeof(Canvas));
            _signboardRoot.transform.SetParent(_doorRoot, false);
            // Positioned right above the stone archway facing +Z out into the Blacksmith Street
            _signboardRoot.transform.localPosition = new Vector3(0f, 3.02f, 0.34f);
            _signboardRoot.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            _signboardRoot.transform.localScale = Vector3.one * 0.0024f;

            Canvas c = _signboardRoot.GetComponent<Canvas>();
            c.renderMode = RenderMode.WorldSpace;
            RectTransform rt = _signboardRoot.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(620f, 154f);

            // Outer brass border
            GameObject borderGo = new GameObject("Border", typeof(RectTransform), typeof(Image));
            borderGo.transform.SetParent(_signboardRoot.transform, false);
            RectTransform brt = borderGo.GetComponent<RectTransform>();
            brt.anchorMin = Vector2.zero; brt.anchorMax = Vector2.one;
            brt.offsetMin = Vector2.zero; brt.offsetMax = Vector2.zero;
            _signBorderImg = borderGo.GetComponent<Image>();
            _signBorderImg.color = new Color(0.77f, 0.60f, 0.29f, 1f);
            _signBorderImg.raycastTarget = false;

            // Dark-wood inner plaque
            GameObject innerGo = new GameObject("Plaque", typeof(RectTransform), typeof(Image));
            innerGo.transform.SetParent(borderGo.transform, false);
            RectTransform irt = innerGo.GetComponent<RectTransform>();
            irt.anchorMin = Vector2.zero; irt.anchorMax = Vector2.one;
            irt.offsetMin = new Vector2(8f, 8f); irt.offsetMax = new Vector2(-8f, -8f);
            Image innerImg = innerGo.GetComponent<Image>();
            innerImg.color = new Color(0.088f, 0.070f, 0.058f, 0.98f);
            innerImg.raycastTarget = false;

            Font font = ForgeFontProvider.GetFont();
            _signTitleText = CreateSignText(innerGo.transform, "Title", $"{OwnerName} 的铁匠铺", font, 44, new Color(0.96f, 0.91f, 0.84f, 1f), new Vector2(0f, 26f), new Vector2(580f, 58f));
            _signTitleText.fontStyle = FontStyle.Bold;
            _signMetaText = CreateSignText(innerGo.transform, "Meta", "第 1 天 · 锻造中", font, 30, new Color(0.82f, 0.74f, 0.62f, 1f), new Vector2(0f, -30f), new Vector2(580f, 44f));
        }

        private static Text CreateSignText(Transform parent, string name, string content, Font font, int fontSize, Color color, Vector2 pos, Vector2 size)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            Text t = go.GetComponent<Text>();
            t.font = font;
            t.fontSize = fontSize;
            t.alignment = TextAnchor.MiddleCenter;
            t.color = color;
            t.text = content;
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = 18;
            t.resizeTextMaxSize = fontSize;
            t.raycastTarget = false;
            return t;
        }

        private void UpdateSignboard(int day, bool bellReady)
        {
            if (_signboardRoot == null) return;
            if (_signTitleText != null) _signTitleText.text = $"{OwnerName} 的铁匠铺";
            if (_signMetaText != null)
            {
                int safeDay = Mathf.Max(1, day);
                _signMetaText.text = bellReady ? $"第 {safeDay} 天 · ★ 已敲钟就绪" : $"第 {safeDay} 天 · 锻造中";
                _signMetaText.color = bellReady
                    ? new Color(0.98f, 0.84f, 0.36f, 1f)
                    : new Color(0.82f, 0.74f, 0.62f, 1f);
            }
            if (_signBorderImg != null)
            {
                _signBorderImg.color = bellReady
                    ? new Color(0.98f, 0.82f, 0.32f, 1f)
                    : new Color(0.77f, 0.60f, 0.29f, 1f);
            }
        }
    }
}
