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
    /// Smooth 16:9 first-person camera rig rotating cleanly between the 4 ForgeTax workshop stations,
    /// with subtle hammer-strike screen shake and Frenzy FOV punch.
    /// </summary>
    public sealed class WorkshopCameraRig : MonoBehaviour
    {
        [Header("Station Yaw Angles (Degrees)")]
        [SerializeField] private float[] _stationYaws = new float[] { 0f, -90f, 180f, 90f };
        [SerializeField] private float[] _stationPitches = new float[] { 12f, 6f, 8f, 6f };

        [Header("Motion Settings")]
        [SerializeField] private float _turnSmoothSpeed = 9f;
        [SerializeField] private float _baseFov = 58f;
        [SerializeField] private float _frenzyFov = 65f;
        [SerializeField] private float _fovSmoothSpeed = 7f;

        private Camera _cam;
        private WorkshopStation _currentStation = WorkshopStation.AnvilAndProbBoard;
        private float _shakeTimeLeft;
        private float _shakeMagnitude;
        private bool _frenzyActive;
        private Vector3 _baseLocalPos;

        public WorkshopStation CurrentStation => _currentStation;

        private void Awake()
        {
            _cam = GetComponentInChildren<Camera>();
            if (_cam == null) _cam = Camera.main;
            _baseLocalPos = transform.localPosition;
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

        private void LateUpdate()
        {
            int idx = Mathf.Clamp((int)_currentStation, 0, 3);
            Quaternion targetRot = Quaternion.Euler(_stationPitches[idx], _stationYaws[idx], 0f);
            transform.localRotation = Quaternion.Slerp(transform.localRotation, targetRot, Time.deltaTime * _turnSmoothSpeed);

            if (_shakeTimeLeft > 0f)
            {
                _shakeTimeLeft -= Time.deltaTime;
                Vector3 offset = Random.insideUnitSphere * _shakeMagnitude;
                offset.z = 0f;
                transform.localPosition = _baseLocalPos + offset;
            }
            else
            {
                transform.localPosition = Vector3.Lerp(transform.localPosition, _baseLocalPos, Time.deltaTime * 16f);
            }

            if (_cam != null)
            {
                float targetFov = _frenzyActive ? _frenzyFov : _baseFov;
                _cam.fieldOfView = Mathf.Lerp(_cam.fieldOfView, targetFov, Time.deltaTime * _fovSmoothSpeed);
            }
        }
    }
}
