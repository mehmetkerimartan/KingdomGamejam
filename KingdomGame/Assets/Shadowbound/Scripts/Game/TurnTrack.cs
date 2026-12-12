using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Shadowbound
{
    // Ekranın üstünde sıranın kimde olduğunu gösteren portre şeridi: gölge, şövalye, sonra düşmanlar.
    // HUD'dan ayrı bir tuvalde durur; HUD menüleri bunun üstünde kalır. Portreler ve yazı kutusu HUD'un
    // gotik demir çerçevesini giyer (Resources/UI/gothic-fill ve gothic-frame).
    public class TurnTrack : MonoBehaviour
    {
        public static readonly object ShadowKey = new object();

        static readonly Color ShadowColor = new Color(.66f, .42f, 1f);
        static readonly Color KnightColor = new Color(.35f, .72f, 1f);
        static readonly Color EnemyColor = new Color(1f, .32f, .26f);
        static readonly Color Back = new Color(.06f, .04f, .1f, .88f);
        const float Size = 72, Gap = 10, SideGap = 26, Top = -92;
        // Çerçevenin 88 piksellik köşesi portrede 14 piksel olsun.
        const float FrameScale = 88f / 14f;
        static readonly Color Gilt = new Color(.78f, .75f, .82f), GiltDim = new Color(.44f, .42f, .48f);
        static Sprite gothicFill, gothicFrame;
        static Sprite GothicFill => gothicFill != null ? gothicFill : gothicFill = Resources.Load<Sprite>("UI/gothic-fill");
        static Sprite GothicFrame => gothicFrame != null ? gothicFrame : gothicFrame = Resources.Load<Sprite>("UI/gothic-frame");

        class Slot
        {
            public object Key;
            public RectTransform Rect;
            public Image Bar;
            public Image Frame;
            public CanvasGroup Group;
            public Color Color;
        }

        readonly List<Slot> slots = new List<Slot>();
        RectTransform row;
        Text label;
        Image labelBack, labelFrame;
        CanvasGroup group;
        Font font;
        object current;

        public static TurnTrack Create(Font font)
        {
            var go = new GameObject("Sıra", typeof(Canvas), typeof(CanvasScaler));
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = -1;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = .5f;
            var track = go.AddComponent<TurnTrack>();
            track.font = font;
            track.Build();
            return track;
        }

        void Build()
        {
            group = gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = group.interactable = false;
            row = NewRect("Portreler", transform, new Vector2(0, Top), new Vector2(0, Size));
            labelBack = NewRect("Yazı arkası", transform, new Vector2(0, Top - Size - 8), new Vector2(0, 48)).gameObject.AddComponent<Image>();
            Dress(labelBack, GothicFill, new Color(.17f, .12f, .22f, .95f));
            labelFrame = NewRect("Çerçeve", labelBack.transform, Vector2.zero, Vector2.zero).gameObject.AddComponent<Image>();
            Stretch(labelFrame.rectTransform);
            Dress(labelFrame, GothicFrame, Gilt);
            label = NewRect("Yazı", transform, new Vector2(0, Top - Size - 14), new Vector2(1000, 36)).gameObject.AddComponent<Text>();
            label.font = font;
            label.fontSize = 26;
            label.alignment = TextAnchor.MiddleCenter;
            label.color = Color.white;
            label.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, .85f);
            Show(false);
        }

        public void Show(bool visible) => group.alpha = visible ? 1 : 0;

        // Sıra: önce oyuncu (gölge), sonra şövalye, sonra düşmanlar oynadıkları sırayla.
        public void SetOrder(Unit knight, IReadOnlyList<Unit> enemies)
        {
            var keys = new List<object> { ShadowKey, knight };
            foreach (Unit enemy in enemies) keys.Add(enemy);
            if (keys.Count == slots.Count && keys.TrueForAll(k => slots.Exists(s => s.Key == k))) return;

            foreach (Slot slot in slots) Destroy(slot.Rect.gameObject);
            slots.Clear();
            float width = keys.Count * Size + (keys.Count - 1) * Gap + SideGap;
            float x = -width / 2 + Size / 2;
            for (int i = 0; i < keys.Count; i++)
            {
                if (i == 2) x += SideGap;
                Unit unit = keys[i] as Unit;
                Color color = i == 0 ? ShadowColor : i == 1 ? KnightColor : EnemyColor;
                Sprite icon = ViewUtil.Pose(unit?.Kind ?? UnitKind.Knight, "idle");
                slots.Add(MakeSlot(keys[i], x, color, icon, i == 0, unit));
                x += Size + Gap;
            }
            current = null;
        }

        public void Highlight(object key, string text)
        {
            current = key;
            label.text = text;
            labelBack.rectTransform.sizeDelta = new Vector2(label.preferredWidth + 56, 48);
            Slot active = slots.Find(s => s.Key == key);
            label.color = active != null ? Color.Lerp(active.Color, Color.white, .55f) : Color.white;
        }

        void Update()
        {
            int activeIndex = slots.FindIndex(s => s.Key == current);
            for (int i = 0; i < slots.Count; i++)
            {
                Slot slot = slots[i];
                bool active = i == activeIndex;
                bool gone = slot.Key is Unit unit && !unit.Alive;
                bool done = activeIndex >= 0 && i < activeIndex;
                float scale = active ? 1.22f : 1f;
                float alpha = gone ? .18f : done ? .45f : 1f;
                slot.Rect.localScale = Vector3.one * Mathf.Lerp(slot.Rect.localScale.x, scale, Time.unscaledDeltaTime * 12f);
                slot.Group.alpha = Mathf.Lerp(slot.Group.alpha, alpha, Time.unscaledDeltaTime * 10f);
                slot.Frame.color = active ? Gilt : GiltDim;
                slot.Bar.enabled = active;
            }
        }

        Slot MakeSlot(object key, float x, Color color, Sprite icon, bool shadow, Unit unit)
        {
            RectTransform rect = NewRect("Portre", row, new Vector2(x, 0), new Vector2(Size, Size));
            Center(rect);
            Image back = rect.gameObject.AddComponent<Image>();
            Dress(back, GothicFill, Color.Lerp(Back, color, shadow ? .4f : .2f).WithAlpha(.95f));

            if (icon != null)
            {
                Image face = NewRect("Yüz", rect, new Vector2(0, -4), new Vector2(Size - 8, Size - 8)).gameObject.AddComponent<Image>();
                Center(face.rectTransform);
                face.sprite = icon;
                face.preserveAspect = true;
                // Gölge, şövalyenin kara silueti.
                face.color = shadow ? new Color(.05f, .02f, .1f) : Color.white;
            }
            else
            {
                Text letter = NewRect("Harf", rect, Vector2.zero, new Vector2(Size, Size)).gameObject.AddComponent<Text>();
                Center(letter.rectTransform);
                letter.font = font;
                letter.fontSize = 38;
                letter.alignment = TextAnchor.MiddleCenter;
                letter.color = color;
                string name = unit?.Def.displayName;
                letter.text = string.IsNullOrEmpty(name) ? "?" : name.Substring(0, 1);
            }

            Image frame = NewRect("Çerçeve", rect, Vector2.zero, Vector2.zero).gameObject.AddComponent<Image>();
            Stretch(frame.rectTransform);
            Dress(frame, GothicFrame, GiltDim);

            Image bar = NewRect("Çizgi", rect, new Vector2(0, -Size / 2 - 8), new Vector2(Size - 12, 5)).gameObject.AddComponent<Image>();
            Center(bar.rectTransform);
            bar.color = color;

            return new Slot
            {
                Key = key, Rect = rect, Bar = bar, Frame = frame, Color = color,
                Group = rect.gameObject.AddComponent<CanvasGroup>()
            };
        }

        static void Center(RectTransform rect) => rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);

        static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.anchoredPosition = rect.sizeDelta = Vector2.zero;
        }

        // Doku yoksa düz renk kutuda kalır.
        static void Dress(Image image, Sprite sprite, Color color)
        {
            image.color = color;
            image.raycastTarget = false;
            if (sprite == null) return;
            image.sprite = sprite;
            // Çerçeve şeridi tekrarlanır, zemin gerilir.
            image.type = sprite == GothicFrame ? Image.Type.Tiled : Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = FrameScale;
        }

        static RectTransform NewRect(string name, Transform parent, Vector2 pos, Vector2 size)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, 1);
            rect.anchoredPosition = pos;
            rect.sizeDelta = size;
            return rect;
        }
    }
}
