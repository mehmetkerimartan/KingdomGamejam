using UnityEngine;

namespace Shadowbound
{
    // Odanın havası: ışıkta süzülen toz zerreleri ve yerde gezinen ince sis.
    // Karakterler ve taşlar aynı havanın içinde dursun diye ikisi de odanın üstüne yayılır.
    public class Atmosphere : MonoBehaviour
    {
        ParticleSystem dust, mist;
        Rect placed;
        float placedHeight = float.NaN;

        public static Atmosphere Create(Transform parent)
        {
            var a = new GameObject("Hava").AddComponent<Atmosphere>();
            a.transform.SetParent(parent, false);
            a.Build();
            return a;
        }

        void Build()
        {
            Shader glow = Resources.Load<Shader>("Fx/FxAdditive");
            var dustMat = new Material(glow) { mainTexture = SoftDot(32) };
            dustMat.SetFloat("_Intensity", 1.6f);
            dust = NewSystem("Toz", dustMat, 160, 5);
            var main = dust.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(7f, 12f);
            main.startSize = new ParticleSystem.MinMaxCurve(.025f, .06f);
            main.startSpeed = 0f;
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, .8f, .55f, .55f), new Color(1f, .93f, .8f, .35f));
            var emission = dust.emission;
            emission.rateOverTime = 16f;
            var velocity = dust.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = new ParticleSystem.MinMaxCurve(-.05f, .05f);
            velocity.y = new ParticleSystem.MinMaxCurve(.01f, .06f);
            velocity.z = new ParticleSystem.MinMaxCurve(-.05f, .05f);
            var noise = dust.noise;
            noise.enabled = true;
            noise.strength = .12f;
            noise.frequency = .35f;
            noise.scrollSpeed = .15f;
            FadeInOut(dust, .9f);

            Texture smoke = Resources.Load<Texture>("Fx/Kenney/smoke_01");
            SpriteRenderer probe = ViewUtil.NewSprite("Sonda", transform, null, Color.white, 0);
            var mistMat = new Material(probe.sharedMaterial.shader) { mainTexture = smoke != null ? smoke : SoftDot(64) };
            Destroy(probe.gameObject);
            // Sis karakterlerin altında kalır: üstlerine binerse onları soluklaştırır.
            mist = NewSystem("Sis", mistMat, 26, -6);
            main = mist.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(14f, 20f);
            main.startSize = new ParticleSystem.MinMaxCurve(2.5f, 4.5f);
            main.startSpeed = 0f;
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new Color(.75f, .72f, .8f, .1f);
            emission = mist.emission;
            emission.rateOverTime = 1.5f;
            velocity = mist.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = new ParticleSystem.MinMaxCurve(-.08f, .08f);
            velocity.y = new ParticleSystem.MinMaxCurve(0f, 0f);
            velocity.z = new ParticleSystem.MinMaxCurve(-.08f, .08f);
            var spin = mist.rotationOverLifetime;
            spin.enabled = true;
            spin.z = new ParticleSystem.MinMaxCurve(-.05f, .05f);
            FadeInOut(mist, 1f);
        }

        ParticleSystem NewSystem(string label, Material material, int max, int order)
        {
            var go = new GameObject(label);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.maxParticles = max;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.prewarm = true;
            main.loop = true;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = material;
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.sortingOrder = order;
            return ps;
        }

        static void FadeInOut(ParticleSystem ps, float peak)
        {
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(peak, .3f), new GradientAlphaKey(peak, .7f), new GradientAlphaKey(0, 1) });
            col.color = g;
        }

        static Texture2D SoftDot(int size)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + .5f) / size * 2 - 1, dy = (y + .5f) / size * 2 - 1;
                    float a = Mathf.Pow(Mathf.Clamp01(1 - Mathf.Sqrt(dx * dx + dy * dy)), 2f);
                    t.SetPixel(x, y, new Color(1, 1, 1, a));
                }
            t.Apply();
            return t;
        }

        // Oda değişince ya da geçişte havayı yeni alana taşır; az kaydıysa dokunmaz.
        public void Place(Rect area, float height)
        {
            if (area == placed && height == placedHeight) return;
            bool first = float.IsNaN(placedHeight);
            placed = area;
            placedHeight = height;
            Spread(dust, new Vector3(area.center.x, height + 1.4f, area.center.y), new Vector3(area.width + 1f, 2.6f, area.height + 1f));
            Spread(mist, new Vector3(area.center.x, height + .25f, area.center.y), new Vector3(area.width + 3f, .3f, area.height + 3f));
            if (first) { dust.Play(); mist.Play(); }
        }

        static void Spread(ParticleSystem ps, Vector3 center, Vector3 size)
        {
            ps.transform.position = center;
            var shape = ps.shape;
            shape.scale = size;
        }
    }
}
