using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ForgeTax.Workshop
{
    /// <summary>
    /// Directs the v23 #1 morning sword delivery sequence and its own runtime full-screen black fade Canvas
    /// (zero coupling to MinimalHudController.cs). Ensures the player clearly watches the 3 daily swords
    /// drop from the west-wall chute onto the Sword Rack on Day 1 start, Restart, and post-tribute mornings.
    /// </summary>
    public sealed class MorningDeliveryDirector : MonoBehaviour
    {
        private static readonly Vector3 DefaultChuteFocusWorld = new Vector3(-3.78f, 1.45f, -1.45f);

        private Canvas _fadeCanvas;
        private Image _fadeImage;
        private float _fadeAlpha;
        private Coroutine _dayStartRoutine;

        public bool IsDayStartRoutinePlaying => _dayStartRoutine != null;
        public float FadeAlpha => _fadeAlpha;
        public bool HasFadeOverlay => _fadeImage != null;

        private void OnDisable()
        {
            StopDayStartRoutine();
            SetFadeAlphaImmediate(0f);
        }

        private void OnDestroy()
        {
            if (_fadeCanvas != null)
            {
                if (Application.isPlaying) Destroy(_fadeCanvas.gameObject);
                else DestroyImmediate(_fadeCanvas.gameObject);
                _fadeCanvas = null;
                _fadeImage = null;
            }
        }

        public void EnsureFadeOverlay()
        {
            if (_fadeImage != null) return;

            var canvasGo = new GameObject("MorningDeliveryFadeCanvas");
            canvasGo.transform.SetParent(transform, false);

            _fadeCanvas = canvasGo.AddComponent<Canvas>();
            _fadeCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _fadeCanvas.sortingOrder = 500;

            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1600f, 720f);
            scaler.matchWidthOrHeight = 0.5f;

            var imgGo = new GameObject("BlackFadeOverlay");
            imgGo.transform.SetParent(canvasGo.transform, false);
            var rect = imgGo.AddComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            _fadeImage = imgGo.AddComponent<Image>();
            _fadeImage.color = new Color(0f, 0f, 0f, 0f);
            _fadeImage.raycastTarget = false;
            _fadeImage.gameObject.SetActive(false);
            _fadeAlpha = 0f;
        }

        public void SetFadeAlphaImmediate(float alpha)
        {
            EnsureFadeOverlay();
            _fadeAlpha = Mathf.Clamp01(alpha);
            if (_fadeImage != null)
            {
                _fadeImage.color = new Color(0f, 0f, 0f, _fadeAlpha);
                _fadeImage.gameObject.SetActive(_fadeAlpha > 0.001f);
            }
        }

        public IEnumerator FadeToBlack(float duration)
        {
            EnsureFadeOverlay();
            float dur = Mathf.Max(0.01f, duration);
            float start = _fadeAlpha;
            float elapsed = 0f;
            while (elapsed < dur)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / dur);
                SetFadeAlphaImmediate(Mathf.Lerp(start, 1f, t));
                yield return null;
            }
            SetFadeAlphaImmediate(1f);
        }

        public IEnumerator FadeFromBlack(float duration)
        {
            EnsureFadeOverlay();
            float dur = Mathf.Max(0.01f, duration);
            float start = _fadeAlpha;
            float elapsed = 0f;
            while (elapsed < dur)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / dur);
                SetFadeAlphaImmediate(Mathf.Lerp(start, 0f, t));
                yield return null;
            }
            SetFadeAlphaImmediate(0f);
        }

        /// <summary>
        /// Computes the west-wall delivery focus point (midpoint of ChuteExitPoint and rack slots, ~y=1.45)
        /// and turns the camera to frame it directly without moving player position.
        /// </summary>
        public void AimCameraAtChuteImmediate(WorkshopCameraRig cameraRig, SwordRackStation rackStation)
        {
            if (cameraRig == null) return;
            Vector3 focus = rackStation != null ? rackStation.GetDeliveryFocusWorldPoint() : DefaultChuteFocusWorld;
            cameraRig.ComputeYawPitchTo(focus, out float yaw, out float pitch);
            pitch = Mathf.Clamp(pitch, -6f, 8f);
            cameraRig.SetYawPitchImmediate(yaw, pitch);
        }

        /// <summary>
        /// Day 1 start or Restart: aims camera cleanly at the west-wall chute & sword rack, waits 0.30s,
        /// then plays the 3-sword morning delivery so the player sees every sword arrive.
        /// </summary>
        public void PlayDayStartDelivery(WorkshopCameraRig cameraRig, SwordRackStation rackStation, Action onCompleted = null)
        {
            StopDayStartRoutine();
            AimCameraAtChuteImmediate(cameraRig, rackStation);
            if (!Application.isPlaying || !isActiveAndEnabled || rackStation == null)
            {
                onCompleted?.Invoke();
                return;
            }
            _dayStartRoutine = StartCoroutine(DayStartDeliveryRoutine(cameraRig, rackStation, onCompleted));
        }

        private IEnumerator DayStartDeliveryRoutine(WorkshopCameraRig cameraRig, SwordRackStation rackStation, Action onCompleted)
        {
            try
            {
                yield return new WaitForSeconds(0.30f);
                if (rackStation != null)
                {
                    rackStation.PlayMorningDelivery(false, cameraRig, null);
                }
            }
            finally
            {
                _dayStartRoutine = null;
                onCompleted?.Invoke();
            }
        }

        /// <summary>
        /// Runs the post-tribute next-morning phase starting at t=2.15s:
        /// 1. 0.35s fade to full black (t=2.15..2.50)
        /// 2. At full black (t=2.50): settle next day & snap camera toward west-wall chute
        /// 3. 0.40s fade from black (t=2.50..2.90)
        /// 4. 0.10s beat (t=2.90..3.00)
        /// 5. Play 3-sword morning delivery (1.60s normal / 1.35s angry throw)
        /// 6. 0.50s settle pause so player sees the arrived swords; camera stays facing west wall
        /// </summary>
        public IEnumerator RunNextDayDeliveryPhase(
            WorkshopCameraRig cameraRig,
            SwordRackStation rackStation,
            bool triggerDelivery,
            bool angryThrow,
            Func<ICollection<int>> onBlackPeakSettle,
            Func<bool, int> onLaunchOverflow = null)
        {
            // 2.15 -> 2.50: Fade to full black
            yield return FadeToBlack(0.35f);

            // 2.50: Full black peak — settle day & snap camera to west-wall delivery chute
            ICollection<int> newSwordIds = onBlackPeakSettle != null ? onBlackPeakSettle() : null;
            if (triggerDelivery)
            {
                AimCameraAtChuteImmediate(cameraRig, rackStation);
            }

            // 2.50 -> 2.90: Fade from black
            yield return FadeFromBlack(0.40f);

            if (!triggerDelivery || rackStation == null)
            {
                yield break;
            }

            // 2.90 -> 3.00: Brief beat so player reads the west-wall chute before hatch opens
            yield return new WaitForSeconds(0.10f);

            // 3.00 -> 4.60: Play morning delivery (normal 1.60s or angry throw 1.35s), including overflow swords to floor
            int overflowCount = onLaunchOverflow != null ? onLaunchOverflow(angryThrow) : 0;
            rackStation.PlayMorningDelivery(angryThrow, cameraRig, newSwordIds, overflowCount);
            float safetyTimeout = angryThrow ? 1.8f : 2.1f;
            float waited = 0f;
            while (rackStation.IsDeliveryPlaying && waited < safetyTimeout)
            {
                waited += Time.deltaTime;
                yield return null;
            }

            // 4.60 -> 5.10: 0.50s settle pause to see the landed swords cleanly
            yield return new WaitForSeconds(0.50f);
        }

        public void StopDayStartRoutine()
        {
            if (_dayStartRoutine != null)
            {
                StopCoroutine(_dayStartRoutine);
                _dayStartRoutine = null;
            }
        }

        public void AbortImmediate(SwordRackStation rackStation)
        {
            StopDayStartRoutine();
            SetFadeAlphaImmediate(0f);
            if (rackStation != null)
            {
                rackStation.FinishDeliveryImmediate();
            }
        }
    }
}
