using System.Globalization;
using UnityEngine;
using UnityEngine.UI;
using ForgeTax.Core;
using ForgeTax.UI;

namespace ForgeTax.Workshop
{
    public sealed partial class SwordRackStation
    {
        // The widest model (Excalibur) is about 0.691 m wide at the existing 0.78 display scale.
        public const float WallSlotPitch = 0.74f;
        public const float WallFrameWidth = 0.06f;
        public const float WestWallX = -4.08f;
        public const float WallLeftZ = -3.82f;
        public const float WallSwordScale = 0.78f;
        public const float WallSwordBottom = 0.77f;
        public const float WallSwordBackZ = -0.11f;
        public const float WallLabelY = 0.59f;
        // 0.72 m left a 0.14 m strip of bare wall between the board's right frame (z=0.740) and the shelf's
        // south end (z=0.880). 0.58 m puts the shelf end flush against the board, as in ugc_03.
        public const float RelicShelfShift = 0.58f;
        public const string ValueLabelSeparator = "·";
        public static float WallTotalWidth => MaxRackSlots * WallSlotPitch + 2f * WallFrameWidth;
        public static float WallCenterZ => WallLeftZ + WallTotalWidth * 0.5f;

        private readonly Text[] _valueLabels = new Text[MaxRackSlots];
        private readonly Vector3[] _slotModelSizes = new Vector3[MaxRackSlots];

        public static float WallSlotX(int i) => (i - (MaxRackSlots - 1) * 0.5f) * WallSlotPitch;
        public Text GetValueLabel(int i) => i >= 0 && i < _valueLabels.Length ? _valueLabels[i] : null;

        public static string FormatValueLabel(Sword sword, ForgeEngine engine)
        {
            long value = engine.GetSwordValue(sword);
            string amount = value >= 1000000000L
                ? ((double)value).ToString("0.###E+00", CultureInfo.InvariantCulture)
                : value.ToString("N0", CultureInfo.InvariantCulture);
            // Original wall labels read "+30 · 106,054,907 G" (ugc_03). U+00B7 is present in ForgeChinese.otf.
            return "+" + sword.Level.ToString(CultureInfo.InvariantCulture) + " " + ValueLabelSeparator + " " + amount + " G";
        }

        private Transform SetWallPart(string name, Vector3 pos, Vector3 scale, Material wood)
        {
            Transform t = transform.Find(name);
            if (t == null)
            {
                GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.name = name;
                go.transform.SetParent(transform, false);
                t = go.transform;
            }
            t.gameObject.SetActive(true);
            t.localPosition = pos;
            t.localRotation = Quaternion.identity;
            t.localScale = scale;
            Renderer r = t.GetComponent<Renderer>();
            if (r != null && wood != null) r.sharedMaterial = wood;
            foreach (Collider c in t.GetComponents<Collider>()) c.enabled = false;
            return t;
        }

        public void EnsureWallLayout()
        {
            CaptureRestTransforms();
            ApplyWallColliders();
        }

        private void ApplyWallLayout()
        {
            transform.localPosition = new Vector3(WestWallX, 0f, WallCenterZ);
            transform.localRotation = Quaternion.Euler(0f, -90f, 0f);
            transform.localScale = Vector3.one;

            Material wood = null;
            Transform basePart = transform.Find("Rack_Base");
            Renderer baseRenderer = basePart != null ? basePart.GetComponent<Renderer>() : null;
            if (wood == null && baseRenderer != null) wood = baseRenderer.sharedMaterial;

            float total = WallTotalWidth;
            float inner = MaxRackSlots * WallSlotPitch;
            // Local +Z points into the west wall; local -Z faces the room.
            SetWallPart("Rack_Base", new Vector3(0f, 1.44f, -0.016f), new Vector3(total, 2.04f, 0.030f), wood);
            SetWallPart("Rack_PostL", new Vector3(-(inner + WallFrameWidth) * 0.5f, 1.44f, -0.055f), new Vector3(WallFrameWidth, 2.04f, 0.050f), wood);
            SetWallPart("Rack_PostR", new Vector3((inner + WallFrameWidth) * 0.5f, 1.44f, -0.055f), new Vector3(WallFrameWidth, 2.04f, 0.050f), wood);
            SetWallPart("Rack_BarTop", new Vector3(0f, 2.43f, -0.055f), new Vector3(total, 0.10f, 0.060f), wood);
            SetWallPart("Rack_BarMid", new Vector3(0f, WallLabelY, -0.060f), new Vector3(total, 0.20f, 0.060f), wood);

            for (int i = 0; i < MaxRackSlots; i++)
            {
                for (int j = 0; j < 3; j++)
                {
                    float w = WallSlotPitch / 3f;
                    float x = WallSlotX(i) + (j - 1) * w;
                    SetWallPart("Rack_WallPlank_" + i + "_" + j,
                        new Vector3(x, 1.535f, -0.038f),
                        new Vector3(w - 0.012f, 1.69f, 0.016f), wood);
                }
            }

            Transform chute = transform.Find("Station_SwordChute");
            if (chute != null)
            {
                chute.localPosition = new Vector3(0f, 2.94f, -0.080f);
                chute.localRotation = Quaternion.identity;
                foreach (Collider c in chute.GetComponentsInChildren<Collider>(true)) c.enabled = false;
            }
            Transform lightT = transform.Find("SwordRack_WarmKeyLight");
            if (lightT != null)
            {
                Vector3 roomLightPos = new Vector3(-2.45f, 2.15f, WallCenterZ);
                lightT.position = transform.parent != null ? transform.parent.TransformPoint(roomLightPos) : roomLightPos;
                Light light = lightT.GetComponent<Light>();
                if (light != null) light.range = Mathf.Max(light.range, 8.5f);
            }

            // Make room on the same wall while keeping the relic shelf to the north of the swords (local workshop only).
            if (transform.parent == null)
            {
                GameObject shelf = GameObject.Find("Station_StarterRelicTable");
                if (shelf != null)
                {
                    const float originalShelfZ = 1.35f;
                    float targetZ = originalShelfZ + RelicShelfShift;
                    if (Mathf.Abs(shelf.transform.position.z - originalShelfZ) < 0.01f)
                    {
                        Vector3 delta = new Vector3(0f, 0f, targetZ - shelf.transform.position.z);
                        shelf.transform.position += delta;
                        GameObject relicLight = GameObject.Find("RelicShelf_WarmKeyLight");
                        if (relicLight != null && !relicLight.transform.IsChildOf(shelf.transform))
                            relicLight.transform.position += delta;
                    }
                }
            }

            _slotRestPos = new Vector3[slotRoots != null ? slotRoots.Length : 0];
            _slotRestRot = new Quaternion[_slotRestPos.Length];
            _restCaptured = true;
            for (int i = 0; i < _slotRestPos.Length && i < MaxRackSlots; i++)
            {
                Transform slot = slotRoots[i];
                if (slot == null) continue;
                slot.localScale = Vector3.one;
                _slotRestPos[i] = new Vector3(WallSlotX(i), 1.50f, -0.30f);
                _slotRestRot[i] = Quaternion.identity;
                Transform model = _slotDynamicModels[i] != null
                    ? _slotDynamicModels[i].transform
                    : slot.Find("RackSword3D_" + i);
                if (model != null) AlignWallSword(i, model);
                slot.localPosition = _slotRestPos[i];
                slot.localRotation = _slotRestRot[i];
                EnsureValueLabel(i);
            }
            if (chuteHatchDoor != null) _hatchRestEuler = chuteHatchDoor.localEulerAngles;
            ApplyWallColliders();
        }

        private static Bounds TransformBounds(Bounds b, Matrix4x4 m)
        {
            Bounds result = new Bounds(m.MultiplyPoint3x4(b.center), Vector3.zero);
            for (int i = 0; i < 8; i++)
            {
                Vector3 p = b.center + Vector3.Scale(b.extents,
                    new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f));
                result.Encapsulate(m.MultiplyPoint3x4(p));
            }
            return result;
        }

        private void AlignWallSword(int i, Transform model)
        {
            Quaternion rotation = Quaternion.Euler(0f, 90f, -90f);
            Vector3 scale = Vector3.one * WallSwordScale;
            model.localRotation = rotation;
            model.localScale = scale;
            model.localPosition = Vector3.zero;

            bool has = false;
            Bounds bounds = default;
            Matrix4x4 pose = Matrix4x4.TRS(Vector3.zero, rotation, scale);
            foreach (MeshFilter mf in model.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                // Use the mesh itself relative to the model root; mesh.bounds works for non-readable imports.
                Bounds b = TransformBounds(mf.sharedMesh.bounds, pose * model.worldToLocalMatrix * mf.transform.localToWorldMatrix);
                if (!has) { bounds = b; has = true; }
                else bounds.Encapsulate(b);
            }
            if (!has) return;

            // Slot origin is the sword center, so delivery rotation pivots around that center.
            model.localPosition = -bounds.center;
            _slotModelSizes[i] = bounds.size;
            _slotRestPos[i] = new Vector3(
                WallSlotX(i),
                WallSwordBottom + bounds.size.y * 0.5f,
                WallSwordBackZ - bounds.size.z * 0.5f);
            _slotRestRot[i] = Quaternion.identity;
            if (!_deliveryPlaying)
            {
                slotRoots[i].localPosition = _slotRestPos[i];
                slotRoots[i].localRotation = _slotRestRot[i];
            }
            ApplySlotCollider(i);
        }

        private void ApplySlotCollider(int i)
        {
            if (slotRoots == null || i < 0 || i >= slotRoots.Length || slotRoots[i] == null) return;
            BoxCollider bc = slotRoots[i].GetComponent<BoxCollider>();
            if (bc == null) return;
            Vector3 size = _slotModelSizes[i];
            Vector3 rest = _slotRestPos != null && i < _slotRestPos.Length ? _slotRestPos[i] : slotRoots[i].localPosition;
            float bottom = Mathf.Min(0.49f, WallSwordBottom);
            float top = Mathf.Max(WallSwordBottom + size.y, WallSwordBottom + 0.90f);
            // Front and back planes are common to all slots; adjacent columns remain disjoint.
            bc.center = new Vector3(0f, (bottom + top) * 0.5f - rest.y, -0.375f - rest.z);
            bc.size = new Vector3(WallSlotPitch - 0.04f, top - bottom, 0.55f);
            bc.enabled = true;
            bc.isTrigger = false;
        }

        public void ApplyWallColliders()
        {
            BoxCollider rackCol = GetComponent<BoxCollider>();
            if (rackCol != null)
            {
                // Return-sword target lies on the wall panel, behind every sword collider.
                rackCol.center = new Vector3(0f, 1.44f, -0.045f);
                rackCol.size = new Vector3(WallTotalWidth, 2.04f, 0.090f);
                rackCol.enabled = true;
                rackCol.isTrigger = false;
            }
            if (slotRoots != null)
                for (int i = 0; i < slotRoots.Length; i++) ApplySlotCollider(i);
        }

        private void EnsureValueLabel(int i)
        {
            string name = "RackValueLabel_" + i;
            Transform existing = transform.Find(name);
            GameObject go;
            if (existing != null) go = existing.gameObject;
            else
            {
                go = new GameObject(name, typeof(RectTransform), typeof(Canvas));
                go.transform.SetParent(transform, false);
            }
            Canvas canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(700f, 140f);
            rt.localScale = Vector3.one * 0.001f;
            rt.localPosition = new Vector3(WallSlotX(i), WallLabelY, -0.094f);
            // The viewer faces the rack's local +Z, which is the readable direction of a UI canvas.
            rt.localRotation = Quaternion.identity;

            Transform textT = go.transform.Find("Text");
            GameObject textGo;
            if (textT != null) textGo = textT.gameObject;
            else
            {
                textGo = new GameObject("Text", typeof(RectTransform), typeof(Text));
                textGo.transform.SetParent(go.transform, false);
            }
            RectTransform tr = textGo.GetComponent<RectTransform>();
            tr.anchorMin = Vector2.zero;
            tr.anchorMax = Vector2.one;
            tr.offsetMin = Vector2.zero;
            tr.offsetMax = Vector2.zero;
            Text text = textGo.GetComponent<Text>();
            text.font = ForgeFontProvider.GetFont();
            text.fontSize = 64;
            text.fontStyle = FontStyle.Bold;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = new Color(0.96f, 0.93f, 0.84f, 1f);
            text.raycastTarget = false;
            text.supportRichText = false;
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = 20;
            text.resizeTextMaxSize = 64;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            _valueLabels[i] = text;
            go.SetActive(false);
        }

        private void SetValueLabel(int i, ForgeEngine engine, Sword sword)
        {
            if (i < 0 || i >= MaxRackSlots) return;
            if (_valueLabels[i] == null) EnsureValueLabel(i);
            Text text = _valueLabels[i];
            if (sword == null || engine == null)
            {
                text.transform.parent.gameObject.SetActive(false);
                text.text = string.Empty;
                return;
            }
            text.transform.parent.gameObject.SetActive(true);
            text.text = FormatValueLabel(sword, engine);
        }
    }
}
