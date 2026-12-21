using System;
using UnityEngine;

namespace ForgeTax.Workshop
{
    public enum WorkshopStation
    {
        AnvilAndProbBoard = 0,
        FurnaceAndCalendar = 1,
        DragonAltarAndBell = 2,
        VendingAndGhost = 3
    }

    /// <summary>
    /// First-person 3D ForgeTax workshop roaming camera rig adapted for mobile touch:
    /// - Left-bottom virtual joystick moves smoothly in XZ plane relative to camera yaw.
    /// - Full-screen TouchLookPad drag rotates yaw (360°) and pitch (-35°..+45°).
    /// - Clamps inside the 9x9 stone workshop with soft obstacle slide around the Anvil and Starter Relic Table.
    /// - Automatically infers the nearest/looked-at WorkshopStation so contextual mobile actions stay in sync.
    /// </summary>
    public sealed class WorkshopCameraRig : MonoBehaviour
    {
        [Header("First-Person Spawn & Movement")]
        [SerializeField] private Vector3 _spawnPosition = new Vector3(-0.62f, 1.66f, 0.22f);
        [SerializeField] private float _spawnYaw = 290f; // Faces Step 1 (Starter Relic Shelf) cleanly on Day 1
        [SerializeField] private float _spawnPitch = 6f;
        [SerializeField] private float _moveSpeed = 2.65f;
        [SerializeField] private float _lookSensitivity = 0.22f;
        [SerializeField] private float _minPitch = -35f;
        [SerializeField] private float _maxPitch = 45f;

        [Header("Workshop Walkable Bounds")]
        [SerializeField] private float _minX = -2.45f;
        [SerializeField] private float _maxX = 2.35f;
        [SerializeField] private float _minZ = -1.70f;
        [SerializeField] private float _maxZ = 1.60f;

        [Header("FOV & Feel")]
        [SerializeField] private float _baseFov = 54f;
        [SerializeField] private float _frenzyFov = 58f;
        [SerializeField] private float _fovSmoothSpeed = 7f;

        // Station anchor points in world XZ (1:1 Steam ForgeTax room topology)
        private static readonly Vector2[] StationAnchorsXZ = new Vector2[]
        {
            new Vector2(-0.74f, 2.48f),  // AnvilAndProbBoard (North)
            new Vector2(3.48f, 1.85f),   // Furnace (East-North)
            new Vector2(1.55f, -3.72f),  // DragonAltarAndBell (South-East)
            new Vector2(-1.68f, -3.55f)  // VendingMachine (South-West)
        };

        private static readonly float[] QuickFocusYaws = new float[] { 0f, 90f, 180f, -155f };

        private Camera _cam;
        private WorkshopStation _currentStation = WorkshopStation.AnvilAndProbBoard;
        private float _yaw;
        private float _pitch;
        private Vector2 _moveInput;
        private float _shakeTimeLeft;
        private float _shakeMagnitude;
        private bool _frenzyActive;

        // Optional smooth turn target (canceled immediately if player drags camera)
        private bool _hasLookTarget;
        private float _targetYaw;
        private float _targetPitch;
        private float _lookTargetSpeed = 8f;

        public WorkshopStation CurrentStation => _currentStation;
        public Vector3 SpawnPosition => _spawnPosition;
        public float Yaw => _yaw;
        public float Pitch => _pitch;
        public float MoveInputMagnitude => _moveInput.magnitude;
        public Action<WorkshopStation> OnStationChanged;

        private void Awake()
        {
            _cam = GetComponentInChildren<Camera>();
            if (_cam == null) _cam = Camera.main;
            ResetToSpawn(_spawnYaw, _spawnPitch);
        }

        public void ResetToSpawn(float? overrideYaw = null, float? overridePitch = null)
        {
            if (_cam == null)
            {
                _cam = GetComponentInChildren<Camera>();
                if (_cam == null) _cam = Camera.main;
            }

            transform.position = _spawnPosition;
            _yaw = Mathf.Repeat(overrideYaw ?? _spawnYaw, 360f);
            _pitch = Mathf.Clamp(overridePitch ?? _spawnPitch, _minPitch, _maxPitch);
            _moveInput = Vector2.zero;
            _hasLookTarget = false;
            _shakeTimeLeft = 0f;
            _shakeMagnitude = 0f;
            _frenzyActive = false;
            transform.rotation = Quaternion.Euler(_pitch, _yaw, 0f);

            if (_cam != null)
            {
                _cam.fieldOfView = _baseFov;
            }

            UpdateCurrentStation(InferContextualStation());
        }

        /// <summary>
        /// Computes camera yaw (0..360) and clamped pitch to aim directly at targetWorldPos from current position.
        /// </summary>
        public void ComputeYawPitchTo(Vector3 targetWorldPos, out float yaw, out float pitch)
        {
            Vector3 delta = targetWorldPos - transform.position;
            float horizDist = Mathf.Sqrt(delta.x * delta.x + delta.z * delta.z);
            yaw = horizDist > 0.0001f ? Mathf.Repeat(Mathf.Atan2(delta.x, delta.z) * Mathf.Rad2Deg, 360f) : _yaw;
            float rawPitch = horizDist > 0.0001f ? -Mathf.Atan2(delta.y, horizDist) * Mathf.Rad2Deg : 0f;
            pitch = Mathf.Clamp(rawPitch, _minPitch, _maxPitch);
        }

        /// <summary>
        /// Instantly sets camera yaw and pitch without moving position. Used during black-screen transitions.
        /// </summary>
        public void SetYawPitchImmediate(float yaw, float pitch)
        {
            _yaw = Mathf.Repeat(yaw, 360f);
            _pitch = Mathf.Clamp(pitch, _minPitch, _maxPitch);
            _hasLookTarget = false;
            transform.rotation = Quaternion.Euler(_pitch, _yaw, 0f);
            UpdateCurrentStation(InferContextualStation());
        }

        /// <summary>
        /// Instantly turns camera to face targetWorldPos without changing position.
        /// </summary>
        public void LookAtWorldPointImmediate(Vector3 targetWorldPos)
        {
            ComputeYawPitchTo(targetWorldPos, out float yaw, out float pitch);
            SetYawPitchImmediate(yaw, pitch);
        }

        /// <summary>
        /// Smoothly turns camera to face targetWorldPos (canceled if player drags look pad).
        /// </summary>
        public void LookAtWorldPointSmooth(Vector3 targetWorldPos, float speed = 7f)
        {
            ComputeYawPitchTo(targetWorldPos, out float yaw, out float pitch);
            _targetYaw = yaw;
            _targetPitch = pitch;
            _lookTargetSpeed = Mathf.Max(1f, speed);
            _hasLookTarget = true;
        }

        /// <summary>
        /// Returns signed horizontal angle (-180..+180 deg) from current camera XZ forward to target worldPos.
        /// Negative = target is to the player's left; positive = target is to the player's right.
        /// </summary>
        public float ComputeHorizontalAngleTo(Vector3 targetWorldPos)
        {
            Vector2 toTarget = new Vector2(targetWorldPos.x - transform.position.x, targetWorldPos.z - transform.position.z);
            if (toTarget.sqrMagnitude < 0.0004f) return 0f;
            Vector3 fwd = transform.forward;
            float currentYaw = (fwd.x * fwd.x + fwd.z * fwd.z) > 0.0004f
                ? Mathf.Atan2(fwd.x, fwd.z) * Mathf.Rad2Deg
                : _yaw;
            float targetYaw = Mathf.Atan2(toTarget.x, toTarget.y) * Mathf.Rad2Deg;
            return Mathf.DeltaAngle(currentYaw, targetYaw);
        }

        public void SetMoveInput(Vector2 input)
        {
            _moveInput = Vector2.ClampMagnitude(input, 1f);
        }

        public void AddLookDelta(Vector2 pixelDelta)
        {
            _hasLookTarget = false;
            _yaw = Mathf.Repeat(_yaw + pixelDelta.x * _lookSensitivity, 360f);
            _pitch = Mathf.Clamp(_pitch - pixelDelta.y * _lookSensitivity, _minPitch, _maxPitch);
        }

        public void SetStation(WorkshopStation station)
        {
            int idx = Mathf.Clamp((int)station, 0, QuickFocusYaws.Length - 1);
            _targetYaw = QuickFocusYaws[idx];
            _targetPitch = 5f;
            _lookTargetSpeed = 8f;
            _hasLookTarget = true;
            UpdateCurrentStation((WorkshopStation)idx);
        }

        public void TurnLeft()
        {
            int idx = ((int)_currentStation + 3) % 4;
            SetStation((WorkshopStation)idx);
        }

        public void TurnRight()
        {
            int idx = ((int)_currentStation + 1) % 4;
            SetStation((WorkshopStation)idx);
        }

        public void TriggerShake(float magnitude = 0.045f, float duration = 0.12f)
        {
            _shakeMagnitude = Mathf.Max(_shakeMagnitude, magnitude);
            _shakeTimeLeft = Mathf.Max(_shakeTimeLeft, duration);
        }

        public void SetFrenzy(bool active)
        {
            _frenzyActive = active;
        }

        private void Update()
        {
            float dt = Time.deltaTime;

            // Optional smooth turn when SetStation / LookAtWorldPointSmooth was invoked
            if (_hasLookTarget)
            {
                float speed = Mathf.Max(1f, _lookTargetSpeed);
                _yaw = Mathf.LerpAngle(_yaw, _targetYaw, dt * speed);
                _pitch = Mathf.Lerp(_pitch, _targetPitch, dt * speed);
                if (Mathf.Abs(Mathf.DeltaAngle(_yaw, _targetYaw)) < 0.8f && Mathf.Abs(_pitch - _targetPitch) < 0.5f)
                {
                    _hasLookTarget = false;
                }
            }

            // XZ movement relative to current camera yaw
            if (_moveInput.sqrMagnitude > 0.0001f)
            {
                float yawRad = _yaw * Mathf.Deg2Rad;
                Vector3 forwardXZ = new Vector3(Mathf.Sin(yawRad), 0f, Mathf.Cos(yawRad));
                Vector3 rightXZ = new Vector3(Mathf.Cos(yawRad), 0f, -Mathf.Sin(yawRad));
                Vector3 move = (forwardXZ * _moveInput.y + rightXZ * _moveInput.x) * (_moveSpeed * dt);

                Vector3 pos = transform.position + move;
                pos.y = _spawnPosition.y;
                pos = ClampToWorkshop(pos);
                transform.position = pos;
            }

            // Apply rotation + subtle screen shake
            Quaternion baseRot = Quaternion.Euler(_pitch, _yaw, 0f);
            if (_shakeTimeLeft > 0f)
            {
                _shakeTimeLeft -= dt;
                Vector3 shakeEuler = new Vector3(
                    UnityEngine.Random.Range(-1f, 1f) * _shakeMagnitude * 28f,
                    UnityEngine.Random.Range(-1f, 1f) * _shakeMagnitude * 28f,
                    0f);
                transform.rotation = baseRot * Quaternion.Euler(shakeEuler);
                if (_shakeTimeLeft <= 0f) _shakeMagnitude = 0f;
            }
            else
            {
                transform.rotation = baseRot;
            }

            // Smooth FOV for frenzy
            if (_cam != null)
            {
                float targetFov = _frenzyActive ? _frenzyFov : _baseFov;
                _cam.fieldOfView = Mathf.Lerp(_cam.fieldOfView, targetFov, dt * _fovSmoothSpeed);
            }

            // Update contextual station based on position + look direction
            WorkshopStation inferred = InferContextualStation();
            if (inferred != _currentStation)
            {
                UpdateCurrentStation(inferred);
            }
        }

        private Vector3 ClampToWorkshop(Vector3 pos)
        {
            pos.x = Mathf.Clamp(pos.x, _minX, _maxX);
            pos.z = Mathf.Clamp(pos.z, _minZ, _maxZ);

            // Soft push-out from Anvil footprint on North Wall (-0.74, 2.48)
            pos = PushOutFromBox(pos, new Vector2(-0.74f, 2.48f), new Vector2(1.00f, 0.65f));
            return pos;
        }

        private static Vector3 PushOutFromBox(Vector3 pos, Vector2 center, Vector2 halfExtents)
        {
            float dx = pos.x - center.x;
            float dz = pos.z - center.y;
            float overlapX = halfExtents.x - Mathf.Abs(dx);
            float overlapZ = halfExtents.y - Mathf.Abs(dz);
            if (overlapX > 0f && overlapZ > 0f)
            {
                if (overlapX < overlapZ)
                    pos.x += dx >= 0f ? overlapX : -overlapX;
                else
                    pos.z += dz >= 0f ? overlapZ : -overlapZ;
            }
            return pos;
        }

        private WorkshopStation InferContextualStation()
        {
            Vector2 playerXZ = new Vector2(transform.position.x, transform.position.z);
            float yawRad = _yaw * Mathf.Deg2Rad;
            Vector2 lookXZ = new Vector2(Mathf.Sin(yawRad), Mathf.Cos(yawRad));

            int bestIdx = (int)_currentStation;
            float bestScore = float.NegativeInfinity;

            for (int i = 0; i < StationAnchorsXZ.Length; i++)
            {
                Vector2 toStation = StationAnchorsXZ[i] - playerXZ;
                float dist = toStation.magnitude;
                Vector2 dir = dist > 0.01f ? toStation / dist : Vector2.up;
                float facing = Vector2.Dot(lookXZ, dir); // -1..+1
                float proximity = Mathf.Clamp01(1f - dist / 6.5f);
                float hysteresis = (i == (int)_currentStation) ? 0.14f : 0f;
                float score = facing * 1.15f + proximity * 0.75f + hysteresis;
                if (score > bestScore)
                {
                    bestScore = score;
                    bestIdx = i;
                }
            }

            return (WorkshopStation)bestIdx;
        }

        private void UpdateCurrentStation(WorkshopStation next)
        {
            if (_currentStation == next) return;
            _currentStation = next;
            OnStationChanged?.Invoke(next);
        }
    }
}
