using System;
using System.Collections;
using UnityEngine;

namespace Shadowbound
{
    public static class ViewUtil
    {
        public const float CameraPitch = 35f;
        public const float CameraYaw = 45f;
        // Q/E ile dönen kameranın o anki açısı; çizimler buna döner. Işık ve gölge yönü CameraYaw'da kalır.
        public static float ViewYaw { get; set; } = CameraYaw;

        public static readonly Color Violet = new Color(0.66f, 0.42f, 1f);
        public static readonly Color Danger = new Color(1f, 0.16f, 0.14f);
        public static readonly Color Gold = new Color(1f, 0.82f, 0.4f);
        public static readonly Color HealGreen = new Color(0.4f, 1f, 0.5f);

        static Sprite square, disc, softDisc, frame, fill, hatch;

        // Resources/Characters/goblin_attack.png gibi; dosya yoksa null.
        public static Sprite Pose(UnitKind kind, string pose) =>
            Resources.Load<Sprite>($"Characters/{kind.ToString().ToLowerInvariant()}_{pose}");

        // Aynı karakterin renk çeşitleri: goblin_idle, goblin_idle2, goblin_idle3...
        public static Sprite[] Looks(UnitKind kind)
        {
            var looks = new System.Collections.Generic.List<Sprite>();
            for (int i = 1; ; i++)
            {
                Sprite look = Pose(kind, i == 1 ? "idle" : "idle" + i);
                if (look == null) return looks.ToArray();
                looks.Add(look);
            }
        }

        public static Vector3 Origin { get; set; }

        public static Vector3 World(Vector2Int tile, float y = 0f) => Origin + new Vector3(tile.x, y, tile.y);

        public static Vector2Int Tile(Vector3 world) =>
            new Vector2Int(Mathf.RoundToInt(world.x - Origin.x), Mathf.RoundToInt(world.z - Origin.z));

        public static Sprite Square => square != null ? square : square = MakeSprite(8, (x, y) => 1f);
        public static Sprite Disc => disc != null ? disc : disc = MakeSprite(64, (x, y) => Mathf.Clamp01((1f - Mathf.Sqrt(x * x + y * y)) * 16f));
        // Ortası dolu, kenarı yavaşça sönen leke: yer gölgeleri keskin durmasın.
        public static Sprite SoftDisc => softDisc != null ? softDisc : softDisc = MakeSprite(128, (x, y) =>
        {
            float r = Mathf.Sqrt(x * x + y * y);
            return 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.3f, 1f, r));
        });
        public static Sprite Frame => frame != null ? frame : frame = MakeSprite(64, (x, y) => { float d = RoundBox(x, y); return Edge(-d) * Edge(d + .17f); });
        public static Sprite Fill => fill != null ? fill : fill = MakeSprite(64, (x, y) => Edge(-RoundBox(x, y)));
        public static Sprite Hatch => hatch != null ? hatch : hatch = MakeSprite(128, (x, y) =>
            Edge(-RoundBox(x, y)) * (Mathf.Repeat((x + y) * 2.5f, 1f) < .5f ? 1f : .3f));

        static float RoundBox(float x, float y)
        {
            const float r = .28f;
            float qx = Mathf.Abs(x) - (1 - r), qy = Mathf.Abs(y) - (1 - r);
            return new Vector2(Mathf.Max(qx, 0), Mathf.Max(qy, 0)).magnitude + Mathf.Min(Mathf.Max(qx, qy), 0) - r;
        }

        static float Edge(float d) => Mathf.Clamp01(d * 30f);

        static Sprite MakeSprite(int size, Func<float, float, float> alpha)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    tex.SetPixel(x, y, new Color(1, 1, 1, alpha((x + .5f) / size * 2 - 1, (y + .5f) / size * 2 - 1)));
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), Vector2.one * .5f, size);
        }

        public static SpriteRenderer NewSprite(string name, Transform parent, Sprite sprite, Color color, int order)
        {
            var renderer = new GameObject(name).AddComponent<SpriteRenderer>();
            renderer.transform.SetParent(parent, false);
            renderer.sprite = sprite;
            renderer.color = color;
            renderer.sortingOrder = order;
            return renderer;
        }

        public static Color WithAlpha(this Color c, float a) => new Color(c.r, c.g, c.b, a);

        public static IEnumerator Tween(float duration, Action<float> step)
        {
            for (float t = 0; t < duration; t += Time.deltaTime)
            {
                step(t / duration);
                yield return null;
            }
            step(1f);
        }

        public static float EaseOut(float t) => 1f - (1f - t) * (1f - t) * (1f - t);
    }
}
