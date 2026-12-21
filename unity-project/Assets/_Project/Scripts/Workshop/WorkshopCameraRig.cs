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
        [SerializeField] private Vector3 _spawnPosition = new Vector3(0.35f, 1.62f, -0.35f);
        [SerializeField] private float _spawnYaw = 14f;
        [SerializeField] private float _spawnPitch = 6f;
        [SerializeField] private float _moveSpeed = 2.65f;
        [SerializeField] private float _lookSensitivity = 0.22f;
        [SerializeField] private float _minPitch = -35f;
        [SerializeField] private float _maxPitch = 45f;

        [Header("Workshop Walkable Bounds")]
        [SerializeField] private float _minX = -2.55f;
        [SerializeField] private float _maxX = 2.25f;
        [SerializeField] private float _minZ = -2.05f;
        [SerializeField] private float _maxZ = 2.55f;

        [Header("FOV & Feel")]
        [SerializeField] private float _baseFov = 52f;
        [SerializeField] private float _frenzyFov = 56f;
        [SerializeField] private float _fovSmoothSpeed = 7f;

        // Station anchor points in world XZ for proximity/look context detection
        private static readonly Vector2[] StationAnchorsXZ = new Vector2[]
        {
            new Vector2(0.0f, 2.0f),   // AnvilAndProbBoard (North)
            new Vector2(-3.3f, -0.7f), // FurnaceAndCalendar (West)
            new Vector2(0.0f, -3.2f),  // DragonAltarAndBell (South)
            new Vector2(3.2f, -0.4f)   // VendingAndGhost (East)
        };

        private static readonly float[] QuickFocusYaws = new float[] { 0f, -90f, 180f, 90f };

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

        public WorkshopStation CurrentStation => _currentStation;
        public Action<WorkshopStation> OnStationChanged;

        private void Awake()
        {
            _cam = GetComponentInChildren<Camera>();
            if (_cam == null) _cam = Camera.main;

            transform.position = _spawnPosition;
            _yaw = _spawnYaw;
            _pitch = _spawnPitch;
            transform.rotation = Quaternion.Euler(_pitch, _yaw, 0f);

            if (_cam != null)
            {
                _cam.fieldOfView = _baseFov;
            }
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

            // Optional smooth turn when SetStation was invoked
            if (_hasLookTarget)
            {
                _yaw = Mathf.LerpAngle(_yaw, _targetYaw, dt * 8f);
                _pitch = Mathf.Lerp(_pitch, _targetPitch, dt * 8f);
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

            // Soft push-out from Anvil footprint around (0.0, 2.0)
            pos = PushOutFromBox(pos, new Vector2(0.0f, 2.0f), new Vector2(0.95f, 0.65f));
            // Soft push-out from Starter Relic Table footprint around (1.75, 2.05)
            pos = PushOutFromBox(pos, new Vector2(1.75f, 2.05f), new Vector2(0.95f, 0.65f));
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
