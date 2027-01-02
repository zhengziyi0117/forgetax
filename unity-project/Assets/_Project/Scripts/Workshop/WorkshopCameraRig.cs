using System;
using UnityEngine;
using ForgeTax.Core;
using ForgeTax.Platform;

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
        [SerializeField] private float _spawnYaw = 248f; // Faces the West Wall Sword Rack cleanly on Day 1
        [SerializeField] private float _spawnPitch = 6f;
        [SerializeField] private float _moveSpeed = 2.65f;
        [SerializeField] private float _lookSensitivity = 0.22f;
        [SerializeField] private float _minPitch = -35f;
        [SerializeField] private float _maxPitch = 68f;

        [Header("Workshop Walkable Bounds")]
        [SerializeField] private float _minX = -2.65f;
        [SerializeField] private float _maxX = 2.55f;
        [SerializeField] private float _minZ = -2.40f;
        [SerializeField] private float _maxZ = 1.85f;

        [Header("FOV & Feel")]
        [SerializeField] private float _baseFov = 62f;
        [SerializeField] private float _frenzyFov = 66f;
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

        // v24 #3: First-person hammer windup lift + 5-tier impact pitch kick & FOV pulse
        private float _impactPitchOffset;
        private float _impactPitchVelocity;
        private float _impactFovPulse;

        // v24 #5: Main menu 3D workshop slow orbit mode
        private bool _titleOrbitMode;
        private float _titleOrbitTime;
        private Vector3 _savedPreOrbitPos;
        private float _savedPreOrbitYaw;
        private float _savedPreOrbitPitch;

        // v28: normalized smooth look + inertial movement + station focus framing (Steam ForgeTax style)
        private float _targetSmoothYaw;
        private float _targetSmoothPitch;
        private Vector3 _moveVelocity;
        private float _bobPhase;
        private bool _stationFocused;
        private Vector3 _focusTargetPos;
        private float _focusTargetYaw;
        private float _focusTargetPitch;
        private float _focusTargetFov = 62f;
        private Vector3 _preFocusPos;
        private float _preFocusYaw;
        private float _preFocusPitch;

        // Optional smooth turn target (canceled immediately if player drags camera)
        private bool _hasLookTarget;
        private float _targetYaw;
        private float _targetPitch;
        private float _lookTargetSpeed = 8f;

        public WorkshopStation CurrentStation => _currentStation;
        public Vector3 SpawnPosition => _spawnPosition;
        public float Yaw => _yaw;
        public float Pitch => _pitch;
        private const float MinSupportedMaxPitch = 68f;
        public float MaxPitch => Mathf.Max(_maxPitch, MinSupportedMaxPitch);
        public bool IsTitleOrbitMode => _titleOrbitMode;
        public bool IsStationFocused => _stationFocused;
        public float MoveInputMagnitude => _moveInput.magnitude;
        public Action<WorkshopStation> OnStationChanged;

        private void Awake()
        {
            _cam = GetComponentInChildren<Camera>();
            if (_cam == null) _cam = Camera.main;
            EnforceRuntimeComfortOverrides();
            ResetToSpawn(_spawnYaw, _spawnPitch);
        }

        private void OnEnable()
        {
            ForgeSettingsStore.OnSettingsChanged += ApplyUserSettings;
            ApplyUserSettings();
        }

        private void OnDisable()
        {
            ForgeSettingsStore.OnSettingsChanged -= ApplyUserSettings;
        }

        private void ApplyUserSettings()
        {
            _baseFov = ForgeSettingsStore.FieldOfView;
            _frenzyFov = Mathf.Clamp(_baseFov + 4f, 59f, 82f);
        }

        private void EnforceRuntimeComfortOverrides()
        {
            _baseFov = ForgeSettingsStore.FieldOfView;
            _frenzyFov = Mathf.Clamp(_baseFov + 4f, 59f, 82f);
            _minX = Mathf.Min(_minX, -2.65f);
            _maxX = Mathf.Max(_maxX, 2.55f);
            _minZ = Mathf.Min(_minZ, -2.40f);
            _maxZ = Mathf.Max(_maxZ, 1.85f);
        }

        public void EnterStationFocus(Vector3 focusPos, float focusYaw, float focusPitch, float focusFov = 62f)
        {
            if (!_stationFocused)
            {
                _preFocusPos = transform.position;
                _preFocusYaw = _yaw;
                _preFocusPitch = _pitch;
            }
            _stationFocused = true;
            _hasLookTarget = false;
            _focusTargetPos = focusPos;
            _focusTargetYaw = Mathf.Repeat(focusYaw, 360f);
            _focusTargetPitch = Mathf.Clamp(focusPitch, _minPitch, MaxPitch);
            _focusTargetFov = Mathf.Clamp(focusFov, 50f, 75f);
            _moveVelocity = Vector3.zero;
        }

        public void ExitStationFocus()
        {
            if (!_stationFocused) return;
            _stationFocused = false;
            _targetSmoothYaw = _yaw;
            _targetSmoothPitch = _pitch;
        }

        public void ResetToSpawn(float? overrideYaw = null, float? overridePitch = null)
        {
            EnforceRuntimeComfortOverrides();
            if (_cam == null)
            {
                _cam = GetComponentInChildren<Camera>();
                if (_cam == null) _cam = Camera.main;
            }

            transform.position = _spawnPosition;
            _yaw = Mathf.Repeat(overrideYaw ?? _spawnYaw, 360f);
            _maxPitch = Mathf.Max(_maxPitch, MinSupportedMaxPitch);
            _pitch = Mathf.Clamp(overridePitch ?? _spawnPitch, _minPitch, MaxPitch);
            _targetSmoothYaw = _yaw;
            _targetSmoothPitch = _pitch;
            _moveInput = Vector2.zero;
            _moveVelocity = Vector3.zero;
            _bobPhase = 0f;
            _stationFocused = false;
            _hasLookTarget = false;
            _shakeTimeLeft = 0f;
            _shakeMagnitude = 0f;
            _frenzyActive = false;
            _impactPitchOffset = 0f;
            _impactPitchVelocity = 0f;
            _impactFovPulse = 0f;
            _titleOrbitMode = false;
            transform.rotation = Quaternion.Euler(_pitch, _yaw, 0f);

            if (_cam != null)
            {
                _cam.fieldOfView = _baseFov;
            }

            UpdateCurrentStation(InferContextualStation());
        }

        /// <summary>
        /// Teleports player cleanly to a walkable workshop position and facing (used when entering/leaving via the North Arched Door).
        /// </summary>
        public void TeleportToPosition(Vector3 worldPos, float yaw, float pitch)
        {
            EnforceRuntimeComfortOverrides();
            float x = Mathf.Clamp(worldPos.x, _minX, _maxX);
            float z = Mathf.Clamp(worldPos.z, _minZ, _maxZ);
            float y = worldPos.y > 0.1f ? worldPos.y : _spawnPosition.y;
            transform.position = new Vector3(x, y, z);
            _yaw = Mathf.Repeat(yaw, 360f);
            _pitch = Mathf.Clamp(pitch, _minPitch, MaxPitch);
            _targetSmoothYaw = _yaw;
            _targetSmoothPitch = _pitch;
            _moveInput = Vector2.zero;
            _moveVelocity = Vector3.zero;
            _bobPhase = 0f;
            _stationFocused = false;
            _hasLookTarget = false;
            transform.rotation = Quaternion.Euler(_pitch, _yaw, 0f);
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
            pitch = Mathf.Clamp(rawPitch, _minPitch, MaxPitch);
        }

        /// <summary>
        /// Instantly sets camera yaw and pitch without moving position. Used during black-screen transitions.
        /// </summary>
        public void SetYawPitchImmediate(float yaw, float pitch)
        {
            _yaw = Mathf.Repeat(yaw, 360f);
            _pitch = Mathf.Clamp(pitch, _minPitch, MaxPitch);
            _targetSmoothYaw = _yaw;
            _targetSmoothPitch = _pitch;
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
            if (_stationFocused) return;
            _hasLookTarget = false;
            float scale = (145f * ForgeSettingsStore.LookSensitivity) / Mathf.Max(360f, Screen.height);
            float dYaw = Mathf.Clamp(pixelDelta.x * scale, -35f, 35f);
            float dPitch = Mathf.Clamp(pixelDelta.y * scale, -35f, 35f);
            float pitchSign = ForgeSettingsStore.InvertLookY ? 1f : -1f;
            _targetSmoothYaw = Mathf.Repeat(_targetSmoothYaw + dYaw, 360f);
            _targetSmoothPitch = Mathf.Clamp(_targetSmoothPitch + dPitch * pitchSign, _minPitch, MaxPitch);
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

        /// <summary>
        /// v24 #3: Subtle upward camera breath (-1.1 deg) as the player raises the blacksmith hammer.
        /// </summary>
        public void TriggerWindupLift()
        {
            _impactPitchOffset = Mathf.Min(_impactPitchOffset, -1.1f);
            _impactPitchVelocity = 0f;
        }

        /// <summary>
        /// v24 #3: 5-tier camera impact pitch kick + directional shake + transient FOV pulse at exact hammer hit frame.
        /// </summary>
        public void TriggerForgeImpactKick(StrikeOutcome outcome)
        {
            switch (outcome)
            {
                case StrikeOutcome.GreatSuccess:
                    _impactPitchOffset = 2.6f;
                    _impactFovPulse = 3.2f;
                    TriggerShake(0.075f, 0.14f);
                    break;
                case StrikeOutcome.Destroy:
                case StrikeOutcome.PendingShatter:
                    _impactPitchOffset = 3.2f;
                    _impactFovPulse = 2.4f;
                    TriggerShake(0.115f, 0.22f);
                    break;
                case StrikeOutcome.Damage:
                    _impactPitchOffset = 2.0f;
                    TriggerShake(0.060f, 0.14f);
                    break;
                case StrikeOutcome.Success:
                    _impactPitchOffset = 1.8f;
                    TriggerShake(0.045f, 0.11f);
                    break;
                default: // Maintain
                    _impactPitchOffset = 1.2f;
                    TriggerShake(0.025f, 0.09f);
                    break;
            }
            _impactPitchVelocity = 0f;
        }

        /// <summary>
        /// v24 #5: Enables or disables the slow scenic 3D workshop orbit used behind the Main Menu.
        /// </summary>
        public void SetTitleOrbitMode(bool active)
        {
            if (_titleOrbitMode == active) return;
            _titleOrbitMode = active;
            if (active)
            {
                _savedPreOrbitPos = transform.position;
                _savedPreOrbitYaw = _yaw;
                _savedPreOrbitPitch = _pitch;
                _titleOrbitTime = 0f;
                _moveInput = Vector2.zero;
                _hasLookTarget = false;
                ApplyTitleOrbitPose(0f);
            }
            else
            {
                transform.position = _savedPreOrbitPos;
                _yaw = _savedPreOrbitYaw;
                _pitch = Mathf.Clamp(_savedPreOrbitPitch, _minPitch, MaxPitch);
                transform.rotation = Quaternion.Euler(_pitch, _yaw, 0f);
                UpdateCurrentStation(InferContextualStation());
            }
        }

        private void ApplyTitleOrbitPose(float t)
        {
            Vector3 orbitPos = new Vector3(
                -0.25f + Mathf.Sin(t * 0.18f) * 0.45f,
                1.84f,
                -0.35f + Mathf.Cos(t * 0.14f) * 0.30f);
            float orbitYaw = Mathf.Repeat(16f + Mathf.Sin(t * 0.22f) * 34f, 360f);
            float orbitPitch = 8f + Mathf.Sin(t * 0.16f) * 2.2f;
            transform.position = orbitPos;
            transform.rotation = Quaternion.Euler(orbitPitch, orbitYaw, 0f);
        }

        private void Update()
        {
            float dt = Time.deltaTime;

            if (_titleOrbitMode)
            {
                _titleOrbitTime += Time.unscaledDeltaTime;
                ApplyTitleOrbitPose(_titleOrbitTime);
                if (_cam != null)
                {
                    _cam.fieldOfView = Mathf.Lerp(_cam.fieldOfView, _baseFov, dt * _fovSmoothSpeed);
                }
                return;
            }

            if (_stationFocused)
            {
                if (_moveInput.magnitude > 0.35f)
                {
                    ExitStationFocus();
                }
                else
                {
                    float tPos = 1f - Mathf.Exp(-10f * dt);
                    transform.position = Vector3.Lerp(transform.position, _focusTargetPos, tPos);
                    _yaw = Mathf.LerpAngle(_yaw, _focusTargetYaw, tPos);
                    _pitch = Mathf.Lerp(_pitch, _focusTargetPitch, tPos);
                    _targetSmoothYaw = _yaw;
                    _targetSmoothPitch = _pitch;
                }
            }
            else
            {
                // Optional smooth turn when SetStation / LookAtWorldPointSmooth was invoked
                if (_hasLookTarget)
                {
                    float speed = Mathf.Max(1f, _lookTargetSpeed);
                    _yaw = Mathf.LerpAngle(_yaw, _targetYaw, dt * speed);
                    _pitch = Mathf.Lerp(_pitch, _targetPitch, dt * speed);
                    _targetSmoothYaw = _yaw;
                    _targetSmoothPitch = _pitch;
                    if (Mathf.Abs(Mathf.DeltaAngle(_yaw, _targetYaw)) < 0.8f && Mathf.Abs(_pitch - _targetPitch) < 0.5f)
                    {
                        _hasLookTarget = false;
                    }
                }
                else
                {
                    float lookT = 1f - Mathf.Exp(-26f * dt);
                    _yaw = Mathf.LerpAngle(_yaw, _targetSmoothYaw, lookT);
                    _pitch = Mathf.Lerp(_pitch, _targetSmoothPitch, lookT);
                }

                // Smooth XZ movement with subtle natural head-bob
                float yawRad = _yaw * Mathf.Deg2Rad;
                Vector3 forwardXZ = new Vector3(Mathf.Sin(yawRad), 0f, Mathf.Cos(yawRad));
                Vector3 rightXZ = new Vector3(Mathf.Cos(yawRad), 0f, -Mathf.Sin(yawRad));
                Vector3 desiredVel = (forwardXZ * _moveInput.y + rightXZ * _moveInput.x) * _moveSpeed;
                _moveVelocity = Vector3.Lerp(_moveVelocity, desiredVel, 1f - Mathf.Exp(-14f * dt));

                Vector3 pos = transform.position + _moveVelocity * dt;
                float speedMag = new Vector2(_moveVelocity.x, _moveVelocity.z).magnitude;
                float bobY = 0f;
                if (speedMag > 0.15f && ForgeSettingsStore.HeadBobEnabled)
                {
                    _bobPhase += dt * (4.5f + speedMag * 1.9f);
                    bobY = Mathf.Sin(_bobPhase) * 0.016f * Mathf.Clamp01(speedMag / _moveSpeed);
                }
                pos.y = _spawnPosition.y + bobY;
                pos = ClampToWorkshop(pos);
                transform.position = pos;
            }

            // Decay v24 #3 forge impact pitch kick & transient FOV pulse smoothly
            if (Mathf.Abs(_impactPitchOffset) > 0.005f || Mathf.Abs(_impactPitchVelocity) > 0.005f)
            {
                _impactPitchOffset = Mathf.SmoothDamp(_impactPitchOffset, 0f, ref _impactPitchVelocity, 0.075f, 120f, dt);
            }
            else
            {
                _impactPitchOffset = 0f;
                _impactPitchVelocity = 0f;
            }
            if (_impactFovPulse > 0.01f)
            {
                _impactFovPulse = Mathf.Lerp(_impactFovPulse, 0f, dt * 10f);
            }
            else
            {
                _impactFovPulse = 0f;
            }

            // Apply rotation + subtle screen shake
            float effectivePitch = Mathf.Clamp(_pitch + _impactPitchOffset, _minPitch - 4f, MaxPitch + 6f);
            Quaternion baseRot = Quaternion.Euler(effectivePitch, _yaw, 0f);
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

            // Smooth FOV for frenzy / station focus
            if (_cam != null)
            {
                float desiredBase = _stationFocused ? _focusTargetFov : _baseFov;
                float targetFov = (_frenzyActive ? _frenzyFov : desiredBase) + _impactFovPulse;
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
            var street = ForgeTax.Multiplayer.WorkshopStreetManager.Instance;
            if (street != null && street.IsStreetActive)
            {
                return street.ClampWalkableWorldPosition(pos, transform.position);
            }

            pos.x = Mathf.Clamp(pos.x, _minX, _maxX);
            pos.z = Mathf.Clamp(pos.z, _minZ, Mathf.Max(_maxZ, 2.75f));

            // Soft push-out from Anvil footprint on North Wall (-0.74, 2.48)
            pos = PushOutFromBox(pos, new Vector2(-0.74f, 2.48f), new Vector2(0.95f, 0.72f));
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
