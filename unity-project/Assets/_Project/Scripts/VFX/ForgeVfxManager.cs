using UnityEngine;
using ForgeTax.Core;
using ForgeTax.Workshop;

namespace ForgeTax.VFX
{
    /// <summary>
    /// Self-contained forging hit VFX + tactile feedback. Auto-spawns at runtime
    /// (zero missing-script risk). Wire with one-liners from ForgeGameController:
    /// <code>
    /// ForgeVfxManager.Instance.PlayHammerStrike(hitPos, res.Outcome, level);
    /// ForgeVfxManager.Instance.PlayImpactFeel(res.Outcome);
    /// </code>
    /// Repo outcome enum is <see cref="StrikeOutcome"/> (Destroy/Damage/Maintain/Success/GreatSuccess).
    /// </summary>
    public sealed class ForgeVfxManager : MonoBehaviour
    {
        public static ForgeVfxManager Instance { get; private set; }

        [Header("Optional scene hooks")]
        public Transform anvilHitAnchor;
        public Light impactFlashLight;
        public Renderer[] flashTargets;

        [Header("Anvil plane (collision bounce height)")]
        [SerializeField] private float _anvilHeight = 1.22f;

        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        private ParticleSystem _sparks;
        private ParticleSystem _smoke;
        private ParticleSystem _motes;
        private ParticleSystem _ring;
        private Transform _anvilBouncePlane;
        private Transform _cachedHitTransform;
        private MaterialPropertyBlock _flashMpb;
        private Coroutine _fallbackShakeRoutine;
        private Vector3 _fallbackShakeOrigin;
        private float _flashTimer;
        private float _flashPeak;
        private Color _flashColor = Color.white;
        private Color _impactFlashOriginalColor = Color.white;
        private bool _impactFlashColorSaved;
        private WorkshopCameraRig _cameraRig;
        private Light _runtimeFlash;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoBootstrap()
        {
            if (FindObjectOfType<ForgeVfxManager>() != null) return;
            var go = new GameObject("[ForgeVfxManager]");
            go.AddComponent<ForgeVfxManager>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            _flashMpb = new MaterialPropertyBlock();
            ForgeVfxAssets.Init();
            BuildSystems();
            ResolveSceneHooks();
            ForgeVfxSceneHook.EnsureAmbientControllers();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void ResolveSceneHooks()
        {
            if (anvilHitAnchor == null)
            {
                var anvil = GameObject.Find("Station0_Anvil") ?? GameObject.Find("Anvil");
                if (anvil != null) anvilHitAnchor = anvil.transform;
            }

            _cameraRig = FindObjectOfType<WorkshopCameraRig>();

            if (impactFlashLight == null)
            {
                var existing = GameObject.Find("Sword_GlowLight");
                if (existing != null) impactFlashLight = existing.GetComponent<Light>();
            }

            if (_runtimeFlash == null)
            {
                var flashGo = new GameObject("Vfx_ImpactFlash");
                flashGo.transform.SetParent(transform, false);
                _runtimeFlash = flashGo.AddComponent<Light>();
                _runtimeFlash.type = LightType.Point;
                _runtimeFlash.range = 3.2f;
                _runtimeFlash.intensity = 0f;
                _runtimeFlash.shadows = LightShadows.None;
            }

            if (_cachedHitTransform == null)
            {
                var sparks = GameObject.Find("AnvilSparks");
                if (sparks != null) _cachedHitTransform = sparks.transform;
                else
                {
                    var sword = GameObject.Find("Sword");
                    if (sword != null) _cachedHitTransform = sword.transform;
                }
            }
        }

        private void BuildSystems()
        {
            var planeGo = new GameObject("Vfx_AnvilBouncePlane");
            planeGo.transform.SetParent(transform, false);
            planeGo.transform.position = new Vector3(-0.72f, _anvilHeight, 2.48f);
            planeGo.transform.rotation = Quaternion.identity; // +Y normal faces up
            _anvilBouncePlane = planeGo.transform;

            _sparks = ForgeParticleBuilder.CreateSparks("Vfx_MoltenSparks", transform, stretched: true, bouncePlane: _anvilBouncePlane);
            _smoke = ForgeParticleBuilder.CreateSmoke("Vfx_ImpactSmoke", transform);
            _motes = ForgeParticleBuilder.CreateMotes("Vfx_RisingMotes", transform);
            _ring = BuildRingPulse();
        }

        private ParticleSystem BuildRingPulse()
        {
            var go = new GameObject("Vfx_ImpactRing");
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            var renderer = go.GetComponent<ParticleSystemRenderer>();

            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 0.45f;
            main.startLifetime = 0.4f;
            main.startSpeed = 0f;
            main.startSize = 0.15f;
            main.startColor = Color.white;
            main.gravityModifier = 0f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 8;

            var emission = ps.emission;
            emission.rateOverTime = 0f;

            var shape = ps.shape;
            shape.enabled = false;

            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.4f, 1f, 3.2f));

            var col = ps.colorOverLifetime;
            col.enabled = true;
            Gradient g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0.85f, 0f), new GradientAlphaKey(0f, 1f) });
            col.color = g;

            renderer.renderMode = ParticleSystemRenderMode.HorizontalBillboard;
            renderer.sharedMaterial = ForgeVfxAssets.AdditiveParticle;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return ps;
        }

        /// <summary>
        /// Crisp directional molten sparks + outcome-specific burst language.
        /// </summary>
        public void PlayHammerStrike(Vector3 hitPos, StrikeOutcome outcome, int enhanceLevel)
        {
            if (hitPos == Vector3.zero && anvilHitAnchor != null)
                hitPos = anvilHitAnchor.position + Vector3.up * 1.26f;

            // Keep bounce plane near anvil top.
            if (hitPos.y < _anvilHeight)
                hitPos.y = _anvilHeight + 0.02f;

            var spec = ForgeVfxOutcomeSpec.For(outcome).ScaledByEnhance(enhanceLevel);
            EmitSparks(hitPos, spec, outcome);
            EmitSmoke(hitPos, spec);
            if (spec.RisingMotes) EmitMotes(hitPos, spec);
            if (spec.RingPulse) EmitRing(hitPos, spec);
            PulseFlash(hitPos, spec);
        }

        /// <summary>
        /// Micro camera shake (uses WorkshopCameraRig when present — respects look yaw/pitch)
        /// plus brief glow pulse on impact light / flash targets.
        /// </summary>
        public void PlayImpactFeel(StrikeOutcome outcome)
        {
            var spec = ForgeVfxOutcomeSpec.For(outcome);
            if (_cameraRig == null) _cameraRig = FindObjectOfType<WorkshopCameraRig>();
            if (_cameraRig != null)
                _cameraRig.TriggerShake(spec.ShakeMagnitude, spec.ShakeDuration);
            else if (Camera.main != null)
            {
                // Fallback: brief trauma on main camera without drifting origin on overlapping hits.
                Transform camT = Camera.main.transform;
                if (_fallbackShakeRoutine != null)
                {
                    StopCoroutine(_fallbackShakeRoutine);
                    camT.localPosition = _fallbackShakeOrigin;
                }
                else
                {
                    _fallbackShakeOrigin = camT.localPosition;
                }
                _fallbackShakeRoutine = StartCoroutine(FallbackShake(camT, _fallbackShakeOrigin, spec.ShakeMagnitude, spec.ShakeDuration));
            }

            _flashTimer = spec.ShakeDuration * 0.85f;
            _flashPeak = spec.FlashIntensity;
            _flashColor = spec.Flash;
        }

        private void EmitSparks(Vector3 hitPos, ForgeVfxOutcomeSpec spec, StrikeOutcome outcome)
        {
            if (_sparks == null) return;
            _sparks.transform.position = hitPos;
            // Damage feels downward; Success/Great spray upward-forward; Destroy radial.
            Vector3 dir = outcome == StrikeOutcome.Damage
                ? new Vector3(0f, -0.35f, 0.2f)
                : (outcome == StrikeOutcome.Destroy || outcome == StrikeOutcome.PendingShatter
                    ? Vector3.up
                    : new Vector3(0f, 0.65f, 0.35f));
            _sparks.transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);

            var main = _sparks.main;
            main.startSpeed = new ParticleSystem.MinMaxCurve(
                outcome == StrikeOutcome.GreatSuccess ? 2.2f : 1.1f,
                outcome == StrikeOutcome.GreatSuccess ? 5.2f : 3.4f);
            main.gravityModifier = outcome == StrikeOutcome.Damage ? 1.8f : 1.25f;

            ForgeParticleBuilder.ApplySparkGradient(_sparks, spec.SparkHot, spec.SparkMid, spec.SparkCool);

            var shape = _sparks.shape;
            shape.angle = spec.ShatterBurst ? 55f : 32f;

            _sparks.Emit(spec.SparkCount);
        }

        private void EmitSmoke(Vector3 hitPos, ForgeVfxOutcomeSpec spec)
        {
            if (_smoke == null || spec.Smoke.a < 0.05f) return;
            _smoke.transform.position = hitPos + Vector3.up * 0.02f;
            var main = _smoke.main;
            main.startColor = spec.Smoke;
            int count = spec.ShatterBurst ? 10 : 4;
            if (spec.Smoke.a > 0.4f) _smoke.Emit(count);
            else if (spec.Smoke.a > 0.2f) _smoke.Emit(2);
        }

        private void EmitMotes(Vector3 hitPos, ForgeVfxOutcomeSpec spec)
        {
            if (_motes == null) return;
            _motes.transform.position = hitPos;
            _motes.transform.rotation = Quaternion.LookRotation(Vector3.up);
            ForgeParticleBuilder.ApplySparkGradient(_motes, spec.SparkCool, spec.SparkMid, spec.SparkHot);
            _motes.Emit(spec.MoteCount);
        }

        private void EmitRing(Vector3 hitPos, ForgeVfxOutcomeSpec spec)
        {
            if (_ring == null) return;
            _ring.transform.position = hitPos + Vector3.up * 0.01f;
            var main = _ring.main;
            main.startColor = spec.Ring;
            _ring.Emit(1);
        }

        private void PulseFlash(Vector3 hitPos, ForgeVfxOutcomeSpec spec)
        {
            if (_runtimeFlash != null)
            {
                _runtimeFlash.transform.position = hitPos + Vector3.up * 0.15f;
                _runtimeFlash.color = spec.Flash;
                _runtimeFlash.intensity = spec.FlashIntensity;
            }
            if (impactFlashLight != null)
            {
                // Remember the pre-flash color once per flash so it can be restored when the flash ends.
                if (!_impactFlashColorSaved)
                {
                    _impactFlashOriginalColor = impactFlashLight.color;
                    _impactFlashColorSaved = true;
                }
                impactFlashLight.color = Color.Lerp(_impactFlashOriginalColor, spec.Flash, 0.65f);
            }
            _flashTimer = Mathf.Max(_flashTimer, 0.12f);
            _flashPeak = Mathf.Max(_flashPeak, spec.FlashIntensity);
            _flashColor = spec.Flash;

            if (flashTargets != null)
            {
                if (_flashMpb == null) _flashMpb = new MaterialPropertyBlock();
                for (int i = 0; i < flashTargets.Length; i++)
                {
                    Renderer r = flashTargets[i];
                    if (r == null) continue;
                    Material shared = r.sharedMaterial;
                    if (shared == null || !shared.HasProperty(EmissionColorId)) continue;
                    shared.EnableKeyword("_EMISSION");
                    r.GetPropertyBlock(_flashMpb);
                    _flashMpb.SetColor(EmissionColorId, spec.Flash * spec.FlashIntensity * 0.35f);
                    r.SetPropertyBlock(_flashMpb);
                }
            }
        }

        private void Update()
        {
            if (_flashTimer > 0f)
            {
                _flashTimer -= Time.deltaTime;
                float t = Mathf.Clamp01(_flashTimer / 0.12f);
                float intensity = _flashPeak * t * t;
                if (_runtimeFlash != null)
                {
                    _runtimeFlash.color = _flashColor;
                    _runtimeFlash.intensity = intensity;
                }
            }
            else
            {
                if (_runtimeFlash != null && _runtimeFlash.intensity > 0.01f)
                {
                    _runtimeFlash.intensity = Mathf.MoveTowards(_runtimeFlash.intensity, 0f, Time.deltaTime * 8f);
                }
                RestoreImpactFlashColor();
            }
        }

        private void RestoreImpactFlashColor()
        {
            if (!_impactFlashColorSaved) return;
            if (impactFlashLight != null) impactFlashLight.color = _impactFlashOriginalColor;
            if (flashTargets != null)
            {
                for (int i = 0; i < flashTargets.Length; i++)
                {
                    if (flashTargets[i] != null) flashTargets[i].SetPropertyBlock(null);
                }
            }
            _impactFlashColorSaved = false;
        }

        private void OnDisable()
        {
            RestoreImpactFlashColor();
        }

        private System.Collections.IEnumerator FallbackShake(Transform cam, Vector3 origin, float mag, float dur)
        {
            float t = 0f;
            while (t < dur)
            {
                if (cam == null) break;
                t += Time.deltaTime;
                float damp = 1f - (t / dur);
                cam.localPosition = origin + Random.insideUnitSphere * (mag * damp);
                yield return null;
            }
            if (cam != null) cam.localPosition = origin;
            _fallbackShakeRoutine = null;
        }

        /// <summary>Default anvil strike point used when callers pass Vector3.zero.</summary>
        public Vector3 DefaultHitPosition
        {
            get
            {
                if (_cachedHitTransform != null)
                {
                    return _cachedHitTransform.name == "Sword"
                        ? _cachedHitTransform.position + Vector3.up * 0.02f
                        : _cachedHitTransform.position;
                }
                return new Vector3(-0.72f, 1.26f, 2.48f);
            }
        }
    }

    /// <summary>Attaches ambient furnace / relic / tribute / sword-heat VFX without scene edits.</summary>
    internal static class ForgeVfxSceneHook
    {
        public static void EnsureAmbientControllers()
        {
            TryAdd<FurnaceVfxController>("Station1_Furnace", "Furnace");
            TryAdd<TributeVfxController>("Station2_DragonAltarAndBell", "TributeBell", "DragonBars");
            TryAddOnAnvilSword();
            TryAddRelicAura();
        }

        private static void TryAdd<T>(params string[] names) where T : Component
        {
            if (Object.FindObjectOfType<T>() != null) return;
            for (int i = 0; i < names.Length; i++)
            {
                var go = GameObject.Find(names[i]);
                if (go == null) continue;
                if (go.GetComponent<T>() == null) go.AddComponent<T>();
                return;
            }
        }

        private static void TryAddOnAnvilSword()
        {
            if (Object.FindObjectOfType<SwordHeatVfx>() != null) return;
            var visual = Object.FindObjectOfType<AnvilSwordVisual>();
            if (visual != null && visual.GetComponent<SwordHeatVfx>() == null)
                visual.gameObject.AddComponent<SwordHeatVfx>();
        }

        private static void TryAddRelicAura()
        {
            if (Object.FindObjectOfType<RelicAuraVfx>() != null) return;
            var shelf = GameObject.Find("Station_StarterRelicTable");
            if (shelf != null)
            {
                shelf.AddComponent<RelicAuraVfx>();
                return;
            }
            var key = GameObject.Find("RelicShelf_WarmKeyLight");
            if (key != null && key.transform.parent != null)
                key.transform.parent.gameObject.AddComponent<RelicAuraVfx>();
        }
    }
}
