using System.Collections.Generic;
using UnityEngine;
using ForgeTax.Core;
using ForgeTax.Audio;

namespace ForgeTax.Workshop
{
    /// <summary>
    /// Controls the west-wall 3D wall-mounted Sword Rack (up to 6 real 3D physical vertical sword slots in one row matching
    /// daily inventory & carryover swords) and the wall-mounted Daily Sword Delivery Chute / Hatch
    /// that delivers 3 swords each morning (or hurls them angrily after a missed tribute).
    /// </summary>
    public sealed partial class SwordRackStation : MonoBehaviour
    {
        public const int MaxRackSlots = 6;

        [Header("3D Wall-Mounted Sword Slots (single row, left to right)")]
        public Transform[] slotRoots;
        public WorkshopInteractable[] slotInteractables;

        [Header("Daily Sword Delivery Chute / Hatch")]
        public Transform chuteHatchDoor;
        public Transform chuteExitPoint;

        private readonly int[] _slotSwordIds = new int[MaxRackSlots];
        private readonly string[] _slotFormIds = new string[MaxRackSlots];
        private readonly GameObject[] _slotDynamicModels = new GameObject[MaxRackSlots];
        private readonly Renderer[][] _slotDynamicRenderers = new Renderer[MaxRackSlots][];
        private Vector3[] _slotRestPos;
        private Quaternion[] _slotRestRot;
        private Vector3 _hatchRestEuler;
        private bool _restCaptured;

        private bool _deliveryPlaying;
        private bool _deliveryAngry;
        private float _deliveryTimer;
        private int _deliveryCount;
        private readonly bool[] _landSoundPlayed = new bool[MaxRackSlots];
        private WorkshopCameraRig _deliveryCamRig;

        public bool IsDeliveryPlaying => _deliveryPlaying;
        public bool LastDeliveryWasAngry => _deliveryAngry;

        public int VisibleSwordCount
        {
            get
            {
                if (slotRoots == null) return 0;
                int count = 0;
                for (int i = 0; i < slotRoots.Length; i++)
                {
                    if (slotRoots[i] != null && slotRoots[i].gameObject.activeSelf) count++;
                }
                return count;
            }
        }

        private void Awake()
        {
            CaptureRestTransforms();
        }

        private void CaptureRestTransforms()
        {
            if (_restCaptured) return;
            ApplyWallLayout();
        }

        /// <summary>
        /// World-space midpoint between the wall delivery chute and the sword rack slots (~y=1.45),
        /// used by MorningDeliveryDirector to frame both the hatch and arriving swords cleanly.
        /// </summary>
        public Vector3 GetDeliveryFocusWorldPoint()
        {
            CaptureRestTransforms();
            if (chuteExitPoint != null)
            {
                Vector3 p = chuteExitPoint.position;
                return new Vector3(p.x, 1.55f, p.z);
            }
            return new Vector3(transform.position.x - 0.06f, 1.12f, transform.position.z);
        }

        public int GetSwordIdAtSlot(int slotIndex)
        {
            if (slotIndex >= 0 && slotIndex < _slotSwordIds.Length && _slotSwordIds[slotIndex] >= 0)
            {
                return _slotSwordIds[slotIndex];
            }
            for (int i = 0; i < _slotSwordIds.Length; i++)
            {
                if (_slotSwordIds[i] >= 0) return _slotSwordIds[i];
            }
            return -1;
        }

        /// <summary>
        /// Synchronizes the visible 3D rack swords 1:1 with Engine.State.Swords, excluding swords
        /// currently held in hand, resting on the anvil, placed on the dragon altar, or placed on the floor.
        /// </summary>
        public void RefreshRackSwords(ForgeEngine engine, SwordCarryLocation carryLocation)
        {
            RefreshRackSwords(engine, carryLocation, null);
        }

        public void RefreshRackSwords(ForgeEngine engine, SwordCarryLocation carryLocation, ICollection<int> excludedSwordIds)
        {
            CaptureRestTransforms();
            for (int i = 0; i < _slotSwordIds.Length; i++)
            {
                _slotSwordIds[i] = -1;
                SetValueLabel(i, null, null);
            }

            if (slotRoots == null || slotRoots.Length == 0) return;

            if (engine == null || engine.State == null || engine.State.Swords == null)
            {
                for (int i = 0; i < slotRoots.Length; i++)
                {
                    if (slotRoots[i] != null) slotRoots[i].gameObject.SetActive(false);
                }
                return;
            }

            int selectedId = engine.State.SelectedSwordId;
            bool selectedAway = carryLocation == SwordCarryLocation.InPlayerHand
                             || carryLocation == SwordCarryLocation.OnAnvil;

            int slot = 0;
            List<Sword> swords = engine.State.Swords;
            for (int i = 0; i < swords.Count && slot < slotRoots.Length; i++)
            {
                Sword s = swords[i];
                if (s == null || s.OnAltar) continue;
                if (selectedAway && s.Id == selectedId) continue;
                if (excludedSwordIds != null && excludedSwordIds.Contains(s.Id)) continue;

                _slotSwordIds[slot] = s.Id;
                if (slotRoots[slot] != null)
                {
                    slotRoots[slot].gameObject.SetActive(true);
                    SwapSlotSwordModel(slot, s);
                    SetValueLabel(slot, engine, s);
                    if (!_deliveryPlaying && _slotRestPos != null && slot < _slotRestPos.Length)
                    {
                        slotRoots[slot].localPosition = _slotRestPos[slot];
                        slotRoots[slot].localRotation = _slotRestRot[slot];
                    }
                }
                if (slotInteractables != null && slot < slotInteractables.Length && slotInteractables[slot] != null)
                {
                    slotInteractables[slot].slotIndex = slot;
                    slotInteractables[slot].swordId = s.Id;
                    slotInteractables[slot].displayName = s.Level > 0 ? $"剑架剑 (+{s.Level})" : "剑架剑";
                    slotInteractables[slot].actionHint = "拿起剑";
                }
                slot++;
            }

            for (int i = slot; i < slotRoots.Length; i++)
            {
                if (slotRoots[i] != null) slotRoots[i].gameObject.SetActive(false);
            }
        }

        private void SwapSlotSwordModel(int slot, Sword sword)
        {
            if (slot < 0 || slot >= MaxRackSlots || slotRoots == null || slot >= slotRoots.Length || slotRoots[slot] == null) return;
            string formId = SwordModelLibrary.ResolveFormId(sword);
            if (_slotFormIds[slot] != formId || _slotDynamicModels[slot] == null)
            {
                Transform slotRoot = slotRoots[slot];
                Transform staticModel = slotRoot.Find("RackSword3D_" + slot);

                GameObject next = SwordModelLibrary.InstantiateSwordModel(formId, slotRoot, out Renderer[] nextRenderers);
                if (next == null) return;
                if (_slotDynamicModels[slot] != null)
                {
                    _slotDynamicModels[slot].SetActive(false);
                    _slotDynamicModels[slot].transform.SetParent(null, false);
                    if (Application.isPlaying) Destroy(_slotDynamicModels[slot]);
                    else DestroyImmediate(_slotDynamicModels[slot]);
                }
                if (staticModel != null) staticModel.gameObject.SetActive(false);
                _slotDynamicModels[slot] = next;
                _slotDynamicRenderers[slot] = nextRenderers;
                _slotFormIds[slot] = formId;
                AlignWallSword(slot, next.transform);
            }

            // Wall-hung swords keep their own sculpted part materials (white blades, gold trim, dark grips,
            // green leaves). The tier/heat wash from ApplyForgeState adds a warm emission of up to
            // ~(0.80, 0.75, 0.44) to every part of a +30 sword, which turns the whole wall sword into a flat
            // yellow silhouette. The original wall swords (ugc_10: +99 world tree) show no such wash, so the
            // rack never applies it and clears any block left on a reused instance.
            ClearSlotForgeState(slot);
        }

        private void ClearSlotForgeState(int slot)
        {
            Renderer[] renderers = _slotDynamicRenderers[slot];
            if (renderers == null) return;
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (r != null && r.HasPropertyBlock()) r.SetPropertyBlock(null);
            }
        }

        public bool HasSwordOnRack(int swordId)
        {
            if (swordId < 0) return false;
            for (int i = 0; i < _slotSwordIds.Length; i++)
            {
                if (_slotSwordIds[i] == swordId) return true;
            }
            return false;
        }

        public Vector3 GetChuteExitWorldPoint()
        {
            CaptureRestTransforms();
            if (chuteExitPoint != null) return chuteExitPoint.position;
            return transform.TransformPoint(new Vector3(0f, 2.80f, -0.20f));
        }

        /// <summary>Slot indices animated by the current/last morning delivery (newly delivered swords only).</summary>
        public int[] DeliveryAnimatedSlots => (int[])_deliverySlots.Clone();
        private int[] _deliverySlots = new int[0];

        /// <summary>
        /// Plays the morning 3-sword delivery animation from the wall hatch into the sword rack (and/or floor overflow).
        /// If angryThrow is true (after a missed tribute), swords are hurled out with spin, bounce, and dragon growl.
        /// </summary>
        public void PlayMorningDelivery(
            bool angryThrow,
            WorkshopCameraRig cameraRig = null,
            ICollection<int> newlyDeliveredSwordIds = null,
            int overflowFloorCount = 0)
        {
            CaptureRestTransforms();
            _deliveryAngry = angryThrow;
            _deliveryCamRig = cameraRig;
            _deliveryTimer = 0f;
            BuildDeliverySlotList(newlyDeliveredSwordIds);
            for (int i = 0; i < _landSoundPlayed.Length; i++) _landSoundPlayed[i] = false;

            if (_deliverySlots.Length <= 0 && overflowFloorCount <= 0)
            {
                _deliveryPlaying = false;
                return;
            }

            _deliveryPlaying = true;
            if (angryThrow)
            {
                if (WorkshopAudioManager.Instance != null) WorkshopAudioManager.Instance.PlayDragonGrowl();
                if (_deliveryCamRig != null) _deliveryCamRig.TriggerShake(0.11f, 0.22f);
            }
            ApplyDeliveryPose(0f);
        }

        public void FinishDeliveryImmediate()
        {
            CaptureRestTransforms();
            _deliveryPlaying = false;
            _deliveryTimer = 0f;
            if (chuteHatchDoor != null)
            {
                chuteHatchDoor.localEulerAngles = _hatchRestEuler;
            }
            if (slotRoots != null && _slotRestPos != null)
            {
                for (int i = 0; i < slotRoots.Length; i++)
                {
                    if (slotRoots[i] != null)
                    {
                        slotRoots[i].localPosition = _slotRestPos[i];
                        slotRoots[i].localRotation = _slotRestRot[i];
                    }
                }
            }
        }

        private void BuildDeliverySlotList(ICollection<int> newlyDeliveredSwordIds)
        {
            var list = new List<int>(MaxRackSlots);
            if (slotRoots != null)
            {
                for (int i = 0; i < slotRoots.Length && i < _slotSwordIds.Length; i++)
                {
                    if (slotRoots[i] == null || !slotRoots[i].gameObject.activeSelf || _slotSwordIds[i] < 0) continue;
                    if (newlyDeliveredSwordIds != null && !newlyDeliveredSwordIds.Contains(_slotSwordIds[i])) continue;
                    list.Add(i);
                }
            }
            _deliverySlots = list.ToArray();
            _deliveryCount = _deliverySlots.Length;
        }

        public void StepDeliveryForTest(float timeSec, bool angryThrow, ICollection<int> newlyDeliveredSwordIds = null)
        {
            CaptureRestTransforms();
            _deliveryAngry = angryThrow;
            BuildDeliverySlotList(newlyDeliveredSwordIds);
            _deliveryPlaying = true;
            _deliveryTimer = timeSec;
            ApplyDeliveryPose(timeSec);
        }

        private void Update()
        {
            if (!_deliveryPlaying) return;
            _deliveryTimer += Time.deltaTime;
            float totalDuration = _deliveryAngry ? 1.35f : 1.60f;
            if (_deliveryTimer >= totalDuration)
            {
                FinishDeliveryImmediate();
                return;
            }
            ApplyDeliveryPose(_deliveryTimer);
        }

        private void ApplyDeliveryPose(float t)
        {
            if (slotRoots == null || _slotRestPos == null) return;

            float totalDuration = _deliveryAngry ? 1.35f : 1.60f;
            float stagger = _deliveryAngry ? 0.18f : 0.24f;
            float flightDur = _deliveryAngry ? 0.40f : 0.56f;

            // Hatch opens quickly at start, stays open while swords emerge, then slams/closes shut
            if (chuteHatchDoor != null)
            {
                float openAngle = _deliveryAngry ? -78f : -58f;
                float hatchT;
                if (t < 0.14f) hatchT = Mathf.SmoothStep(0f, 1f, t / 0.14f);
                else if (t < totalDuration - 0.22f) hatchT = 1f;
                else hatchT = Mathf.SmoothStep(1f, 0f, (t - (totalDuration - 0.22f)) / 0.22f);
                chuteHatchDoor.localEulerAngles = _hatchRestEuler + new Vector3(openAngle * hatchT, 0f, 0f);
            }

            Vector3 exitLocal = chuteExitPoint != null
                ? transform.InverseTransformPoint(chuteExitPoint.position)
                : new Vector3(0f, 2.80f, -0.20f);

            for (int k = 0; k < _deliverySlots.Length; k++)
            {
                int i = _deliverySlots[k];
                if (i < 0 || i >= slotRoots.Length) continue;
                Transform sw = slotRoots[i];
                if (sw == null || !sw.gameObject.activeSelf) continue;

                float startT = 0.08f + k * stagger;
                float u = (t - startT) / flightDur;
                Vector3 target = _slotRestPos[i];

                // Fly in front of the wall panel and settle backward onto the assigned wall slot.
                Vector3 startLocal = new Vector3(exitLocal.x + (k % 3 - 1) * 0.10f, exitLocal.y, -0.95f);

                if (u <= 0f)
                {
                    sw.localPosition = startLocal;
                    sw.localRotation = _slotRestRot[i] * Quaternion.Euler(0f, 0f, -65f);
                }
                else if (u < 1f)
                {
                    float ease = 1f - Mathf.Pow(1f - u, 2.2f);
                    Vector3 pos = Vector3.Lerp(startLocal, target, ease);
                    // Keep the rotating sword away from the panel until it approaches its resting orientation.
                    float frontZ = -0.95f - (_deliveryAngry ? 0.20f : 0f) * Mathf.Sin(u * Mathf.PI);
                    float settle = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 1f, u));
                    pos.z = Mathf.Lerp(frontZ, target.z, settle);
                    pos.y += Mathf.Sin(u * Mathf.PI) * (_deliveryAngry ? 0.18f : 0.08f);
                    sw.localPosition = pos;

                    if (_deliveryAngry)
                    {
                        float spin = (1f - ease) * (k % 2 == 0 ? 420f : -380f);
                        sw.localRotation = _slotRestRot[i] * Quaternion.Euler(0f, 0f, spin);
                    }
                    else
                    {
                        float tilt = (1f - ease) * -55f;
                        sw.localRotation = _slotRestRot[i] * Quaternion.Euler(0f, 0f, tilt);
                    }
                }
                else
                {
                    sw.localPosition = _slotRestPos[i];
                    sw.localRotation = _slotRestRot[i];
                    if (Application.isPlaying && !_landSoundPlayed[i])
                    {
                        _landSoundPlayed[i] = true;
                        if (WorkshopAudioManager.Instance != null) WorkshopAudioManager.Instance.PlaySwordPlace();
                        if (_deliveryAngry && _deliveryCamRig != null) _deliveryCamRig.TriggerShake(0.05f, 0.10f);
                    }
                }
            }
        }
    }
}
