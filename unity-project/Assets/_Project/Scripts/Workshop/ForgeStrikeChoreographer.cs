using System;
using System.Collections;
using UnityEngine;
using ForgeTax.Core;

namespace ForgeTax.Workshop
{
    /// <summary>
    /// Coordinates v23 #2: hit-frame-synced forging and 5-outcome presentation differentiation.
    /// - In PlayMode: winds up the hammer (0.10s / 0.07s on hold-repeat) -> 0.02s apex -> 0.06s downswing ->
    ///   executes StrikeSword() and releases form swap, VFX, SFX, and hitstop at the EXACT hammer impact frame!
    /// - In EditMode / Headless Probes: executes synchronously so deterministic tests remain instant and exact.
    /// </summary>
    public sealed class ForgeStrikeChoreographer : MonoBehaviour
    {
        private bool _strikePendingImpact;
        private Coroutine _strikeRoutine;
        private AnvilSwordVisual _activeVisual;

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
        }

        /// <summary>
        /// Triggers a forge strike. In PlayMode, defers onImpactExecute until the exact hammer impact frame.
        /// In EditMode, invokes onImpactExecute immediately.
        /// </summary>
        public bool TriggerStrike(
            AnvilSwordVisual visual,
            bool isHoldRepeat,
            Func<StrikeOutcome?> onImpactExecute)
        {
            if (onImpactExecute == null) return false;

            if (!Application.isPlaying || !isActiveAndEnabled || visual == null)
            {
                StrikeOutcome? immediateOutcome = onImpactExecute();
                if (immediateOutcome.HasValue && visual != null)
                {
                    visual.PlayHammerStrike(immediateOutcome.Value);
                }
                return immediateOutcome.HasValue;
            }

            if (_strikePendingImpact)
            {
                return false;
            }

            _activeVisual = visual;
            _strikeRoutine = StartCoroutine(StrikeRoutine(visual, isHoldRepeat, onImpactExecute));
            return true;
        }

        private IEnumerator StrikeRoutine(
            AnvilSwordVisual visual,
            bool isHoldRepeat,
            Func<StrikeOutcome?> onImpactExecute)
        {
            _strikePendingImpact = true;
            visual.HoldFormUntilImpact();
            bool impactFired = false;

            try
            {
                visual.BeginChoreographedSwing(isHoldRepeat, () =>
                {
                    impactFired = true;
                    _strikePendingImpact = false;
                    StrikeOutcome? outcome = onImpactExecute();
                    if (outcome.HasValue)
                    {
                        visual.ApplyImpactFeedback(outcome.Value);
                    }
                    else
                    {
                        visual.CancelPendingFormHold();
                    }
                });

                float safetyTimer = 0f;
                while (!impactFired && safetyTimer < 0.45f)
                {
                    safetyTimer += Time.deltaTime;
                    yield return null;
                }

                if (!impactFired)
                {
                    _strikePendingImpact = false;
                    visual.CancelPendingFormHold();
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
