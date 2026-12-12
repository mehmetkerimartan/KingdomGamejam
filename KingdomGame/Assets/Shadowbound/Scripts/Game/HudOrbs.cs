using System;
using UnityEngine;
using UnityEngine.UI;

namespace Shadowbound
{
    public partial class HudView
    {
        const float OrbSize = 200;
        static Sprite orbBall, orbGloss;

        HudOrb hpOrb, manaOrb;

        static Sprite OrbBall => orbBall != null ? orbBall : orbBall = OrbSprite(128, (x, y) =>
        {
            float r2 = x * x + y * y;
            float z = Mathf.Sqrt(Mathf.Max(0, 1 - r2));
            float shade = .4f + .6f * Mathf.Max(0, -.35f * x + .45f * y + .82f * z);
            return new Color(shade, shade, shade, Mathf.Clamp01((1 - Mathf.Sqrt(r2)) * 64));
        });

        static Sprite OrbGloss => orbGloss != null ? orbGloss : orbGloss = OrbSprite(64, (x, y) =>
            new Color(1, 1, 1, Mathf.Pow(Mathf.Clamp01(1 - Mathf.Sqrt(x * x + y * y)), 1.6f)));

        void BuildOrbs(RectTransform battle)
        {
            hpOrb = MakeOrb(battle, "Can", "CAN", new Vector2(0, 0), new Vector2(40, 30),
                new Color(.78f, .07f, .1f), new Color(1f, .42f, .36f), new Color(.12f, .02f, .03f));
            manaOrb = MakeOrb(battle, "Mana", "MANA", new Vector2(1, 0), new Vector2(-40, 30),
                new Color(.5f, .26f, 1f), new Color(.8f, .66f, 1f), new Color(.06f, .03f, .13f));
        }

        HudOrb MakeOrb(RectTransform parent, string name, string caption, Vector2 anchor, Vector2 pos, Color liquid, Color surface, Color empty)
        {
            RectTransform rect = Anchored(name, parent, anchor, pos, Vector2.one * (OrbSize + 24));
            var orb = rect.gameObject.AddComponent<HudOrb>();

            Shape(rect, ViewUtil.Disc, new Color(.46f, .36f, .22f), Center, Vector2.zero, Vector2.one * (OrbSize + 24));
            Shape(rect, ViewUtil.Disc, new Color(.03f, .02f, .04f), Center, Vector2.zero, Vector2.one * (OrbSize + 8));
            Shape(rect, OrbBall, empty, Center, Vector2.zero, Vector2.one * OrbSize);
            orb.Trail = Liquid(rect, new Color(1f, .9f, .75f, .8f));
            orb.Surface = Liquid(rect, surface);
            orb.Preview = Liquid(rect, ManaPreview);
            orb.Liquid = Liquid(rect, liquid);
            Shape(rect, OrbGloss, new Color(1, 1, 1, .22f), Center, new Vector2(-14, 46), new Vector2(OrbSize * .58f, OrbSize * .32f));

            orb.Value = Label(rect, "", 44, TextAnchor.MiddleCenter, Center, Vector2.zero, new Vector2(OrbSize, 60));
            orb.Value.fontStyle = FontStyle.Bold;
            orb.Value.gameObject.AddComponent<Outline>().effectDistance = new Vector2(2, -2);
            Text title = Heading(rect, caption, 22, TextAnchor.MiddleCenter, new Vector2(.5f, 1), new Vector2(0, 30), new Vector2(OrbSize, 28));
            title.color = ViewUtil.Gold;
            title.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(2, -2);
            return orb;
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
        public Image Liquid, Surface, Preview, Trail;
        public Text Value;
        float level, after, trail, target, targetAfter, hold;
        bool primed;

        // spend: seçili kartın harcayacağı kısım, sıvının üstünde altın renkle görünür.
        public void Set(int value, int max, int spend = 0)
        {
            Value.text = $"{value}/{max}";
            float full = max > 0 ? Mathf.Clamp01((float)value / max) : 0;
            float left = max > 0 ? Mathf.Clamp01((float)(value - spend) / max) : 0;
            if (!primed)
            {
                level = after = trail = full;
                primed = true;
            }
            if (full < target) hold = .45f;
            if (full > trail) trail = full;
            target = full;
            targetAfter = left;
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            float k = 1 - Mathf.Exp(-8 * dt);
            level = Mathf.Lerp(level, target, k);
            after = Mathf.Lerp(after, targetAfter, k);
            if (hold > 0) hold -= dt;
            else trail = Mathf.MoveTowards(trail, level, .5f * dt);
            trail = Mathf.Max(trail, level);

            float wave = Mathf.Sin(Time.unscaledTime * 2.4f) * .008f;
            Trail.fillAmount = trail;
            Surface.fillAmount = level > .005f && level < .995f ? level + .024f + wave : 0;
            Preview.fillAmount = level;
            Liquid.fillAmount = Mathf.Min(after, level);
        }
    }
}
