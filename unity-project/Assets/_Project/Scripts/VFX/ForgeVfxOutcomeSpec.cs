using UnityEngine;
using ForgeTax.Core;

namespace ForgeTax.VFX
{
    /// <summary>
    /// Per-strike visual language matching Steam ForgeTax outcome colors.
    /// Note: repo enum is <see cref="StrikeOutcome"/> (not "ForgeOutcome").
    /// </summary>
    public readonly struct ForgeVfxOutcomeSpec
    {
        public readonly Color SparkHot;
        public readonly Color SparkMid;
        public readonly Color SparkCool;
        public readonly Color Smoke;
        public readonly Color Flash;
        public readonly Color Ring;
        public readonly int SparkCount;
        public readonly int MoteCount;
        public readonly float ShakeMagnitude;
        public readonly float ShakeDuration;
        public readonly float FlashIntensity;
        public readonly bool RisingMotes;
        public readonly bool ShatterBurst;
        public readonly bool RingPulse;

        public ForgeVfxOutcomeSpec(
            Color sparkHot, Color sparkMid, Color sparkCool, Color smoke, Color flash, Color ring,
            int sparkCount, int moteCount, float shakeMag, float shakeDur, float flashIntensity,
            bool risingMotes, bool shatterBurst, bool ringPulse)
        {
            SparkHot = sparkHot;
            SparkMid = sparkMid;
            SparkCool = sparkCool;
            Smoke = smoke;
            Flash = flash;
            Ring = ring;
            SparkCount = sparkCount;
            MoteCount = moteCount;
            ShakeMagnitude = shakeMag;
            ShakeDuration = shakeDur;
            FlashIntensity = flashIntensity;
            RisingMotes = risingMotes;
            ShatterBurst = shatterBurst;
            RingPulse = ringPulse;
        }

        public static ForgeVfxOutcomeSpec For(StrikeOutcome outcome)
        {
            switch (outcome)
            {
                case StrikeOutcome.Destroy:
                case StrikeOutcome.PendingShatter:
                    // Violent red-crimson shatter + dark smoke + sharp red flash
                    return new ForgeVfxOutcomeSpec(
                        sparkHot: new Color(1.00f, 0.92f, 0.85f),
                        sparkMid: new Color(1.00f, 0.22f, 0.12f),
                        sparkCool: new Color(0.55f, 0.02f, 0.04f),
                        smoke: new Color(0.12f, 0.05f, 0.05f, 0.75f),
                        flash: new Color(1.00f, 0.18f, 0.10f),
                        ring: new Color(0.85f, 0.08f, 0.06f, 0.9f),
                        sparkCount: 48, moteCount: 10,
                        shakeMag: 0.12f, shakeDur: 0.18f, flashIntensity: 2.4f,
                        risingMotes: false, shatterBurst: true, ringPulse: true);

                case StrikeOutcome.Damage:
                    // Dull orange chip sparks + brief smoke + downward recoil feel
                    return new ForgeVfxOutcomeSpec(
                        sparkHot: new Color(1.00f, 0.70f, 0.35f),
                        sparkMid: new Color(0.92f, 0.42f, 0.12f),
                        sparkCool: new Color(0.45f, 0.14f, 0.05f),
                        smoke: new Color(0.22f, 0.14f, 0.10f, 0.55f),
                        flash: new Color(1.00f, 0.48f, 0.18f),
                        ring: new Color(0.75f, 0.35f, 0.12f, 0.5f),
                        sparkCount: 18, moteCount: 4,
                        shakeMag: 0.05f, shakeDur: 0.12f, flashIntensity: 1.1f,
                        risingMotes: false, shatterBurst: false, ringPulse: false);

                case StrikeOutcome.Maintain:
                    // Muted warm-green/amber ring pulse + light sparks
                    return new ForgeVfxOutcomeSpec(
                        sparkHot: new Color(0.95f, 0.92f, 0.55f),
                        sparkMid: new Color(0.55f, 0.78f, 0.32f),
                        sparkCool: new Color(0.35f, 0.48f, 0.18f),
                        smoke: new Color(0.18f, 0.20f, 0.12f, 0.25f),
                        flash: new Color(0.72f, 0.85f, 0.40f),
                        ring: new Color(0.62f, 0.82f, 0.38f, 0.85f),
                        sparkCount: 12, moteCount: 6,
                        shakeMag: 0.022f, shakeDur: 0.09f, flashIntensity: 0.7f,
                        risingMotes: false, shatterBurst: false, ringPulse: true);

                case StrikeOutcome.Success:
                    // Bright cyan-gold directional spark shower + rising golden motes + crisp ring
                    return new ForgeVfxOutcomeSpec(
                        sparkHot: new Color(0.95f, 1.00f, 1.00f),
                        sparkMid: new Color(0.35f, 0.88f, 1.00f),
                        sparkCool: new Color(1.00f, 0.78f, 0.28f),
                        smoke: new Color(0.20f, 0.28f, 0.32f, 0.30f),
                        flash: new Color(0.55f, 0.92f, 1.00f),
                        ring: new Color(0.45f, 0.90f, 1.00f, 0.9f),
                        sparkCount: 28, moteCount: 14,
                        shakeMag: 0.04f, shakeDur: 0.11f, flashIntensity: 1.5f,
                        risingMotes: true, shatterBurst: false, ringPulse: true);

                case StrikeOutcome.GreatSuccess:
                    // Dramatic purple-gold radial burst + dense spark fountain + warm bloom ring
                    return new ForgeVfxOutcomeSpec(
                        sparkHot: new Color(1.00f, 0.95f, 1.00f),
                        sparkMid: new Color(0.82f, 0.35f, 1.00f),
                        sparkCool: new Color(1.00f, 0.78f, 0.22f),
                        smoke: new Color(0.28f, 0.12f, 0.32f, 0.35f),
                        flash: new Color(0.92f, 0.55f, 1.00f),
                        ring: new Color(1.00f, 0.82f, 0.35f, 0.95f),
                        sparkCount: 56, moteCount: 22,
                        shakeMag: 0.085f, shakeDur: 0.16f, flashIntensity: 2.2f,
                        risingMotes: true, shatterBurst: true, ringPulse: true);

                default:
                    return For(StrikeOutcome.Maintain);
            }
        }

        /// <summary>Scales emit counts by enhance/sword level without exploding particle budget.</summary>
        public ForgeVfxOutcomeSpec ScaledByEnhance(int enhanceLevel)
        {
            float t = 1f + Mathf.Clamp(enhanceLevel, 0, 30) * 0.018f;
            return new ForgeVfxOutcomeSpec(
                SparkHot, SparkMid, SparkCool, Smoke, Flash, Ring,
                Mathf.RoundToInt(SparkCount * t),
                Mathf.RoundToInt(MoteCount * t),
                ShakeMagnitude * (0.92f + t * 0.08f),
                ShakeDuration,
                FlashIntensity * (0.9f + t * 0.1f),
                RisingMotes, ShatterBurst, RingPulse);
        }
    }
}
