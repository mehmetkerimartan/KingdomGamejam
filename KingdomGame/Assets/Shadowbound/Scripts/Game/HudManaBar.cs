using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Shadowbound
{
    // Mana: can halkasıyla aynı taş ve bakır desenden altıgen bir çerçeve, içinde her mana puanı için yan yana
    // altıgen bir mücevher. Çerçeve (Resources/Hud/HudHexFrame) uçları sabit, ortası her mücevher için bir taş dizisi
    // uzayacak şekilde döşenir: mana tavanı artınca bar kendiliğinden genişler.
    // Mücevherler alttan dolar; seçili kartın harcayacakları yanıp söner.
    public partial class HudView
    {
        // Çerçeve resmi 348x220, iki katı çözünürlükte: 120 piksellik uçlar ve 108 piksellik, bir mücevherlik orta parça.
        const float HexScale = 1.6f, HexCap = 120 / HexScale, HexPitch = 108 / HexScale, HexHeight = 220 / HexScale;
        static readonly Color Copper = new Color(.83f, .55f, .27f);
        static Sprite hexSocket, hexGem;

        static float HexEdge(float x, float y) =>
            Mathf.Max(Mathf.Abs(x), Mathf.Abs(.5f * x + .866f * y), Mathf.Abs(-.5f * x + .866f * y)) / .866f;

        // Bakır kenarlı koyu yuva.
        static Sprite HexSocket => hexSocket != null ? hexSocket : hexSocket = OrbSprite(128, (x, y) =>
        {
            float e = HexEdge(x, y);
            Color inner = Color.Lerp(new Color(.01f, .015f, .04f), new Color(.05f, .07f, .14f), Mathf.Clamp01(.5f + y * .5f));
            Color c = e > .86f ? Copper * (1.05f - .35f * Mathf.Clamp01(-y)) : inner;
            c.a = Mathf.Clamp01((1 - e) * 50);
            return c;
        });

        // Yontulmuş mücevher: düz bir tepe yüzü ve ışığı sol üstten alan altı yan yüz; renk Image'tan gelir.
        static Sprite HexGem => hexGem != null ? hexGem : hexGem = OrbSprite(128, (x, y) =>
        {
            float e = HexEdge(x, y);
            if (e > .84f) return Color.clear;
            float shade;
            if (e < .5f) shade = .9f + .1f * y;
            else
            {
                float sector = Mathf.Floor(Mathf.Repeat(Mathf.Atan2(y, x) + Mathf.PI / 6, 2 * Mathf.PI) / (Mathf.PI / 3));
                float angle = sector * Mathf.PI / 3;
                float light = Mathf.Cos(angle) * -.55f + Mathf.Sin(angle) * .83f;
                shade = .62f + .32f * light;
            }
            if (Mathf.Abs(e - .5f) < .025f) shade += .18f;
            return new Color(shade, shade, shade, Mathf.Clamp01((.84f - e) * 60));
        });

        void BuildManaBar(RectTransform battle)
        {
            RectTransform rect = Anchored("Mana", battle, Vector2.right, new Vector2(-30, 24), new Vector2(HexCap * 2 + HexPitch * 2, HexHeight));
            manaBar = rect.gameObject.AddComponent<HudManaBar>();

            Image frame = Shape(rect, Resources.Load<Sprite>("Hud/HudHexFrame"), Color.white, Center, Vector2.zero, Vector2.zero);
            frame.rectTransform.anchorMin = Vector2.zero;
            frame.rectTransform.anchorMax = Vector2.one;
            frame.type = Image.Type.Tiled;
            frame.pixelsPerUnitMultiplier = HexScale;

            manaBar.Cells = Rect("Mücevherler", rect, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            manaBar.Cap = HexCap;
            manaBar.Pitch = HexPitch;
            manaBar.GemSize = HexPitch * .84f;
            manaBar.Socket = HexSocket;
            manaBar.Gem = HexGem;
            manaBar.Gloss = OrbGloss;

            Text title = Heading(rect, "MANA", 24, TextAnchor.MiddleLeft, TopLeft, new Vector2(18, 26), new Vector2(160, 32));
            title.color = ViewUtil.Gold;
            title.gameObject.AddComponent<Outline>().effectDistance = new Vector2(2, -2);
            manaBar.Spend = Label(rect, "", 28, TextAnchor.MiddleRight, new Vector2(1, 1), new Vector2(-96, 26), new Vector2(70, 34));
            manaBar.Spend.fontStyle = FontStyle.Bold;
            manaBar.Spend.gameObject.AddComponent<Outline>().effectDistance = new Vector2(2, -2);
            manaBar.Value = Label(rect, "", 34, TextAnchor.MiddleRight, new Vector2(1, 1), new Vector2(-16, 26), new Vector2(90, 40));
            manaBar.Value.fontStyle = FontStyle.Bold;
            manaBar.Value.gameObject.AddComponent<Outline>().effectDistance = new Vector2(2, -2);

            // Tur düğmeleri barın üstüne dizilir.
            StackButton(recallButton, new Vector2(-30, HexHeight + 24 + 40 + 84));
            StackButton(passButton, new Vector2(-30, HexHeight + 24 + 40));
        }

        static void StackButton(Button button, Vector2 pos)
        {
            var rect = (RectTransform)button.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.right;
            rect.anchoredPosition = pos;
        }
    }

    public class HudManaBar : MonoBehaviour
    {
        public float Cap, Pitch, GemSize;
        static readonly Color Full = new Color(.3f, .58f, 1f);
        static readonly Color Spending = new Color(.75f, .93f, 1f);

        public RectTransform Cells;
        public Sprite Socket, Gem, Gloss;
        public Text Value, Spend;
        readonly List<Image> gems = new List<Image>();
        readonly List<Image> glosses = new List<Image>();
        readonly List<float> levels = new List<float>();
        int mana, spend, max;
        readonly List<Image> sockets = new List<Image>();

        // slots: ileride açılabilecekler dahil yuva sayısı. max'tan sonrakiler kilitli görünür.
        public void Set(int value, int max, int spending, int slots)
        {
            // Yuvalar ya da o an elde olan fazlası kadar mücevher; bar ona göre uzar.
            int count = Mathf.Max(1, Mathf.Max(slots, Mathf.Max(max, value)));
            if (gems.Count != count) Build(count);
            this.max = max;
            mana = value;
            spend = Mathf.Clamp(spending, 0, value);
            Value.text = $"{value}/{max}";
            Spend.text = spend > 0 ? "-" + spend : "";
        }

        void Build(int count)
        {
            var rect = (RectTransform)transform;
            rect.sizeDelta = new Vector2(Cap * 2 + Pitch * count, rect.sizeDelta.y);
            foreach (Transform child in Cells) Destroy(child.gameObject);
            gems.Clear();
            glosses.Clear();
            sockets.Clear();
            for (int i = 0; i < count; i++)
            {
                var cell = new GameObject("Mücevher", typeof(RectTransform)).GetComponent<RectTransform>();
                cell.SetParent(Cells, false);
                cell.anchorMin = cell.anchorMax = new Vector2(0, .5f);
                cell.sizeDelta = Vector2.one * GemSize;
                cell.anchoredPosition = new Vector2(Cap + (i + .5f) * Pitch, 0);

                sockets.Add(Piece(cell, Socket, Color.white, Vector2.one * GemSize));
                Image gem = Piece(cell, Gem, Full, Vector2.one * GemSize);
                gem.type = Image.Type.Filled;
                gem.fillMethod = Image.FillMethod.Vertical;
                gem.fillOrigin = (int)Image.OriginVertical.Bottom;
                gem.fillAmount = i < levels.Count ? levels[i] : 0;
                Image gloss = Piece(cell, Gloss, new Color(1, 1, 1, .35f), new Vector2(GemSize * .42f, GemSize * .2f));
                gloss.rectTransform.anchoredPosition = new Vector2(-.09f, .22f) * GemSize;
                gems.Add(gem);
                glosses.Add(gloss);
            }
            while (levels.Count < count) levels.Add(0);
            if (levels.Count > count) levels.RemoveRange(count, levels.Count - count);
        }

        static Image Piece(RectTransform parent, Sprite sprite, Color color, Vector2 size)
        {
            var rect = new GameObject("Parça", typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.sizeDelta = size;
            Image image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        void Update()
        {
            float now = Time.unscaledTime;
            float step = 4 * Time.unscaledDeltaTime;
            float blink = .5f + .5f * Mathf.Sin(now * 7f);
            for (int i = 0; i < gems.Count; i++)
            {
                // Mücevherler soldan sağa sırayla dolup boşalır.
                bool ready = i == 0 || Mathf.Abs(levels[i - 1] - (i - 1 < mana ? 1 : 0)) < .01f;
                float target = i < mana ? 1 : 0;
                if (ready || target < levels[i]) levels[i] = Mathf.MoveTowards(levels[i], target, step);
                gems[i].fillAmount = levels[i];
                bool spent = i >= mana - spend && i < mana;
                gems[i].color = spent ? Spending.WithAlpha(Mathf.Lerp(.2f, 1f, blink)) : Full;
                glosses[i].enabled = levels[i] > .9f;
                // Henüz açılmamış yuva: bakırı sönük, gri ve yarı saydam.
                bool locked = i >= max && i >= mana;
                sockets[i].color = locked ? new Color(.42f, .42f, .48f, .55f) : Color.white;
            }
            Spend.color = Spending.WithAlpha(Mathf.Lerp(.45f, 1f, blink));
        }
    }
}
