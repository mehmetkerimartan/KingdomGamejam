using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Shadowbound
{
    // Kenney Fantasy UI Borders parçaları: koyu taş zemin, üstünde eski metal çerçeve.
    public partial class HudView
    {
        static readonly Color Stone = new Color(.075f, .062f, .095f, .94f);
        static readonly Color Metal = new Color(.6f, .54f, .47f);
        static readonly Color MetalDim = new Color(.36f, .33f, .3f);
        static readonly Dictionary<string, Sprite> skins = new Dictionary<string, Sprite>();

        static Sprite Skin(string name)
        {
            if (!skins.TryGetValue(name, out Sprite sprite)) skins[name] = sprite = Resources.Load<Sprite>("UI/" + name);
            return sprite;
        }

        // Kenney parçası yoksa düz renk kutuya düşer.
        static Image Framed(RectTransform rect, string style, Color fill, Color frame, float corner = 1)
        {
            var image = rect.gameObject.AddComponent<Image>();
            image.color = fill;
            image.raycastTarget = false;
            Sprite back = Skin(style + "-fill");
            if (back == null) return image;
            Slice(image, back, corner);

            RectTransform edge = Rect("Çerçeve", rect, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var line = edge.gameObject.AddComponent<Image>();
            Slice(line, Skin(style + "-frame"), corner);
            line.color = frame;
            line.raycastTarget = false;
            return image;
        }

        static void Slice(Image image, Sprite sprite, float corner)
        {
            image.sprite = sprite;
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = 1 / corner;
        }

        // Başlığın iki yanına süslü çizgi.
        void Ornaments(Text heading, Color color)
        {
            Sprite divider = Skin("divider");
            if (divider == null) return;
            RectTransform text = heading.rectTransform;
            float gap = Mathf.Min(heading.preferredWidth, text.sizeDelta.x) / 2 + 24;
            for (int side = -1; side <= 1; side += 2)
            {
                // Sağdaki aynalanır; pivot sağ kenarda olunca aynalanan çizgi yazıdan dışarı doğru uzar.
                RectTransform rect = Anchored("Süs", text.parent, text.anchorMin, Vector2.zero, new Vector2(288, 54));
                rect.pivot = new Vector2(1, .5f);
                rect.localScale = new Vector3(-side, 1, 1);
                rect.anchoredPosition = text.anchoredPosition + new Vector2(side * gap, 0);
                var image = rect.gameObject.AddComponent<Image>();
                image.sprite = divider;
                image.color = color;
                image.raycastTarget = false;
            }
        }

        Text PageTitle(Transform page, string text, int size, float y)
        {
            Text title = Heading(page, text, size, TextAnchor.MiddleCenter, Center, new Vector2(0, y), new Vector2(1500, size * 1.5f));
            Ornaments(title, Metal);
            return title;
        }
    }
}
