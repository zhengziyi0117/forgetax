using System;
using System.Collections;
using UnityEngine;
using ForgeTax.Core;

namespace ForgeTax.Workshop
{
    /// <summary>
    /// Coordinates v23 #2 + v24 #3: hit-frame-synced forging and 5-outcome presentation differentiation.
    /// - When FirstPersonHammerRig is equipped in PlayMode: drives first-person right-hand hammer swing
    ///   (windup -> apex -> cubic downswing -> exact impact frame -> 30-60ms hitstop -> damped recoil)
    ///   and triggers WorkshopCameraRig.TriggerForgeImpactKick(outcome) at the exact hit frame.
    /// - Otherwise / in EditMode Probes: falls back cleanly to AnvilSwordVisual for deterministic tests.
    /// </summary>
    public sealed class ForgeStrikeChoreographer : MonoBehaviour
    {
        private bool _strikePendingImpact;
        private Coroutine _strikeRoutine;
        private AnvilSwordVisual _activeVisual;
        private FirstPersonHammerRig _activeFpHammer;

        public bool IsStrikePendingImpact => _strikePendingImpact;

        private void OnDisable()
        {
            CancelPendingStrike();
        }

        public void CancelPendingStrike()
        {
            if (_strikeRoutine != null)
            {
                StopCoroutine(_strikeRoutine);
                _strikeRoutine = null;
            }
            _strikePendingImpact = false;
            if (_activeVisual != null)
            {
                _activeVisual.CancelPendingFormHold();
            }
            if (_activeFpHammer != null)
            {
                _activeFpHammer.CancelSwing();
            }
        }

        /// <summary>
        /// Backward-compatible overload (delegates to full v24 overload).
        /// </summary>
        public bool TriggerStrike(
            AnvilSwordVisual visual,
            bool isHoldRepeat,
            Func<StrikeOutcome?> onImpactExecute)
        {
            return TriggerStrike(visual, null, null, isHoldRepeat, onImpactExecute);
        }

        /// <summary>
        /// Triggers a forge strike. In PlayMode, defers onImpactExecute until the exact hammer impact frame
        /// (preferring FirstPersonHammerRig when equipped). In EditMode, invokes onImpactExecute immediately.
        /// </summary>
        public bool TriggerStrike(
            AnvilSwordVisual visual,
            FirstPersonHammerRig fpHammerRig,
            WorkshopCameraRig cameraRig,
            bool isHoldRepeat,
            Func<StrikeOutcome?> onImpactExecute)
        {
            if (onImpactExecute == null) return false;

            bool useFpHammer = fpHammerRig != null && fpHammerRig.IsEquipped;

            if (!Application.isPlaying || !isActiveAndEnabled || (visual == null && !useFpHammer))
            {
                StrikeOutcome? immediateOutcome = onImpactExecute();
                if (immediateOutcome.HasValue)
                {
                    if (useFpHammer)
                    {
                        fpHammerRig.ApplyImpactHitstop(immediateOutcome.Value);
                    }
                    if (visual != null)
                    {
                        visual.PlayHammerStrike(immediateOutcome.Value);
                    }
                    if (cameraRig != null)
                    {
                        cameraRig.TriggerForgeImpactKick(immediateOutcome.Value);
                    }
                }
                return immediateOutcome.HasValue;
            }

            if (_strikePendingImpact)
            {
                return false;
            }

            _activeVisual = visual;
            _activeFpHammer = fpHammerRig;
            _strikeRoutine = StartCoroutine(StrikeRoutine(visual, fpHammerRig, cameraRig, isHoldRepeat, onImpactExecute));
            return true;
        }

        private IEnumerator StrikeRoutine(
            AnvilSwordVisual visual,
            FirstPersonHammerRig fpHammerRig,
            WorkshopCameraRig cameraRig,
            bool isHoldRepeat,
            Func<StrikeOutcome?> onImpactExecute)
        {
            _strikePendingImpact = true;
            if (visual != null) visual.HoldFormUntilImpact();
            bool impactFired = false;
            bool useFpHammer = fpHammerRig != null && fpHammerRig.IsEquipped;

            try
            {
                Action handleImpact = () =>
                {
                    impactFired = true;
                    _strikePendingImpact = false;
                    StrikeOutcome? outcome = onImpactExecute();
                    if (outcome.HasValue)
                    {
                        if (useFpHammer) fpHammerRig.ApplyImpactHitstop(outcome.Value);
                        if (visual != null) visual.ApplyImpactFeedback(outcome.Value);
                        if (cameraRig != null) cameraRig.TriggerForgeImpactKick(outcome.Value);
                    }
                    else
                    {
                        if (visual != null) visual.CancelPendingFormHold();
                    }
                };

                if (useFpHammer)
                {
                    fpHammerRig.BeginChoreographedSwing(isHoldRepeat, handleImpact);
                }
                else
                {
                    visual.BeginChoreographedSwing(isHoldRepeat, handleImpact);
                }

                float safetyTimer = 0f;
                while (!impactFired && safetyTimer < 0.45f)
                {
                    safetyTimer += Time.deltaTime;
                    yield return null;
                }

                if (!impactFired)
                {
                    _strikePendingImpact = false;
                    if (visual != null) visual.CancelPendingFormHold();
                }
            }
            finally
            {
                _strikePendingImpact = false;
                _strikeRoutine = null;
            }
        }
    }
}
