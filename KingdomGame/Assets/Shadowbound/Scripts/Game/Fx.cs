using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Shadowbound
{
    public class Fx : MonoBehaviour
    {
        const float HitStopScale = .02f;
        const float SlashMemory = .6f;
        const int GroundOrder = -2;
        const int ParticleOrder = 25;
        const int NumberOrder = 40;
        const int ScreenOrder = 100;
        const int MaxLights = 6;

        static readonly Color Violet = ViewUtil.Violet;
        static readonly Color SoulCore = new Color(.93f, .82f, 1f);
        // Gölge saldırılarının koyu çekirdeği; mor parıltının önünde düz renk çizilir.
        static readonly Color Ink = new Color(.07f, .02f, .12f);
        static readonly Color ShadowNumber = new Color(.82f, .64f, 1f);
        static readonly Color KillNumber = new Color(1f, .86f, .42f);
        static readonly Color Smoke = new Color(.17f, .09f, .25f);
        static readonly Color Scorch = new Color(.05f, .02f, .08f, .75f);
        static readonly Color DustColor = new Color(.64f, .56f, .47f);
        static readonly Color Outline = new Color(.08f, .03f, .1f);
        static readonly Color DungeonAccent = new Color(1f, .72f, .3f);
        static readonly Color GothicAccent = new Color(.45f, .95f, 1f);

        enum Shape { Dot, Glow, Ring, Star, Crescent, Shard, Plus }

        enum Curve
        {
            Grow,
            Puff,
            Flash
        }

        class Particle
        {
            public SpriteRenderer Sprite;
            public Vector3 Velocity;
            public float Gravity, Drag = 2f, Age, Life, Delay, StartSize, EndSize, Stretch, Aspect = 1f, Angle, Spin;
            public Curve Curve;
            public bool Flat, Fade;
            public Color Color;
        }

        class Beam
        {
            public LineRenderer Line;
            public float Age, Life, Width;
        }

        class Number
        {
            public TextMesh Text;
            public TextMesh[] Outline;
            public Vector3 Start;
            public float Age, Scale;
            public Color Color;
        }

        // Vurulanın çizimiyle aynı şekilde, üstüne toplanır renkle çizilen beyaz bir kopya.
        class Glint
        {
            public SpriteRenderer Sprite;
            public float Age, Life;
        }

        class Flash
        {
            public Light Light;
            public float Age, Life, Intensity;
        }

        readonly List<Particle> particles = new List<Particle>();
        readonly Stack<SpriteRenderer> pool = new Stack<SpriteRenderer>();
        readonly List<Beam> beams = new List<Beam>();
        readonly List<Number> numbers = new List<Number>();
        readonly List<Flash> flashes = new List<Flash>();
        readonly List<Glint> glints = new List<Glint>();
        readonly Stack<Light> lightPool = new Stack<Light>();
        readonly Dictionary<Shape, Sprite> sprites = new Dictionary<Shape, Sprite>();

        Camera view;
        Font font;
        Material additive, solid, beamMaterial, inkBeamMaterial, silhouette;
        // Kenney Particle Pack (CC0) çizimleri; bulunamazsa kodla çizilen şekiller kullanılır.
        Sprite[] packSlash, packSpark, packSmoke, packScorch, packStar, packTwirl, packTrace, packScratch, packRune;
        SpriteRenderer screenEdge;
        Color screenEdgeColor;
        float screenEdgeAlpha;
        Color accent = DungeonAccent;
        float lastSlashTime = -10f;
        Vector3 slashDir = Vector3.right;
        float flowTimer;

        public static Fx Create(Camera view, Font font)
        {
            var fx = new GameObject("Efektler").AddComponent<Fx>();
            fx.view = view;
            fx.font = font;
            fx.Build();
            return fx;
        }

        void Build()
        {
            Shader glow = Resources.Load<Shader>("Fx/FxAdditive");
            if (glow == null) glow = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
            additive = new Material(glow);
            additive.SetFloat("_Intensity", 1.5f);
            SpriteRenderer probe = ViewUtil.NewSprite("Sonda", transform, null, Color.white, 0);
            solid = probe.sharedMaterial;
            Destroy(probe.gameObject);
            beamMaterial = new Material(additive) { mainTexture = BeamTexture() };
            inkBeamMaterial = new Material(solid) { mainTexture = BeamTexture() };

            sprites[Shape.Dot] = MakeSprite(64, (x, y, r) => 1f - r);
            sprites[Shape.Glow] = MakeSoftSprite(64, r => Mathf.Pow(Mathf.Clamp01(1f - r), 2f));
            sprites[Shape.Ring] = MakeSprite(128, (x, y, r) => .11f - Mathf.Abs(r - .84f));
            // p = .5 süper elips: dört köşeli yıldız.
            sprites[Shape.Star] = MakeSprite(128, (x, y, r) => 1f - (Mathf.Sqrt(Mathf.Abs(x)) + Mathf.Sqrt(Mathf.Abs(y))));
            // Büyük daireden kaydırılmış daire çıkınca kalın ortalı bir hilal kalır.
            sprites[Shape.Crescent] = MakeSprite(128, (x, y, r) =>
                Mathf.Min(.95f - r, new Vector2(x, y + .42f).magnitude - .86f));
            sprites[Shape.Shard] = MakeSprite(64, (x, y, r) => 1f - (Mathf.Abs(x) + 2.4f * Mathf.Abs(y)));
            sprites[Shape.Plus] = MakeSprite(64, (x, y, r) => Mathf.Max(
                Mathf.Min(.3f - Mathf.Abs(x), .9f - Mathf.Abs(y)),
                Mathf.Min(.3f - Mathf.Abs(y), .9f - Mathf.Abs(x))));

            packSlash = Pack("slash_01", "slash_02", "slash_03", "slash_04");
            packSpark = Pack("spark_01", "spark_02", "spark_03", "spark_04");
            packSmoke = Pack("smoke_01", "smoke_02", "smoke_04", "smoke_07");
            packScorch = Pack("scorch_01", "scorch_02", "scorch_03");
            packStar = Pack("star_06", "star_07", "star_08");
            packTwirl = Pack("twirl_01", "twirl_02", "twirl_03");
            packTrace = Pack("trace_01", "trace_02", "trace_03");
            packScratch = Pack("scratch_01");
            packRune = Pack("magic_05");

            screenEdge = ViewUtil.NewSprite("Ekran kenarı", view.transform,
                MakeSoftSprite(128, r => Mathf.SmoothStep(0f, 1f, (r - .6f) / .65f)), Color.clear, ScreenOrder);
            screenEdge.sharedMaterial = solid;
        }

        static Sprite[] Pack(params string[] names) =>
            names.Select(n => Resources.Load<Sprite>("Fx/Kenney/" + n)).Where(s => s != null).ToArray();

        Sprite Pick(Sprite[] set, Shape fallback) => set.Length > 0 ? set[Random.Range(0, set.Length)] : sprites[fallback];

        public void SetZone(Zone zone) => accent = zone == Zone.Gothic ? GothicAccent : DungeonAccent;

        public void Slash(Vector3 from, Vector3 to)
        {
            lastSlashTime = Time.unscaledTime;
            slashDir = to - from;
            AddBeam(from, to, Violet, .75f, .24f);
            AddBeam(from, to, Ink, .22f, .18f, ink: true);
            for (int i = 0; i < 18; i++)
            {
                bool ink = i % 3 == 0;
                Color c = ink ? Ink : i % 6 == 1 ? SoulCore : Violet;
                Particle p = Spawn(Shape.Shard, !ink, Vector3.Lerp(from, to, Random.value), c,
                    Random.Range(.1f, .16f), Random.Range(.22f, .38f));
                p.Velocity = Random.insideUnitSphere * 5f + Vector3.up * 1.5f;
                p.Gravity = 9f;
                p.Drag = 2.5f;
                p.Stretch = .35f;
            }
            if (packScratch.Length > 0)
            {
                // Pençe izinin çizgileri resimde 45 derece eğik; ışının yönüne çevrilir.
                Particle claw = Spawn(packScratch[0], true, (from + to) * .5f, Violet, 1.4f, .26f);
                claw.Angle = ScreenAngle(to - from) - 45f;
                claw.Curve = Curve.Flash;
                claw.EndSize = 1.7f;
                claw.Drag = 0f;
                claw.Sprite.sortingOrder = ParticleOrder + 2;
            }
            for (int i = 0; i < 3; i++)
                Crackle(Vector3.Lerp(from, to, (i + 1) / 4f), i % 2 == 0 ? SoulCore : Violet, .6f);
            LightFlash((from + to) * .5f + Vector3.up * .3f, Violet, 4.2f, 4.5f, .3f);
        }

        // Kısa ömürlü çatırdayan kıvılcım; rastgele açıyla çakar ve söner.
        void Crackle(Vector3 pos, Color color, float size)
        {
            if (packSpark.Length == 0) return;
            Particle p = Spawn(Pick(packSpark, Shape.Star), true, pos, color, size, .16f);
            p.Angle = Random.Range(0f, 360f);
            p.Curve = Curve.Flash;
            p.EndSize = size * 1.25f;
            p.Drag = 0f;
            p.Sprite.sortingOrder = ParticleOrder + 5;
        }

        // Çizimin adı UnitView'da "Çizim"; bulunamazsa parlama atlanır.
        public void WhiteFlash(Component unit, float life = .16f)
        {
            SpriteRenderer body = null;
            foreach (SpriteRenderer r in unit.GetComponentsInChildren<SpriteRenderer>())
                if (r.name == "Çizim") body = r;
            if (body == null || body.sprite == null) return;
            SpriteRenderer copy = ViewUtil.NewSprite("Beyaz parlama", body.transform, body.sprite, Color.white, body.sortingOrder + 2);
            // Yazı shader'ı rengi köşe renginden, saydamlığı dokudan alır: çizimin düz beyaz silueti çıkar.
            if (silhouette == null) silhouette = new Material(font.material.shader);
            copy.sharedMaterial = silhouette;
            copy.sortingLayerID = body.sortingLayerID;
            copy.flipX = body.flipX;
            copy.flipY = body.flipY;
            glints.Add(new Glint { Sprite = copy, Life = life });
        }

        public void Damage(Vector3 chest, int amount, bool knight, bool kill = false)
        {
            Color main = knight ? ViewUtil.Danger : Violet;
            StarFlash(chest, knight ? new Color(1f, .75f, .7f) : Ink, main, .9f + .2f * amount, inkCore: !knight);
            if (!knight && Time.unscaledTime - lastSlashTime < SlashMemory) CrescentCut(chest);
            for (int i = 0; i < 8 + 3 * amount; i++)
            {
                bool ink = !knight && i % 3 == 0;
                Color c = ink ? Ink : i % 2 == 0 ? main : knight ? Color.white : SoulCore;
                Particle p = Spawn(Shape.Shard, !ink, chest, c,
                    Random.Range(.08f, .13f), Random.Range(.2f, .35f));
                p.Velocity = Random.insideUnitSphere * 4.5f + Vector3.up * 1.2f;
                p.Gravity = 10f;
                p.Stretch = .35f;
            }
            Crackle(chest, knight ? main : SoulCore, .75f + .05f * amount);
            Crackle(chest, main, .6f);
            if (packStar.Length > 0)
            {
                // Toplanır çizim bloom'da beyaza döner; kısık renk çakmanın şeklini korur.
                Particle star = Spawn(Pick(packStar, Shape.Star), true, chest, Dim(knight ? Color.white : SoulCore), .7f + .05f * amount, .14f);
                star.Angle = Random.Range(-20f, 20f);
                star.Curve = Curve.Flash;
                star.Drag = 0f;
                star.Sprite.sortingOrder = ParticleOrder + 6;
            }
            LightFlash(chest, main, 2.1f, 2.5f, .2f);
            if (knight) ScreenEdge(ViewUtil.Danger, .4f);
            Vector3 at = chest + Vector3.up * .4f + (knight ? view.transform.right * .55f : Vector3.zero);
            if (knight) ShowNumber(at, "-" + amount, new Color(1f, .42f, .36f), amount >= 3 ? 1.5f : 1.2f);
            else ShowNumber(at, "-" + amount, kill ? KillNumber : ShadowNumber, Mathf.Min(1.3f + .1f * amount, 1.8f) * (kill ? 1.15f : 1f));
        }

        public void Burst(Vector3 chest, Vector3 ground)
        {
            StarFlash(chest, SoulCore, Violet, 1.1f);
            for (int i = 0; i < 9; i++)
            {
                Vector3 offset = Random.insideUnitSphere * .35f;
                Particle p = Spawn(Pick(packSmoke, Shape.Dot), false, chest + offset + Vector3.down * .2f, Smoke, .25f, Random.Range(.6f, .9f));
                p.EndSize = Random.Range(.7f, 1.05f);
                p.Angle = Random.Range(0f, 360f);
                p.Spin = Random.Range(-40f, 40f);
                p.Curve = Curve.Puff;
                p.Velocity = offset * 2f + Vector3.up * Random.Range(.6f, 1.2f);
                p.Drag = 3f;
                p.Delay = Random.Range(0f, .08f);
            }
            for (int i = 0; i < 10; i++)
            {
                // Üst üste binen toplanır parçacıklar beyaza döner; kısık mor rengini korur.
                Particle p = Spawn(Shape.Dot, true, chest + Random.insideUnitSphere * .3f, i % 4 == 0 ? SoulCore : Dim(Violet),
                    Random.Range(.1f, .18f), Random.Range(.5f, .9f));
                Vector2 side = Random.insideUnitCircle;
                p.Velocity = new Vector3(side.x, Random.Range(1.5f, 3f), side.y);
                p.Gravity = -1.5f;
                p.Delay = Random.Range(.05f, .2f);
            }
            Ring(ground, Violet, .4f, 2f, .4f);
            Particle pulse = Spawn(Shape.Ring, true, chest, Dim(SoulCore), .2f, .3f);
            pulse.EndSize = 1f;
            pulse.Fade = true;
            pulse.Drag = 0f;
            // Ruh: gövdeden ayrılıp yavaşça yükselen parlak bir öz ve arkasında iz bırakan kıvılcımlar.
            Particle soul = Spawn(Shape.Glow, true, chest, Dim(Dim(SoulCore)), .32f, 1.1f);
            soul.EndSize = .12f;
            soul.Velocity = Vector3.up * 1.6f;
            soul.Gravity = -1.2f;
            soul.Drag = .8f;
            soul.Delay = .1f;
            if (packTwirl.Length > 0)
            {
                Particle swirl = Spawn(Pick(packTwirl, Shape.Ring), true, chest, Dim(SoulCore), .7f, 1f);
                swirl.EndSize = .3f;
                swirl.Velocity = Vector3.up * 1.6f;
                swirl.Gravity = -1.2f;
                swirl.Drag = .8f;
                swirl.Spin = 420f;
                swirl.Delay = .1f;
            }
            for (int i = 0; i < 3 && packTrace.Length > 0; i++)
            {
                // İz çizimleri dikey; yukarı akan ruhun ardında kalır.
                Vector2 side = Random.insideUnitCircle * .25f;
                Particle trail = Spawn(Pick(packTrace, Shape.Shard), true, chest + new Vector3(side.x, 0, side.y), Violet, .55f, .7f);
                trail.Velocity = Vector3.up * Random.Range(2f, 2.8f);
                trail.Gravity = -1f;
                trail.Drag = 1f;
                trail.EndSize = .2f;
                trail.Delay = .15f + i * .06f;
            }
            for (int i = 0; i < 8; i++)
            {
                Particle spark = Spawn(Shape.Star, true, chest + Random.insideUnitSphere * .12f, i % 2 == 0 ? SoulCore : Violet,
                    Random.Range(.08f, .14f), Random.Range(.6f, 1f));
                spark.Velocity = Vector3.up * Random.Range(1.2f, 2.2f) + Random.insideUnitSphere * .4f;
                spark.Gravity = -.8f;
                spark.Spin = Random.Range(-360f, 360f);
                spark.Delay = .1f + i * .04f;
            }
            Particle scorch = Spawn(Pick(packScorch, Shape.Dot), false, ground, Scorch, 1.1f, 2.2f, flat: true);
            scorch.EndSize = 1.25f;
            scorch.Angle = Random.Range(0f, 360f);
            scorch.Fade = true;
            scorch.Sprite.sortingOrder = GroundOrder - 1;
            LightFlash(chest, Violet, 3.6f, 3.5f, .45f);
        }

        public void Shockwave(Vector3 ground)
        {
            Ring(ground, ViewUtil.Danger, .5f, 3.6f, .45f);
            Ring(ground, Color.white, .3f, 2.2f, .3f);
            StarFlash(ground + Vector3.up * .3f, Color.white, accent, 1.6f);
            for (int i = 0; i < 16; i++)
            {
                Vector2 dir = Random.insideUnitCircle.normalized;
                Particle p = Spawn(Shape.Dot, false, ground + new Vector3(dir.x * .4f, .05f, dir.y * .4f), DustColor,
                    .12f, Random.Range(.45f, .7f));
                p.EndSize = Random.Range(.3f, .5f);
                p.Curve = Curve.Puff;
                p.Velocity = new Vector3(dir.x, .25f, dir.y) * Random.Range(2.5f, 4f);
                p.Drag = 4f;
            }
            for (int i = 0; i < 12; i++)
            {
                Particle p = Spawn(Shape.Shard, true, ground + Vector3.up * .1f, i % 2 == 0 ? accent : Color.white,
                    Random.Range(.1f, .15f), Random.Range(.3f, .45f));
                Vector2 dir = Random.insideUnitCircle;
                p.Velocity = new Vector3(dir.x * 3f, Random.Range(3f, 5f), dir.y * 3f);
                p.Gravity = 12f;
                p.Stretch = .3f;
            }
            LightFlash(ground + Vector3.up * .5f, new Color(1f, .5f, .25f), 5.4f, 5f, .4f);
        }

        // Büyücü asasına güç toplar: kıvılcımlar dışarıdan asanın ucuna akar, uçta dönen bir girdap yanar.
        public void WizardCharge(Vector3 tip)
        {
            (Color core, Color rim) = BoltColors(UnitKind.Wizard);
            for (int i = 0; i < 12; i++)
            {
                Vector3 from = tip + Random.onUnitSphere * Random.Range(.5f, .8f);
                Particle p = Spawn(Shape.Dot, true, from, Dim(i % 3 == 0 ? core : rim), Random.Range(.05f, .08f), .28f);
                p.Velocity = (tip - from) / .28f;
                p.Drag = 0f;
                p.EndSize = .02f;
                p.Delay = Random.Range(0f, .12f);
            }
            Particle swirl = Spawn(Pick(packTwirl, Shape.Ring), false, tip, rim.WithAlpha(.8f), .15f, .4f);
            swirl.EndSize = .45f;
            swirl.Fade = true;
            swirl.Spin = -540f;
            swirl.Curve = Curve.Flash;
            StarFlash(tip, core, rim, .5f, inkCore: true);
            LightFlash(tip, rim, 2.2f, 2.5f, .4f);
        }

        // Büyücünün işaretlediği kare patlar: yerde dönen bir rün yanar, içinden ateş sütunu fışkırır,
        // kıvılcımlar saçılır, duman yükselir, geride yanık iz kalır. hit: şövalye o karedeyse daha sert.
        public void MineBlast(Vector3 ground, bool hit)
        {
            (Color core, Color rim) = BoltColors(UnitKind.Wizard);
            // Yerdeki rün ve halka toplanmadan düz çizilir: toplanır shader rengi üçle çarpar ve açık zeminde beyaza döner.
            Particle rune = Spawn(Pick(packRune, Shape.Ring), false, ground, rim.WithAlpha(.85f), 1.05f, .5f, flat: true);
            rune.EndSize = 1.25f;
            rune.Spin = 220f;
            rune.Fade = true;
            rune.Drag = 0f;
            Particle ring = Spawn(Shape.Ring, false, ground, core.WithAlpha(.9f), .3f, .35f, flat: true);
            ring.EndSize = hit ? 1.8f : 1.4f;
            ring.Fade = true;
            ring.Drag = 0f;

            Particle pillar = Spawn(Shape.Glow, true, ground + Vector3.up * .8f, Dim(Dim(Dim(rim))), .45f, .32f);
            pillar.Aspect = 3.6f;
            pillar.Curve = Curve.Flash;
            pillar.EndSize = .2f;
            pillar.Drag = 0f;
            pillar.Delay = .06f;
            StarFlash(ground + Vector3.up * .35f, core, rim, hit ? 1.4f : 1.1f, inkCore: true);

            for (int i = 0; i < 6; i++)
            {
                // Alevler: ısınmış duman, yukarı tırmanırken söner.
                Vector2 at = Random.insideUnitCircle * .3f;
                Particle flame = Spawn(Pick(packSmoke, Shape.Dot), true, ground + new Vector3(at.x, .2f, at.y), Dim(Dim(i % 2 == 0 ? rim : core)),
                    .3f, Random.Range(.35f, .5f));
                flame.EndSize = Random.Range(.6f, .85f);
                flame.Angle = Random.Range(0f, 360f);
                flame.Spin = Random.Range(-90f, 90f);
                flame.Curve = Curve.Puff;
                flame.Velocity = Vector3.up * Random.Range(2f, 3.2f);
                flame.Drag = 3f;
                flame.Delay = .05f + i * .015f;
            }
            for (int i = 0; i < 5; i++)
            {
                Vector2 at = Random.insideUnitCircle * .35f;
                Particle smoke = Spawn(Pick(packSmoke, Shape.Dot), false, ground + new Vector3(at.x, .5f, at.y), Smoke, .3f, Random.Range(.8f, 1.1f));
                smoke.EndSize = Random.Range(.8f, 1.1f);
                smoke.Angle = Random.Range(0f, 360f);
                smoke.Spin = Random.Range(-30f, 30f);
                smoke.Curve = Curve.Puff;
                smoke.Velocity = Vector3.up * Random.Range(.8f, 1.4f);
                smoke.Drag = 2f;
                smoke.Delay = .15f + i * .03f;
            }
            for (int i = 0; i < (hit ? 18 : 12); i++)
            {
                Particle p = Spawn(Shape.Shard, true, ground + Vector3.up * .15f, i % 2 == 0 ? rim : core, Random.Range(.08f, .13f), Random.Range(.3f, .45f));
                Vector2 dir = Random.insideUnitCircle;
                p.Velocity = new Vector3(dir.x * 2.6f, Random.Range(3.5f, 6f), dir.y * 2.6f);
                p.Gravity = 11f;
                p.Stretch = .3f;
                p.Delay = .05f;
            }
            Crackle(ground + Vector3.up * .3f, rim, .9f);
            Particle scorch = Spawn(Pick(packScorch, Shape.Dot), false, ground, Scorch, .9f, 2.4f, flat: true);
            scorch.EndSize = 1.05f;
            scorch.Angle = Random.Range(0f, 360f);
            scorch.Fade = true;
            scorch.Sprite.sortingOrder = GroundOrder - 1;
            LightFlash(ground + Vector3.up * .6f, rim, hit ? 5.5f : 4f, 4f, .4f);
        }

        // Goblinin fırlattığı taş yere çarpar: toz bulutu, sekip dağılan taş kırıkları, küçük bir halka.
        public void RockImpact(Vector3 ground)
        {
            Ring(ground, DustColor, .2f, 1.4f, .3f);
            for (int i = 0; i < 8; i++)
            {
                Vector2 dir = Random.insideUnitCircle.normalized;
                Particle p = Spawn(Pick(packSmoke, Shape.Dot), false, ground + new Vector3(dir.x * .2f, .15f, dir.y * .2f), DustColor,
                    .2f, Random.Range(.45f, .7f));
                p.EndSize = Random.Range(.45f, .7f);
                p.Angle = Random.Range(0f, 360f);
                p.Curve = Curve.Puff;
                p.Velocity = new Vector3(dir.x * 1.8f, Random.Range(.4f, .9f), dir.y * 1.8f);
                p.Drag = 4f;
            }
            for (int i = 0; i < 7; i++)
            {
                Particle p = Spawn(Shape.Shard, false, ground + Vector3.up * .3f, Color.Lerp(DustColor, Outline, .45f),
                    Random.Range(.07f, .11f), Random.Range(.4f, .55f));
                Vector2 dir = Random.insideUnitCircle;
                p.Velocity = new Vector3(dir.x * 2.4f, Random.Range(2.5f, 4f), dir.y * 2.4f);
                p.Gravity = 14f;
                p.Spin = Random.Range(-600f, 600f);
            }
        }

        public void Summon(Vector3 ground)
        {
            Ring(ground, ViewUtil.Gold, 1.6f, .2f, .5f);
            Ring(ground, Color.white, .2f, 1.3f, .3f).Delay = .3f;
            Particle pillar = Spawn(Shape.Glow, true, ground + Vector3.up * 1f, Dim(ViewUtil.Gold), .6f, .55f);
            pillar.Aspect = 4f;
            pillar.Curve = Curve.Flash;
            pillar.EndSize = .15f;
            pillar.Drag = 0f;
            for (int i = 0; i < 12; i++)
            {
                Vector2 at = Random.insideUnitCircle * .45f;
                Particle p = Spawn(Shape.Dot, true, ground + new Vector3(at.x, .1f, at.y), i % 3 == 0 ? Color.white : ViewUtil.Gold,
                    Random.Range(.07f, .12f), Random.Range(.5f, .8f));
                p.Velocity = Vector3.up * Random.Range(1.2f, 2.4f);
                p.Drag = 1f;
                p.Delay = Random.Range(0f, .25f);
            }
            LightFlash(ground + Vector3.up * .6f, ViewUtil.Gold, 3.0f, 3f, .5f);
        }

        public void Heal(Vector3 chest)
        {
            Vector3 feet = chest + Vector3.down * .55f;
            Ring(feet, ViewUtil.HealGreen, .3f, 1.3f, .45f);
            for (int i = 0; i < 6; i++)
            {
                Vector2 at = Random.insideUnitCircle * .4f;
                Particle p = Spawn(Shape.Plus, true, chest + new Vector3(at.x, Random.Range(-.3f, .1f), at.y),
                    i % 3 == 0 ? Color.white : ViewUtil.HealGreen, Random.Range(.18f, .26f), .7f);
                p.Velocity = Vector3.up * Random.Range(.9f, 1.4f);
                p.Drag = 1f;
                p.Delay = i * .05f;
                p.Curve = Curve.Flash;
                p.EndSize = 0f;
            }
            LightFlash(chest, ViewUtil.HealGreen, 1.8f, 2.5f, .4f);
        }

        public void Trail(Vector3 from, Vector3 to)
        {
            AddBeam(from, to, Violet, .5f, .3f);
            AddBeam(from, to, Color.white, .15f, .2f);
            for (int i = 0; i < 6; i++)
            {
                Particle p = Spawn(Shape.Dot, true, Vector3.Lerp(from, to, i / 6f), Violet, .4f, .3f);
                p.Delay = i * .03f;
                p.Drag = 0f;
            }
            LightFlash(to, Violet, 3.0f, 3.5f, .35f);
        }

        const float BoltSpeed = 13f;

        class Flight
        {
            public Vector3 End;
            public float Time;
            public Particle Head, Halo;
            public bool Done;
        }

        public static bool IsCaster(UnitKind kind) => kind is UnitKind.Wizard or UnitKind.Cleric or UnitKind.Vizier;

        static (Color core, Color rim) BoltColors(UnitKind kind) => kind switch
        {
            UnitKind.Cleric => (new Color(.55f, 1f, .65f), new Color(.2f, .8f, .4f)),
            UnitKind.Vizier => (new Color(1f, .85f, .35f), new Color(.95f, .6f, .1f)),
            _ => (new Color(1f, .62f, .2f), new Color(1f, .3f, .05f))
        };

        public IEnumerator Bolts(UnitKind caster, Vector3 from, List<Vector3> ends)
        {
            (Color core, Color rim) = BoltColors(caster);
            StarFlash(from, core, rim, .6f, inkCore: true);
            LightFlash(from, rim, 2.4f, 2.5f, .25f);
            var flights = ends.Select(end => new Flight
            {
                End = end,
                Time = Mathf.Max(.08f, Vector3.Distance(from, end) / BoltSpeed),
                // Bloom açık renkleri beyaza çevirir: öz katı renkle, hale sönük ve küçük.
                Halo = Hold(Spawn(Shape.Glow, true, from, Dim(Dim(rim)), .45f, 10f)),
                Head = Hold(Spawn(Shape.Dot, false, from, core, .2f, 10f))
            }).ToList();

            float elapsed = 0f;
            while (flights.Any(f => !f.Done))
            {
                elapsed += Time.deltaTime;
                foreach (Flight f in flights.Where(f => !f.Done))
                {
                    float k = Mathf.Clamp01(elapsed / f.Time);
                    Vector3 pos = Vector3.Lerp(from, f.End, k) + Vector3.up * (Mathf.Sin(k * Mathf.PI) * .25f);
                    f.Head.Sprite.transform.position = f.Halo.Sprite.transform.position = pos;
                    Particle spark = Spawn(Shape.Dot, Random.value < .5f, pos, Random.value < .3f ? core : rim, Random.Range(.06f, .12f), .25f);
                    spark.Velocity = Random.insideUnitSphere * .4f;
                    if (k < 1f) continue;
                    f.Done = true;
                    f.Head.Age = f.Head.Life;
                    f.Halo.Age = f.Halo.Life;
                    BoltImpact(f.End, core, rim);
                }
                yield return null;
            }
        }

        static Particle Hold(Particle p)
        {
            p.EndSize = p.StartSize;
            p.Drag = 0f;
            return p;
        }

        void BoltImpact(Vector3 pos, Color core, Color rim)
        {
            StarFlash(pos, core, rim, .8f, inkCore: true);
            for (int i = 0; i < 10; i++)
            {
                Particle p = Spawn(Shape.Shard, true, pos, i % 2 == 0 ? rim : core, Random.Range(.08f, .13f), Random.Range(.2f, .32f));
                p.Velocity = Random.insideUnitSphere * 4f + Vector3.up * 1.2f;
                p.Gravity = 10f;
                p.Stretch = .35f;
            }
            Ring(pos + Vector3.down * .55f, rim, .25f, 1.4f, .35f);
            Crackle(pos, rim, .8f);
            Crackle(pos, core, .55f);
            LightFlash(pos, rim, 3f, 2.5f, .25f);
        }

        public void SoulPop(Vector3 pos)
        {
            StarFlash(pos, SoulCore, Violet, .6f);
            for (int i = 0; i < 6; i++)
            {
                Particle p = Spawn(Shape.Dot, true, pos, Violet, .1f, .4f);
                p.Velocity = Random.insideUnitSphere * 1.5f + Vector3.up * 1.5f;
            }
            LightFlash(pos, Violet, 1.8f, 2f, .25f);
        }

        // Her kare çağrılır.
        public void BondFlow(Vector3 knight, Vector3 shadow, bool aligned)
        {
            if (!aligned)
            {
                flowTimer = 0f;
                return;
            }
            flowTimer -= Time.deltaTime;
            if (flowTimer > 0f) return;
            flowTimer = .06f;
            const float life = .5f;
            Particle p = Spawn(Shape.Shard, true, knight, Random.value < .3f ? Color.white : Violet, .09f, life);
            p.Velocity = (shadow - knight) / life;
            p.Drag = 0f;
            p.Stretch = .05f;
            p.EndSize = .05f;
        }

        public void ShowNumber(Vector3 pos, string text, Color color, float scale = 1f)
        {
            var n = new Number
            {
                Start = pos + view.transform.right * Random.Range(-.12f, .12f),
                Color = color,
                Scale = scale,
                Outline = new TextMesh[4]
            };
            for (int i = 0; i < n.Outline.Length; i++) n.Outline[i] = MakeText(text, NumberOrder);
            n.Text = MakeText(text, NumberOrder + 1);
            numbers.Add(n);
        }

        public void HitStop(float seconds)
        {
            if (!Mathf.Approximately(Time.timeScale, GameSettings.GameSpeed)) return; // duraklatma menüsü açıksa dokunma
            StartCoroutine(Freeze(seconds));
        }

        IEnumerator Freeze(float seconds)
        {
            Time.timeScale = HitStopScale;
            yield return new WaitForSecondsRealtime(seconds);
            Restore();
        }

        // Yarıda kesilirse oyun ağır çekimde kalmasın; duraklatma menüsünün 0'ına dokunma.
        static void Restore()
        {
            if (Mathf.Approximately(Time.timeScale, HitStopScale)) Time.timeScale = GameSettings.GameSpeed;
        }

        void OnDisable() => Restore();

        // inkCore: çekirdek parlamak yerine düz ve koyu çizilir (gölge saldırısı).
        void StarFlash(Vector3 pos, Color core, Color rim, float size, bool inkCore = false)
        {
            if (inkCore)
            {
                // Toplanır mor aydınlık zeminde beyaza döner; kenarı düz mor çizip parıltıyı arkaya koy.
                Particle halo = Spawn(Shape.Glow, true, pos, Dim(rim), size * 1.8f, .22f);
                halo.Curve = Curve.Flash;
                halo.Drag = 0f;
            }
            Particle back = Spawn(Shape.Star, !inkCore, pos, rim, size * 1.3f, .18f);
            back.Curve = Curve.Flash;
            back.Angle = 45f + Random.Range(-15f, 15f);
            back.Drag = 0f;
            back.Sprite.sortingOrder = ParticleOrder + 1;
            Particle front = Spawn(Shape.Star, !inkCore, pos, core, inkCore ? size * .7f : size, inkCore ? .17f : .14f);
            front.Curve = Curve.Flash;
            front.Angle = Random.Range(-15f, 15f);
            front.Drag = 0f;
            front.Sprite.sortingOrder = ParticleOrder + 2;
        }

        void CrescentCut(Vector3 chest)
        {
            float angle = ScreenAngle(slashDir) + Random.Range(-15f, 15f);
            Sprite arc = Pick(packSlash, Shape.Crescent);
            Particle outer = Spawn(arc, false, chest, Violet, 1.25f, .22f);
            outer.Angle = angle;
            outer.Curve = Curve.Flash;
            outer.EndSize = 1.55f;
            outer.Fade = true;
            outer.Drag = 0f;
            outer.Sprite.sortingOrder = ParticleOrder + 3;
            Particle inner = Spawn(arc, false, chest, Ink, .9f, .18f);
            inner.Angle = angle;
            inner.Curve = Curve.Flash;
            inner.EndSize = 1.1f;
            inner.Fade = true;
            inner.Drag = 0f;
            inner.Sprite.sortingOrder = ParticleOrder + 4;
        }

        Particle Ring(Vector3 ground, Color color, float from, float to, float life)
        {
            // Toplanır çizildiği için tam renk bloom'da beyaza döner; kısık ton rengini korur.
            Particle p = Spawn(Shape.Ring, true, ground, Dim(color), from, life, flat: true);
            p.EndSize = to;
            p.Fade = true;
            p.Drag = 0f;
            return p;
        }

        static Color Dim(Color c) => new Color(c.r * .55f, c.g * .55f, c.b * .55f, c.a);

        float ScreenAngle(Vector3 dir) =>
            Mathf.Atan2(Vector3.Dot(dir, view.transform.up), Vector3.Dot(dir, view.transform.right)) * Mathf.Rad2Deg;

        void ScreenEdge(Color color, float alpha)
        {
            screenEdgeColor = color;
            screenEdgeAlpha = Mathf.Max(screenEdgeAlpha, alpha);
        }

        Particle Spawn(Shape shape, bool glow, Vector3 pos, Color color, float size, float life, bool flat = false) =>
            Spawn(sprites[shape], glow, pos, color, size, life, flat);

        Particle Spawn(Sprite sprite, bool glow, Vector3 pos, Color color, float size, float life, bool flat = false)
        {
            SpriteRenderer r = pool.Count > 0 ? pool.Pop() : ViewUtil.NewSprite("Parçacık", transform, null, Color.white, 0);
            r.sprite = sprite;
            r.sharedMaterial = glow ? additive : solid;
            r.sortingOrder = flat ? GroundOrder : ParticleOrder;
            r.color = Color.clear;
            r.transform.position = flat ? pos + Vector3.up * .04f : pos;
            r.gameObject.SetActive(true);
            var p = new Particle { Sprite = r, Color = color, StartSize = size, Life = life, Flat = flat };
            particles.Add(p);
            return p;
        }

        // ink: parlamadan düz ve koyu çizilir; parlayan ışının önünde durur.
        void AddBeam(Vector3 from, Vector3 to, Color color, float width, float life, bool ink = false)
        {
            var line = new GameObject("Işın").AddComponent<LineRenderer>();
            line.transform.SetParent(transform, false);
            line.sharedMaterial = ink ? inkBeamMaterial : beamMaterial;
            line.positionCount = 2;
            line.numCapVertices = 6;
            line.sortingOrder = ParticleOrder + (ink || color == Color.white ? 6 : 5);
            line.SetPosition(0, from);
            line.SetPosition(1, to);
            line.startColor = line.endColor = color;
            line.widthMultiplier = width;
            beams.Add(new Beam { Line = line, Life = life, Width = width });
        }

        void LightFlash(Vector3 pos, Color color, float intensity, float range, float life)
        {
            if (flashes.Count >= MaxLights) return;
            Light light = lightPool.Count > 0 ? lightPool.Pop() : NewLight();
            light.transform.position = pos;
            light.color = color;
            light.range = range;
            light.intensity = intensity;
            light.enabled = true;
            flashes.Add(new Flash { Light = light, Life = life, Intensity = intensity });
        }

        Light NewLight()
        {
            var light = new GameObject("Darbe ışığı").AddComponent<Light>();
            light.transform.SetParent(transform, false);
            light.type = LightType.Point;
            light.shadows = LightShadows.None;
            return light;
        }

        TextMesh MakeText(string text, int order)
        {
            var label = new GameObject("Sayı").AddComponent<TextMesh>();
            label.transform.SetParent(transform, false);
            label.font = font;
            label.fontSize = 80;
            label.characterSize = .1f;
            label.fontStyle = FontStyle.Bold;
            label.anchor = TextAnchor.MiddleCenter;
            label.text = text;
            label.color = Color.clear;
            var r = label.GetComponent<MeshRenderer>();
            r.sharedMaterial = font.material;
            r.sortingOrder = order;
            return label;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            Quaternion facing = view.transform.rotation;
            Vector3 right = view.transform.right, up = view.transform.up;

            for (int i = particles.Count - 1; i >= 0; i--)
            {
                Particle p = particles[i];
                p.Age += dt;
                if (p.Age < p.Delay) continue;
                float t = (p.Age - p.Delay) / p.Life;
                if (t >= 1f)
                {
                    p.Sprite.gameObject.SetActive(false);
                    pool.Push(p.Sprite);
                    particles.RemoveAt(i);
                    continue;
                }
                p.Velocity += Vector3.down * (p.Gravity * dt);
                p.Velocity *= Mathf.Exp(-p.Drag * dt);
                p.Sprite.transform.position += p.Velocity * dt;
                p.Angle += p.Spin * dt;

                float size = SizeAt(p, t);
                if (p.Flat)
                {
                    p.Sprite.transform.rotation = Quaternion.Euler(90f, 0f, 0f) * Quaternion.Euler(0f, 0f, p.Angle);
                    p.Sprite.transform.localScale = new Vector3(size, size, 1f);
                }
                else
                {
                    float angle = p.Angle;
                    var scale = new Vector3(size, size * p.Aspect, 1f);
                    if (p.Stretch > 0f)
                    {
                        float x = Vector3.Dot(p.Velocity, right), y = Vector3.Dot(p.Velocity, up);
                        angle = Mathf.Atan2(y, x) * Mathf.Rad2Deg;
                        scale = new Vector3(size * (1f + Mathf.Sqrt(x * x + y * y) * p.Stretch), size * .55f, 1f);
                    }
                    p.Sprite.transform.rotation = facing * Quaternion.Euler(0f, 0f, angle);
                    p.Sprite.transform.localScale = scale;
                }
                p.Sprite.color = p.Color.WithAlpha(p.Fade ? p.Color.a * (1f - t * t) : p.Color.a);
            }

            for (int i = beams.Count - 1; i >= 0; i--)
            {
                Beam b = beams[i];
                b.Age += dt;
                float t = b.Age / b.Life;
                if (t >= 1f)
                {
                    Destroy(b.Line.gameObject);
                    beams.RemoveAt(i);
                    continue;
                }
                b.Line.widthMultiplier = b.Width * (1f - t * t);
            }

            for (int i = flashes.Count - 1; i >= 0; i--)
            {
                Flash f = flashes[i];
                f.Age += dt;
                float t = f.Age / f.Life;
                if (t >= 1f)
                {
                    f.Light.enabled = false;
                    lightPool.Push(f.Light);
                    flashes.RemoveAt(i);
                    continue;
                }
                f.Light.intensity = f.Intensity * (1f - t) * (1f - t);
            }

            for (int i = glints.Count - 1; i >= 0; i--)
            {
                Glint g = glints[i];
                g.Age += dt;
                float t = g.Age / g.Life;
                if (t >= 1f || g.Sprite == null)
                {
                    if (g.Sprite != null) Destroy(g.Sprite.gameObject);
                    glints.RemoveAt(i);
                    continue;
                }
                // Hit stop sürerken zaman neredeyse durur; parlama o sırada tam beyaz kalır, sonra söner.
                g.Sprite.color = Color.white.WithAlpha(1f - t * t);
            }

            UpdateNumbers(dt, facing, right, up);
            UpdateScreenEdge();
        }

        static float SizeAt(Particle p, float t)
        {
            switch (p.Curve)
            {
                case Curve.Puff:
                    float grown = Mathf.Lerp(p.StartSize, p.EndSize, ViewUtil.EaseOut(Mathf.Min(1f, t * 2.5f)));
                    float shrink = t < .55f ? 1f : 1f - Mathf.Pow((t - .55f) / .45f, 2f);
                    return grown * shrink;
                case Curve.Flash:
                    return t < .2f ? p.StartSize * ViewUtil.EaseOut(t / .2f) : Mathf.Lerp(p.StartSize, p.EndSize, (t - .2f) / .8f);
                default:
                    return Mathf.Lerp(p.StartSize, p.EndSize, ViewUtil.EaseOut(t));
            }
        }

        void UpdateNumbers(float dt, Quaternion facing, Vector3 right, Vector3 up)
        {
            const float life = .85f;
            for (int i = numbers.Count - 1; i >= 0; i--)
            {
                Number n = numbers[i];
                n.Age += dt;
                float t = n.Age / life;
                if (t >= 1f)
                {
                    Destroy(n.Text.gameObject);
                    foreach (TextMesh o in n.Outline) Destroy(o.gameObject);
                    numbers.RemoveAt(i);
                    continue;
                }
                float pop = t < .12f ? Mathf.Lerp(1.7f, 1f, t / .12f) : 1f;
                float alpha = t < .65f ? 1f : 1f - (t - .65f) / .35f;
                Vector3 center = n.Start + Vector3.up * (ViewUtil.EaseOut(t) * .6f);
                Vector3 scale = Vector3.one * (n.Scale * pop);
                float edge = .035f * n.Scale * pop;
                Place(n.Text, center, facing, scale, n.Color.WithAlpha(alpha));
                for (int k = 0; k < n.Outline.Length; k++)
                {
                    Vector3 offset = ((k & 1) == 0 ? right : -right) * edge + (k < 2 ? up : -up) * edge;
                    Place(n.Outline[k], center + offset, facing, scale, Outline.WithAlpha(alpha));
                }
            }
        }

        static void Place(TextMesh text, Vector3 pos, Quaternion facing, Vector3 scale, Color color)
        {
            text.transform.SetPositionAndRotation(pos, facing);
            text.transform.localScale = scale;
            text.color = color;
        }

        void UpdateScreenEdge()
        {
            // Oyun zamanıyla söner: vuruş donmasında kızıllık bir an asılı kalır.
            screenEdgeAlpha = Mathf.MoveTowards(screenEdgeAlpha, 0f, Time.deltaTime * 1.4f);
            screenEdge.enabled = screenEdgeAlpha > 0f;
            if (!screenEdge.enabled) return;
            float distance = view.nearClipPlane + .02f;
            float height = view.orthographic
                ? view.orthographicSize * 2f
                : 2f * distance * Mathf.Tan(view.fieldOfView * .5f * Mathf.Deg2Rad);
            screenEdge.transform.localPosition = Vector3.forward * distance;
            screenEdge.transform.localRotation = Quaternion.identity;
            screenEdge.transform.localScale = new Vector3(height * view.aspect * 1.05f, height * 1.05f, 1f);
            screenEdge.color = screenEdgeColor.WithAlpha(screenEdgeAlpha);
        }

        // İşaretli mesafe pozitifse içeride; kenar bir iki piksel yumuşatılır.
        static Sprite MakeSprite(int size, System.Func<float, float, float, float> inside) =>
            Build(size, (x, y, r) => Mathf.Clamp01(inside(x, y, r) * size * .5f + .5f));

        static Sprite MakeSoftSprite(int size, System.Func<float, float> alphaByRadius) =>
            Build(size, (x, y, r) => alphaByRadius(r));

        static Sprite Build(int size, System.Func<float, float, float, float> alpha)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int py = 0; py < size; py++)
                for (int px = 0; px < size; px++)
                {
                    float x = (px + .5f) / size * 2f - 1f, y = (py + .5f) / size * 2f - 1f;
                    tex.SetPixel(px, py, new Color(1f, 1f, 1f, alpha(x, y, Mathf.Sqrt(x * x + y * y))));
                }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), Vector2.one * .5f, size);
        }

        static Texture2D BeamTexture()
        {
            const int height = 32;
            var tex = new Texture2D(4, height, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int py = 0; py < height; py++)
            {
                float v = (py + .5f) / height * 2f - 1f;
                float a = Mathf.Clamp01((.8f - Mathf.Abs(v)) * height * .5f + .5f);
                for (int px = 0; px < 4; px++) tex.SetPixel(px, py, new Color(1f, 1f, 1f, a));
            }
            tex.Apply();
            return tex;
        }
    }
}
