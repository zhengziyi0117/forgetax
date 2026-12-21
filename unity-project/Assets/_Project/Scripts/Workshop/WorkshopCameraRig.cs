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
    /// Smooth 16:9 first-person camera rig transitioning cleanly between the 4 ForgeTax workshop stations.
    /// Anvil station uses tight Steam ft-2/ft-5 framing (FOV 39, elevated forward rig position so wall prob
    /// board + anvil + sword fill the 16:9 viewport without exposing the floor or stump).
    /// Dragon station uses tight ft-1 framing (FOV 40, angled to frame the carved stone window, right-pillar
    /// claw marks, brass bell, and shop cabinet corner).
    /// </summary>
    public sealed class WorkshopCameraRig : MonoBehaviour
    {
        [Header("Station Yaw / Pitch Angles (Degrees)")]
        [SerializeField] private float[] _stationYaws = new float[] { 0f, -90f, 187f, 90f };
        [SerializeField] private float[] _stationPitches = new float[] { 4.5f, 6f, 4.0f, 6f };

        [Header("Per-Station Tight Framing (FOV & Rig Position)")]
        [SerializeField] private float[] _stationFovs = new float[] { 39f, 46f, 40f, 48f };
        [SerializeField] private Vector3[] _stationLocalPositions = new Vector3[]
        {
            new Vector3(0.06f, 1.67f, -0.15f), // Anvil & Wall Prob Board (tight ft-2/ft-5 framing, d=2.15 to anvil)
            new Vector3(0f, 1.55f, 0f),        // Furnace
            new Vector3(-0.32f, 1.48f, -0.90f),// Dragon Eye Altar (tight ft-1 framing with right pillar + shop corner)
            new Vector3(0f, 1.55f, 0f)         // Vending & Ghost Merchant
        };

        [Header("Motion Settings")]
        [SerializeField] private float _turnSmoothSpeed = 9f;
        [SerializeField] private float _posSmoothSpeed = 9f;
        [SerializeField] private float _baseFov = 39f;
        [SerializeField] private float _frenzyFov = 42f;
        [SerializeField] private float _fovSmoothSpeed = 7f;

        private Camera _cam;
        private WorkshopStation _currentStation = WorkshopStation.AnvilAndProbBoard;
        private float _shakeTimeLeft;
        private float _shakeMagnitude;
        private bool _frenzyActive;

        public WorkshopStation CurrentStation => _currentStation;

        private void Awake()
        {
            _cam = GetComponentInChildren<Camera>();
            if (_cam == null) _cam = Camera.main;
            if (_stationLocalPositions != null && _stationLocalPositions.Length > 0)
            {
                transform.localPosition = _stationLocalPositions[0];
            }
            if (_cam != null)
            {
                _cam.fieldOfView = (_stationFovs != null && _stationFovs.Length > 0) ? _stationFovs[0] : _baseFov;
            }
        }

        public void SetStation(WorkshopStation station)
        {
            _currentStation = station;
        }

        public void TurnLeft()
        {
            int next = ((int)_currentStation + 3) % 4;
            _currentStation = (WorkshopStation)next;
        }

        public void TurnRight()
        {
            int next = ((int)_currentStation + 1) % 4;
            _currentStation = (WorkshopStation)next;
        }

        public void TriggerShake(float duration, float magnitude)
        {
            _shakeTimeLeft = Mathf.Max(_shakeTimeLeft, duration);
            _shakeMagnitude = Mathf.Max(_shakeMagnitude, magnitude);
        }

        public void SetFrenzyVisual(bool active)
        {
            _frenzyActive = active;
        }

        public float GetStationTargetFov(WorkshopStation station)
        {
            int idx = Mathf.Clamp((int)station, 0, 3);
            if (station == WorkshopStation.AnvilAndProbBoard && _frenzyActive)
            {
                return _frenzyFov;
            }
            if (_stationFovs != null && idx < _stationFovs.Length)
            {
                return _stationFovs[idx];
            }
            return _baseFov;
        }

        private void LateUpdate()
        {
            int idx = Mathf.Clamp((int)_currentStation, 0, 3);
            Quaternion targetRot = Quaternion.Euler(_stationPitches[idx], _stationYaws[idx], 0f);
            transform.localRotation = Quaternion.Slerp(transform.localRotation, targetRot, Time.deltaTime * _turnSmoothSpeed);

            Vector3 targetPos = (_stationLocalPositions != null && idx < _stationLocalPositions.Length)
                ? _stationLocalPositions[idx]
                : new Vector3(0.06f, 1.67f, -0.15f);

            if (_shakeTimeLeft > 0f)
            {
                _shakeTimeLeft -= Time.deltaTime;
                Vector3 offset = Random.insideUnitSphere * _shakeMagnitude;
                offset.z = 0f;
                transform.localPosition = targetPos + offset;
            }
            else
            {
                transform.localPosition = Vector3.Lerp(transform.localPosition, targetPos, Time.deltaTime * _posSmoothSpeed);
            }

            if (_cam != null)
            {
                float targetFov = GetStationTargetFov(_currentStation);
                _cam.fieldOfView = Mathf.Lerp(_cam.fieldOfView, targetFov, Time.deltaTime * _fovSmoothSpeed);
            }
        }
    }
}
