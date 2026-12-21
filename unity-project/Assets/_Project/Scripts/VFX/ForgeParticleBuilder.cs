using System.Collections.Generic;
using UnityEngine;

namespace ForgeTax.VFX
{
    /// <summary>Runtime ParticleSystem construction for URP/WebGL2 (no prefab dependency).</summary>
    public static class ForgeParticleBuilder
    {
        private static readonly Dictionary<int, Gradient> GradientCache = new Dictionary<int, Gradient>(16);

        public static ParticleSystem CreateSparks(string name, Transform parent, bool stretched, Transform bouncePlane = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            var renderer = go.GetComponent<ParticleSystemRenderer>();

            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 0.6f;
            main.startLifetime = 0.55f;
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 3.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.02f, 0.055f);
            main.startColor = Color.white;
            main.gravityModifier = 1.35f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 128;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;

            var emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = 0f;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 38f;
            shape.radius = 0.04f;

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.speedModifier = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0.15f));

            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0.05f));

            var col = ps.colorOverLifetime;
            col.enabled = true;

            var sol = ps.limitVelocityOverLifetime;
            sol.enabled = true;
            sol.dampen = 0.35f;
            sol.limit = 4.5f;

            var collision = ps.collision;
            if (bouncePlane != null)
            {
                collision.enabled = true;
                collision.type = ParticleSystemCollisionType.Planes;
                collision.SetPlane(0, bouncePlane);
                collision.dampen = 0.45f;
                collision.bounce = 0.28f;
                collision.lifetimeLoss = 0.35f;
                collision.sendCollisionMessages = false;
            }
            else
            {
                collision.enabled = true;
                collision.type = ParticleSystemCollisionType.World;
                collision.mode = ParticleSystemCollisionMode.Collision3D;
                collision.quality = ParticleSystemCollisionQuality.Low;
                collision.maxCollisionShapes = 4;
                collision.dampen = 0.45f;
                collision.bounce = 0.28f;
                collision.lifetimeLoss = 0.35f;
                collision.collidesWith = ~0;
                collision.enableDynamicColliders = false;
                collision.sendCollisionMessages = false;
            }

            if (stretched)
            {
                renderer.renderMode = ParticleSystemRenderMode.Stretch;
                renderer.lengthScale = 2.8f;
                renderer.velocityScale = 0.12f;
                renderer.cameraVelocityScale = 0f;
                renderer.sharedMaterial = ForgeVfxAssets.SparkStreakParticle;
            }
            else
            {
                renderer.renderMode = ParticleSystemRenderMode.Billboard;
                renderer.sharedMaterial = ForgeVfxAssets.AdditiveParticle;
            }

            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return ps;
        }

        public static ParticleSystem CreateSmoke(string name, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            var renderer = go.GetComponent<ParticleSystemRenderer>();

            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 0.8f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.9f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.15f, 0.55f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.22f);
            main.startColor = new Color(0.2f, 0.15f, 0.12f, 0.55f);
            main.gravityModifier = -0.15f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 48;

            var emission = ps.emission;
            emission.rateOverTime = 0f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Hemisphere;
            shape.radius = 0.08f;

            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 1.8f));

            var col = ps.colorOverLifetime;
            col.enabled = true;
            Gradient g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.gray, 1f) },
                new[] { new GradientAlphaKey(0.55f, 0f), new GradientAlphaKey(0f, 1f) });
            col.color = g;

            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.sharedMaterial = ForgeVfxAssets.AlphaParticle;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return ps;
        }

        public static ParticleSystem CreateMotes(string name, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            var renderer = go.GetComponent<ParticleSystemRenderer>();

            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 1.1f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.7f, 1.4f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.25f, 0.85f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.015f, 0.04f);
            main.gravityModifier = -0.35f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 64;

            var emission = ps.emission;
            emission.rateOverTime = 0f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 25f;
            shape.radius = 0.05f;

            var col = ps.colorOverLifetime;
            col.enabled = true;

            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.sharedMaterial = ForgeVfxAssets.AdditiveParticle;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return ps;
        }

        public static ParticleSystem CreateLoopingEmbers(string name, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            var renderer = go.GetComponent<ParticleSystemRenderer>();

            var main = ps.main;
            main.playOnAwake = true;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2.8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.15f, 0.45f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.012f, 0.035f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1f, 0.85f, 0.35f),
                new Color(1f, 0.35f, 0.08f));
            main.gravityModifier = -0.22f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 40;

            var emission = ps.emission;
            emission.rateOverTime = 8f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(0.55f, 0.08f, 0.4f);

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.35f;
            noise.frequency = 0.4f;
            noise.scrollSpeed = 0.25f;
            noise.quality = ParticleSystemNoiseQuality.Medium;

            var col = ps.colorOverLifetime;
            col.enabled = true;
            Gradient g = new Gradient();
            g.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(1f, 0.95f, 0.7f), 0f),
                    new GradientColorKey(new Color(1f, 0.4f, 0.1f), 0.55f),
                    new GradientColorKey(new Color(0.4f, 0.05f, 0.02f), 1f)
                },
                new[]
                {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(1f, 0.15f),
                    new GradientAlphaKey(0f, 1f)
                });
            col.color = g;

            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.sharedMaterial = ForgeVfxAssets.AdditiveParticle;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return ps;
        }

        public static ParticleSystem CreateDustAura(string name, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            var renderer = go.GetComponent<ParticleSystemRenderer>();

            var main = ps.main;
            main.playOnAwake = true;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.2f, 4.0f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.02f, 0.08f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.01f, 0.028f);
            main.startColor = new Color(1f, 0.88f, 0.45f, 0.65f);
            main.gravityModifier = -0.05f;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.maxParticles = 36;

            var emission = ps.emission;
            emission.rateOverTime = 5f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.22f;

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.2f;
            noise.frequency = 0.25f;

            var col = ps.colorOverLifetime;
            col.enabled = true;
            Gradient g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(new Color(1f, 0.92f, 0.55f), 0f), new GradientColorKey(new Color(0.7f, 0.45f, 1f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.7f, 0.3f), new GradientAlphaKey(0f, 1f) });
            col.color = g;

            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.sharedMaterial = ForgeVfxAssets.AdditiveParticle;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return ps;
        }

        public static void ApplySparkGradient(ParticleSystem ps, Color hot, Color mid, Color cool)
        {
            var col = ps.colorOverLifetime;
            col.enabled = true;
            unchecked
            {
                int key = ((Color32)hot).GetHashCode();
                key = key * 397 ^ ((Color32)mid).GetHashCode();
                key = key * 397 ^ ((Color32)cool).GetHashCode();
                if (!GradientCache.TryGetValue(key, out Gradient cached))
                {
                    cached = new Gradient();
                    cached.SetKeys(
                        new[]
                        {
                            new GradientColorKey(hot, 0f),
                            new GradientColorKey(mid, 0.35f),
                            new GradientColorKey(cool, 1f)
                        },
                        new[]
                        {
                            new GradientAlphaKey(1f, 0f),
                            new GradientAlphaKey(0.9f, 0.45f),
                            new GradientAlphaKey(0f, 1f)
                        });
                    if (GradientCache.Count > 32) GradientCache.Clear();
                    GradientCache[key] = cached;
                }
                col.color = cached;
            }
        }
    }
}
