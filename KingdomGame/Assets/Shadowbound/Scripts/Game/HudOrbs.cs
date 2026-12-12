using System;
using UnityEngine;
using UnityEngine.UI;

namespace Shadowbound
{
    // Diablo tarzı can küresi: içinde bulutlu sıvı dönen camsı küre, Dungeon Pack'in taş kemerinden yapılmış
    // bakır kenarlı taş halkanın içinde durur (Resources/Hud/HudRing, kemerin aynalanmış hali).
    public partial class HudView
    {
        const float OrbSize = 190;
        // Halka resminde bakır kenarın iç yarıçapı resmin yarı genişliğinin 228/300'ü (taşlar ince bir banda sıkıştırıldı).
        const float RingInner = 228f / 300f;
        static Sprite orbBall, orbGloss, orbSwirl, orbSwirl2, orbShade;

        HudOrb hpOrb;
        HudManaBar manaBar;

        static Sprite OrbBall => orbBall != null ? orbBall : orbBall = OrbSprite(128, (x, y) =>
        {
            float r2 = x * x + y * y;
            float z = Mathf.Sqrt(Mathf.Max(0, 1 - r2));
            float shade = .4f + .6f * Mathf.Max(0, -.35f * x + .45f * y + .82f * z);
            return new Color(shade, shade, shade, Mathf.Clamp01((1 - Mathf.Sqrt(r2)) * 64));
        });

        static Sprite OrbGloss => orbGloss != null ? orbGloss : orbGloss = OrbSprite(64, (x, y) =>
            new Color(1, 1, 1, Mathf.Pow(Mathf.Clamp01(1 - Mathf.Sqrt(x * x + y * y)), 1.6f)));

        // Sıvının içindeki bulutlar: açıya göre burulan gürültü, kenara doğru söner.
        static Sprite OrbSwirl => orbSwirl != null ? orbSwirl : orbSwirl = SwirlSprite(3.1f, 1.7f);
        static Sprite OrbSwirl2 => orbSwirl2 != null ? orbSwirl2 : orbSwirl2 = SwirlSprite(11.4f, -2.3f);

        // Camın kenarı koyulaşır, alt kısmı biraz daha karanlık: küre derinlik kazanır.
        static Sprite OrbShade => orbShade != null ? orbShade : orbShade = OrbSprite(128, (x, y) =>
        {
            float r = Mathf.Sqrt(x * x + y * y);
            float edge = Mathf.SmoothStep(0, 1, (r - .5f) / .5f) * .8f + Mathf.Clamp01(-y) * .25f;
            return new Color(0, 0, 0, r > 1 ? 0 : Mathf.Clamp01(edge));
        });

        void BuildOrbs(RectTransform battle)
        {
            float ring = (OrbSize + 4) / RingInner;
            hpOrb = MakeOrb(battle, "Can", "CAN", new Vector2(14 + ring / 2, 6 + ring / 2), ring,
                new Color(.72f, .05f, .07f), new Color(1f, .42f, .36f), new Color(.1f, .015f, .02f), new Color(1f, .5f, .42f));
            BuildManaBar(battle);
        }

        // pos: kürenin merkezi, sol alt köşeye göre.
        HudOrb MakeOrb(RectTransform parent, string name, string caption, Vector2 pos, float ring,
            Color liquid, Color surface, Color empty, Color swirl)
        {
            RectTransform rect = Anchored(name, parent, Vector2.zero, pos, Vector2.one * ring);
            rect.pivot = Center;
            rect.anchoredPosition = pos;
            var orb = rect.gameObject.AddComponent<HudOrb>();

            Shape(rect, ViewUtil.Disc, new Color(0, 0, 0, .5f), Center, new Vector2(4, -7), Vector2.one * (ring - 8));
            Shape(rect, ViewUtil.Disc, new Color(.02f, .015f, .03f), Center, Vector2.zero, Vector2.one * (OrbSize + 10));
            Shape(rect, OrbBall, empty, Center, Vector2.zero, Vector2.one * OrbSize);

            orb.Trail = Liquid(rect, new Color(1f, .9f, .75f, .8f));
            orb.Surface = Liquid(rect, surface);

            // Sıvı alttan dolan bir maskenin içinde durur; içindeki küre ve bulutlar yerinde kalıp döner.
            orb.Fill = Anchored("Sıvı", rect, Center, new Vector2(0, -OrbSize / 2), new Vector2(OrbSize, 0));
            orb.Fill.pivot = new Vector2(.5f, 0);
            orb.Fill.anchoredPosition = new Vector2(0, -OrbSize / 2);
            orb.Fill.gameObject.AddComponent<RectMask2D>();
            InLiquid(orb.Fill, OrbBall, liquid);
            orb.SwirlA = InLiquid(orb.Fill, OrbSwirl, swirl.WithAlpha(.45f));
            orb.SwirlB = InLiquid(orb.Fill, OrbSwirl2, (liquid * .45f).WithAlpha(.6f));

            Shape(rect, OrbShade, Color.white, Center, Vector2.zero, Vector2.one * OrbSize);
            Shape(rect, OrbGloss, new Color(1, 1, 1, .3f), Center, new Vector2(-18, 44), new Vector2(OrbSize * .52f, OrbSize * .28f));
            Shape(rect, OrbGloss, new Color(1, 1, 1, .12f), Center, new Vector2(30, -50), new Vector2(OrbSize * .3f, OrbSize * .12f));
            Shape(rect, Resources.Load<Sprite>("Hud/HudRing"), Color.white, Center, Vector2.zero, Vector2.one * ring);

            orb.Value = Label(rect, "", 42, TextAnchor.MiddleCenter, Center, new Vector2(0, 2), new Vector2(OrbSize, 60));
            orb.Value.fontStyle = FontStyle.Bold;
            orb.Value.gameObject.AddComponent<Outline>().effectDistance = new Vector2(2, -2);
            Text title = Heading(rect, caption, 22, TextAnchor.MiddleCenter, Center, new Vector2(0, -44), new Vector2(OrbSize, 28));
            title.color = ViewUtil.Gold;
            title.gameObject.AddComponent<Outline>().effectDistance = new Vector2(2, -2);
            return orb;
        }

        // Maskenin altına oturur ama merkezi kürenin merkezinde kalır; dönüş de merkez etrafında olur.
        static RectTransform InLiquid(RectTransform fill, Sprite sprite, Color color)
        {
            RectTransform rect = Shape(fill, sprite, color, new Vector2(.5f, 0), Vector2.zero, Vector2.one * OrbSize).rectTransform;
            rect.pivot = Center;
            rect.anchoredPosition = new Vector2(0, OrbSize / 2);
            return rect;
        }

        static Image Liquid(RectTransform orb, Color color)
        {
            Image image = Shape(orb, OrbBall, color, Center, Vector2.zero, Vector2.one * OrbSize);
            image.type = Image.Type.Filled;
            image.fillMethod = Image.FillMethod.Vertical;
            image.fillOrigin = (int)Image.OriginVertical.Bottom;
            image.fillAmount = 0;
            return image;
        }

        static Sprite SwirlSprite(float seed, float twist) => OrbSprite(128, (x, y) =>
        {
            float r = Mathf.Sqrt(x * x + y * y);
            float a = Mathf.Atan2(y, x) + twist * r;
            float u = Mathf.Cos(a) * r * 2.2f + seed, v = Mathf.Sin(a) * r * 2.2f + seed;
            float n = Mathf.PerlinNoise(u, v) * .65f + Mathf.PerlinNoise(u * 2.3f + 5, v * 2.3f + 5) * .35f;
            float cloud = Mathf.SmoothStep(0, 1, (n - .42f) / .4f);
            return new Color(1, 1, 1, r > 1 ? 0 : cloud * Mathf.Clamp01((1 - r) * 6));
        });

        static Sprite OrbSprite(int size, Func<float, float, Color> pixel)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    tex.SetPixel(x, y, pixel((x + .5f) / size * 2 - 1, (y + .5f) / size * 2 - 1));
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), Vector2.one * .5f, size);
        }
    }

    public class HudOrb : MonoBehaviour
    {
        const float OrbSize = 190;
        public Image Surface, Trail;
        public RectTransform Fill, SwirlA, SwirlB;
        public Text Value;
        float level, trail, target, hold;
        bool primed;

        public void Set(int value, int max)
        {
            Value.text = $"{value}/{max}";
            float full = max > 0 ? Mathf.Clamp01((float)value / max) : 0;
            if (!primed)
            {
                level = trail = full;
                primed = true;
            }
            if (full < target) hold = .45f;
            if (full > trail) trail = full;
            target = full;
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            float now = Time.unscaledTime;
            float k = 1 - Mathf.Exp(-8 * dt);
            level = Mathf.Lerp(level, target, k);
            if (hold > 0) hold -= dt;
            else trail = Mathf.MoveTowards(trail, level, .5f * dt);
            trail = Mathf.Max(trail, level);

            float wave = Mathf.Sin(now * 2.4f) * .008f;
            // Hasar izi yalnızca can düşerken, sıvının üstünde kısa süre görünür.
            Trail.fillAmount = trail > level + .002f ? trail : 0;
            Surface.fillAmount = level > .005f && level < .995f ? level + .024f + wave : 0;
            Fill.sizeDelta = new Vector2(OrbSize, OrbSize * level);
            SwirlA.localRotation = Quaternion.Euler(0, 0, now * 14f);
            SwirlB.localRotation = Quaternion.Euler(0, 0, -now * 9f);
        }
    }
}
