using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Shadowbound
{
    // Gölge enerjisi (kuraldaki mana): öteki kutularla aynı kitap kapağı paneli, içinde her enerji puanı için
    // yan yana küçük bir küre. Panelin uçları sabit, ortası küre sayısı kadar uzar:
    // enerji tavanı artınca bar genişler. Kürelerin içinde koyu mor sıvı ve dönen bulutlar var; alttan dolarlar,
    // seçili kartın harcayacakları yanıp söner.
    public partial class HudView
    {
        const float ManaCap = 22, ManaHeight = 84;
        const float GemSize = 52, GemPitch = 60;
        static readonly Color SocketRim = new Color(.16f, .12f, .21f);
        static Sprite gemSocket, gemBody, gemShade;

        // Koyu kenarlı yuva.
        static Sprite GemSocket => gemSocket != null ? gemSocket : gemSocket = ShapeSprite(96, 96, (x, y) =>
        {
            float r = Mathf.Sqrt(x * x + y * y);
            Color inner = Color.Lerp(new Color(.012f, .008f, .03f), new Color(.05f, .03f, .09f), Mathf.Clamp01(.5f + y * .5f));
            Color c = r > .86f ? SocketRim * (1.15f + .35f * y) : inner;
            c.a = Mathf.Clamp01((1 - r) * 48);
            return c;
        });

        // Küre gövdesi: sol üstten ışık alan top; renk Image'tan gelir.
        static Sprite GemBody => gemBody != null ? gemBody : gemBody = ShapeSprite(96, 96, (x, y) =>
        {
            float r2 = (x * x + y * y) / (.84f * .84f);
            float z = Mathf.Sqrt(Mathf.Max(0, 1 - r2));
            float shade = .45f + .55f * Mathf.Max(0, -.35f * x + .45f * y + .82f * z);
            return new Color(shade, shade, shade, Mathf.Clamp01((1 - Mathf.Sqrt(r2)) * 40));
        });

        // Camın kenarı koyulaşır: küre derinlik kazanır.
        static Sprite GemShade => gemShade != null ? gemShade : gemShade = ShapeSprite(96, 96, (x, y) =>
        {
            float r = Mathf.Sqrt(x * x + y * y) / .84f;
            float edge = Mathf.SmoothStep(0, 1, (r - .45f) / .55f) * .8f + Mathf.Clamp01(-y) * .2f;
            return new Color(0, 0, 0, r > 1 ? 0 : Mathf.Clamp01(edge) * Mathf.Clamp01((1 - r) * 40 + .2f));
        });

        void BuildManaBar(RectTransform battle)
        {
            RectTransform rect = Anchored("Gölge Enerji", battle, Vector2.right, new Vector2(-24, 18), new Vector2(ManaCap * 2 + GemPitch * 2, ManaHeight));
            manaBar = rect.gameObject.AddComponent<HudManaBar>();

            Framed(Rect("Panel", rect, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero), Stone, Metal, Corner(new Vector2(1000, ManaHeight)));

            manaBar.Cells = Rect("Küreler", rect, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            manaBar.Cap = ManaCap;
            manaBar.Pitch = GemPitch;
            manaBar.GemSize = Vector2.one * GemSize;
            manaBar.Socket = GemSocket;
            manaBar.Body = GemBody;
            manaBar.Shade = GemShade;
            manaBar.Gloss = OrbGloss;
            manaBar.Swirl = OrbSwirl;
            manaBar.Swirl2 = OrbSwirl2;

            Text title = Heading(rect, "GÖLGE ENERJİ", 22, TextAnchor.MiddleLeft, TopLeft, new Vector2(14, 22), new Vector2(260, 30));
            title.color = ViewUtil.Gold;
            title.gameObject.AddComponent<Outline>().effectDistance = new Vector2(2, -2);
            manaBar.Spend = Label(rect, "", 28, TextAnchor.MiddleRight, new Vector2(1, 1), new Vector2(-96, 26), new Vector2(70, 34));
            manaBar.Spend.fontStyle = FontStyle.Bold;
            manaBar.Spend.gameObject.AddComponent<Outline>().effectDistance = new Vector2(2, -2);
            manaBar.Value = Label(rect, "", 34, TextAnchor.MiddleRight, new Vector2(1, 1), new Vector2(-12, 26), new Vector2(90, 40));
            manaBar.Value.fontStyle = FontStyle.Bold;
            manaBar.Value.gameObject.AddComponent<Outline>().effectDistance = new Vector2(2, -2);

            // Tur düğmeleri barın üstüne dizilir.
            StackButton(recallButton, new Vector2(-24, ManaHeight + 18 + 40 + 84));
            StackButton(passButton, new Vector2(-24, ManaHeight + 18 + 40));
        }

        // pixel: -1..1 aralığında x ve y.
        static Sprite ShapeSprite(int width, int height, System.Func<float, float, Color> pixel)
        {
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                    tex.SetPixel(x, y, pixel((x + .5f) / width * 2 - 1, (y + .5f) / height * 2 - 1));
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, width, height), Vector2.one * .5f, 100);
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
        public float Cap, Pitch;
        public Vector2 GemSize;
        static readonly Color Liquid = new Color(.26f, .06f, .46f);
        static readonly Color Cloud = new Color(.78f, .5f, 1f, .5f);
        static readonly Color Deep = new Color(.05f, .01f, .12f, .65f);
        static readonly Color Spending = new Color(.95f, .82f, 1f);

        public RectTransform Cells;
        public Sprite Socket, Body, Shade, Gloss, Swirl, Swirl2;
        public Text Value, Spend;

        class Cell
        {
            public Image Socket, Body, Cloud, Deep, Gloss;
            public RectTransform Fill;
            public float Level, Phase;
        }

        readonly List<Cell> cells = new List<Cell>();
        int mana, spend, max;

        // slots: ileride açılabilecekler dahil yuva sayısı. max'tan sonrakiler kilitli görünür.
        public void Set(int value, int max, int spending, int slots)
        {
            // Yuvalar ya da o an elde olan fazlası kadar küre; bar ona göre uzar.
            int count = Mathf.Max(1, Mathf.Max(slots, Mathf.Max(max, value)));
            if (cells.Count != count) Build(count);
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
            var levels = new List<float>();
            foreach (Cell c in cells) levels.Add(c.Level);
            foreach (Transform child in Cells) Destroy(child.gameObject);
            cells.Clear();
            for (int i = 0; i < count; i++)
            {
                RectTransform root = Piece(Cells, null, Color.clear, GemSize).rectTransform;
                root.anchorMin = root.anchorMax = new Vector2(0, .5f);
                root.anchoredPosition = new Vector2(Cap + (i + .5f) * Pitch, 0);
                var cell = new Cell { Level = i < levels.Count ? levels[i] : 0, Phase = i * 1.7f };
                cell.Socket = Piece(root, Socket, Color.white, GemSize);

                // Dolum: alttan yükselen bir kırpma; içindeki küre gövdesi kendi şekliyle maskelenir.
                cell.Fill = Piece(root, null, Color.clear, new Vector2(GemSize.x, 0)).rectTransform;
                cell.Fill.anchorMin = cell.Fill.anchorMax = cell.Fill.pivot = new Vector2(.5f, 0);
                cell.Fill.gameObject.AddComponent<RectMask2D>();
                cell.Body = Piece(cell.Fill, Body, Liquid, GemSize);
                RectTransform body = cell.Body.rectTransform;
                body.anchorMin = body.anchorMax = new Vector2(.5f, 0);
                body.anchoredPosition = new Vector2(0, GemSize.y / 2);
                body.gameObject.AddComponent<Mask>().showMaskGraphic = true;
                cell.Cloud = Piece(body, Swirl, Cloud, GemSize * 1.1f);
                cell.Deep = Piece(body, Swirl2, Deep, GemSize * 1.1f);

                Piece(root, Shade, Color.white, GemSize);
                cell.Gloss = Piece(root, Gloss, new Color(1, 1, 1, .4f), new Vector2(GemSize.x * .42f, GemSize.y * .24f));
                cell.Gloss.rectTransform.anchoredPosition = new Vector2(-.1f * GemSize.x, .2f * GemSize.y);
                cells.Add(cell);
            }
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
            for (int i = 0; i < cells.Count; i++)
            {
                Cell cell = cells[i];
                // Küreler soldan sağa sırayla dolup boşalır.
                bool ready = i == 0 || Mathf.Abs(cells[i - 1].Level - (i - 1 < mana ? 1 : 0)) < .01f;
                float target = i < mana ? 1 : 0;
                if (ready || target < cell.Level) cell.Level = Mathf.MoveTowards(cell.Level, target, step);
                cell.Fill.sizeDelta = new Vector2(GemSize.x, GemSize.y * cell.Level);

                bool spent = i >= mana - spend && i < mana;
                cell.Body.color = spent ? Color.Lerp(Liquid, Spending, blink * .85f) : Liquid;
                cell.Cloud.color = spent ? Cloud.WithAlpha(Mathf.Lerp(.2f, .9f, blink)) : Cloud;
                cell.Cloud.rectTransform.localRotation = Quaternion.Euler(0, 0, now * 22f + cell.Phase * 40f);
                cell.Deep.rectTransform.localRotation = Quaternion.Euler(0, 0, -now * 14f + cell.Phase * 25f);
                cell.Gloss.enabled = cell.Level > .9f;
                // Henüz açılmamış yuva: bakırı sönük, gri ve yarı saydam.
                bool locked = i >= max && i >= mana;
                cell.Socket.color = locked ? new Color(.42f, .42f, .48f, .55f) : Color.white;
            }
            Spend.color = Spending.WithAlpha(Mathf.Lerp(.45f, 1f, blink));
        }
    }
}
