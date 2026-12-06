using UnityEngine;

namespace UcYurdu
{
    // Particle effects built from code: dust bursts, sparks, coin glints, chimney smoke, camp fire.
    public static class Fx
    {
        static ParticleSystem dust, spark;

        static ParticleSystem Make(string name, Material mat, float gravity)
        {
            var go = new GameObject(name);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.simulationSpace = ParticleSystemSimulationSpace.World; main.playOnAwake = false; main.maxParticles = 600;
            main.gravityModifier = gravity; main.startLifetime = 1f;
            var em = ps.emission; em.enabled = false;
            var sh = ps.shape; sh.enabled = false;
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                      new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(0.8f, 0.4f), new GradientAlphaKey(0, 1) });
            col.color = new ParticleSystem.MinMaxGradient(g);
            var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 0.6f, 1, 1.4f));
            var r = go.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = mat; r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ps.Play();
            return ps;
        }

        public static void Init()
        {
            dust = Make("fxDust", Art.M("FxAlpha"), 0.1f);
            spark = Make("fxSpark", Art.M("FxAdd"), 0.6f);
        }

        public static void Dust(Vector3 pos, int n, float spread, float size = 1.2f)
        {
            if (dust == null) return;
            for (int i = 0; i < n; i++)
            {
                var ep = new ParticleSystem.EmitParams();
                var d = Random.insideUnitSphere; d.y = Mathf.Abs(d.y) * 0.6f;
                ep.position = pos + new Vector3(d.x, 0.1f, d.z) * spread;
                ep.velocity = new Vector3(d.x * 2.2f, 0.6f + d.y * 2f, d.z * 2.2f);
                ep.startSize = size * Random.Range(0.6f, 1.4f);
                ep.startLifetime = Random.Range(0.7f, 1.4f);
                ep.startColor = new Color(0.72f, 0.6f, 0.45f, 0.5f);
                dust.Emit(ep, 1);
            }
        }

        public static void Sparks(Vector3 pos, Color c, int n, float speed = 4f, float size = 0.18f)
        {
            if (spark == null) return;
            for (int i = 0; i < n; i++)
            {
                var ep = new ParticleSystem.EmitParams();
                ep.position = pos;
                ep.velocity = Random.insideUnitSphere * speed + Vector3.up * speed * 0.6f;
                ep.startSize = size * Random.Range(0.6f, 1.4f);
                ep.startLifetime = Random.Range(0.35f, 0.7f);
                ep.startColor = c;
                spark.Emit(ep, 1);
            }
        }

        static ParticleSystem Loop(Transform parent, Vector3 local, Material mat, float rate, float life, float speed, float size, Color c, float grow, float gravity)
        {
            var go = new GameObject("fxLoop"); go.transform.SetParent(parent, false); go.transform.localPosition = local;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.simulationSpace = ParticleSystemSimulationSpace.World; main.loop = true;
            main.startLifetime = life; main.startSpeed = speed; main.startSize = size; main.startColor = c; main.gravityModifier = gravity; main.maxParticles = 200;
            var em = ps.emission; em.rateOverTime = rate;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 12f; sh.radius = 0.15f;
            sh.rotation = new Vector3(-90, 0, 0);
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                      new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.15f), new GradientAlphaKey(0, 1) });
            col.color = new ParticleSystem.MinMaxGradient(g);
            var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 0.5f, 1, grow));
            var vel = ps.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(0.4f, 0.9f); vel.y = new ParticleSystem.MinMaxCurve(0f, 0f); vel.z = new ParticleSystem.MinMaxCurve(0.2f, 0.5f);
            var r = go.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ps.Play();
            return ps;
        }

        public static GameObject Smoke(Transform parent, Vector3 local)
            => Loop(parent, local, Art.M("FxAlpha"), 7f, 3.2f, 1.1f, 0.9f, new Color(0.55f, 0.53f, 0.52f, 0.55f), 3.2f, -0.02f).gameObject;

        public static GameObject Fire(Transform parent, Vector3 local)
            => Loop(parent, local, Art.M("FxAdd"), 26f, 0.7f, 1.4f, 0.55f, new Color(1f, 0.55f, 0.18f, 0.9f), 0.2f, -0.1f).gameObject;
    }
}
