using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Shadowbound
{
    // Savaş ekranının altındaki kart eli. Tıklanan ya da 1-2-3 ile seçilen kart öne çıkar,
    // harcayacağı mana sağ alttaki mana barında yanıp söner.
    public partial class HudView
    {
        // Kartlar dinlenirken ekranın altına gömülür, yalnızca resim, ad ve bedel görünür; tahtayı kapatmaz.
        const float CardWidth = 200, CardHeight = 280, CardGap = 18, CardSunk = -150;
        static readonly Color CardBack = new Color(.17f, .12f, .24f, .97f);
        static readonly Color CardArt = new Color(.16f, .1f, .26f);
        static readonly Color CardRim = new Color(.7f, .67f, .74f);
        static readonly Color CardRimSelected = new Color(.88f, .76f, 1f);
        static readonly Color CardRimIdle = new Color(.32f, .29f, .36f);
        static readonly Color ManaCore = new Color(.34f, .1f, .56f);

        RectTransform hand;
        readonly List<HandCard> handCards = new List<HandCard>();
        Sprite rounded;

        Sprite Rounded => rounded != null ? rounded : rounded = Sprite.Create(ViewUtil.Fill.texture,
            new Rect(0, 0, 64, 64), Vector2.one * .5f, 100, 0, SpriteMeshType.FullRect, Vector4.one * 22);

        void BuildHand(RectTransform battle)
        {
            hand = Anchored("El", battle, new Vector2(.5f, 0), Vector2.zero, new Vector2(10, 10));

            // Kartlar alt ortayı, can küresi sol alt köşeyi aldı; kısa bildirimler ikisinin arasında ince bir kutuda durur.
            hintBox = Box("İpucu", battle, Vector2.zero, new Vector2((OrbSize + 4) / RingInner + 26, 24), new Vector2(HintWidth, 120));
            RectTransform hint = hintText.rectTransform;
            hint.SetParent(hintBox, false);
            hint.anchorMin = hint.anchorMax = hint.pivot = new Vector2(0, 1);
            hint.anchoredPosition = new Vector2(HintPad, -HintPad + 2);
            hint.sizeDelta = new Vector2(HintWidth - 2 * HintPad, 300);
            hintText.fontSize = 22;
            hintText.alignment = TextAnchor.UpperLeft;
            hintText.verticalOverflow = VerticalWrapMode.Overflow;
            hintText.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(2, -2);
            FitHint();
        }

        const float HintPad = 18, HintWidth = 300;
        RectTransform hintBox;

        // Kutu yazının boyu kadar uzar; yazı yoksa gizlenir.
        void FitHint()
        {
            if (hintBox == null) return;
            hintBox.gameObject.SetActive(!string.IsNullOrEmpty(hintText.text));
            hintBox.sizeDelta = new Vector2(hintBox.sizeDelta.x, hintText.preferredHeight + 2 * HintPad);
        }

        void ShowHand(string[] titles, string[] descriptions, int[] costs, bool[] usable, int selected,
            int mana, int maxMana, AbilityKind[] kinds, int manaSlots)
        {
            if (handCards.Count != titles.Length) BuildCards(titles.Length);
            for (int i = 0; i < handCards.Count; i++)
            {
                HandCard card = handCards[i];
                card.Title.text = titles[i];
                card.Description.text = descriptions[i];
                card.Cost.text = costs[i].ToString();
                card.Usable = usable[i];
                card.Selected = i == selected;
                card.Rim.color = card.Selected ? CardRimSelected : usable[i] ? CardRim : CardRimIdle;
                bool step = kinds != null && kinds[i] == AbilityKind.Step;
                card.Art.color = step ? Color.white : new Color(.05f, .02f, .1f, .95f);
                card.Art.rectTransform.localScale = new Vector3(step ? 1 : costs[i] > 1 ? 1.35f : 1.1f, 1, 1);
            }

            int spend = selected >= 0 && selected < costs.Length && usable[selected] ? costs[selected] : 0;
            manaBar.Set(mana, maxMana, spend, manaSlots);
        }

        void BuildCards(int count)
        {
            foreach (HandCard old in handCards) Destroy(old.gameObject);
            handCards.Clear();
            Sprite figure = ViewUtil.Pose(UnitKind.Knight, "idle");
            for (int i = 0; i < count; i++)
            {
                float x = (i - (count - 1) / 2f) * (CardWidth + CardGap);
                RectTransform rect = Anchored("Kart", hand, new Vector2(.5f, 0), new Vector2(x, CardSunk), new Vector2(CardWidth, CardHeight));
                HandCard card = rect.gameObject.AddComponent<HandCard>();
                card.Index = i;
                card.Rest = CardSunk;
                card.Clicked = index => AbilityClicked?.Invoke(index);
                card.Group = rect.gameObject.AddComponent<CanvasGroup>();

                Image back = Framed(rect, CardBack, CardRim, .3f);
                back.raycastTarget = true;
                card.Rim = rect.childCount > 0 ? rect.GetChild(0).GetComponent<Image>() : back;
                Image window = Panel9(Anchored("Resim", rect, new Vector2(.5f, 1), new Vector2(0, -26), new Vector2(164, 78)), CardArt, 0);
                card.Art = Shape(window.transform, figure, Color.white, new Vector2(.5f, 0), new Vector2(0, -8), new Vector2(140, 140));
                card.Art.preserveAspect = true;
                window.gameObject.AddComponent<RectMask2D>();
                card.Rim.transform.SetAsLastSibling();

                card.Title = Heading(rect, "", 24, TextAnchor.MiddleCenter, new Vector2(.5f, 1), new Vector2(0, -108), new Vector2(180, 32));
                card.Title.color = ViewUtil.Gold;
                card.Description = Label(rect, "", 17, TextAnchor.UpperCenter, new Vector2(.5f, 1), new Vector2(0, -142), new Vector2(170, 84));
                card.Description.horizontalOverflow = HorizontalWrapMode.Wrap;
                Label(rect, $"[{i + 1}]", 16, TextAnchor.MiddleRight, new Vector2(1, 1), new Vector2(-24, -22), new Vector2(40, 20)).color = new Color(.7f, .64f, .8f);

                Shape(rect, ViewUtil.Disc, CardRim, TopLeft, new Vector2(-14, 14), new Vector2(58, 58));
                Shape(rect, ViewUtil.Disc, ManaCore, TopLeft, new Vector2(-9, 9), new Vector2(48, 48));
                card.Cost = Label(rect, "", 30, TextAnchor.MiddleCenter, TopLeft, new Vector2(-9, 9), new Vector2(48, 48));
                card.Cost.fontStyle = FontStyle.Bold;
                handCards.Add(card);
            }
        }

        Image Panel9(RectTransform parent, Color color, float inset)
        {
            RectTransform rect = Rect("Çerçeve", parent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.one * -2 * inset);
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = Rounded;
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = .6f;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        static Image Shape(Transform parent, Sprite sprite, Color color, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            var image = Anchored("Şekil", parent, anchor, pos, size).gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }
    }

    public class HandCard : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
    {
        public int Index;
        public float Rest;
        public bool Usable, Selected;
        public Action<int> Clicked;
        public Image Rim, Art;
        public Text Title, Description, Cost;
        public CanvasGroup Group;
        bool hover;

        // Üstüne gelinen kart seçili karttan da önde durur.
        static int hovering;
        static bool AnyHover => hovering > 0;

        public void OnPointerEnter(PointerEventData e)
        {
            if (!hover) hovering++;
            hover = true;
        }

        public void OnPointerExit(PointerEventData e)
        {
            if (hover) hovering--;
            hover = false;
        }

        void OnDisable()
        {
            if (hover) hovering--;
            hover = false;
        }
        public void OnPointerClick(PointerEventData e)
        {
            if (Usable) Clicked?.Invoke(Index);
        }

        void Update()
        {
            var rect = (RectTransform)transform;
            // Fare üstüne gelince kart bütünüyle yukarı çıkar ve okunur; seçili kart biraz yukarıda bekler.
            bool lifted = hover;
            float y = Rest + (lifted ? 168 : Selected ? 46 : Usable ? 0 : -26);
            float scale = lifted ? 1.08f : Selected ? 1.04f : 1f;
            float k = 1 - Mathf.Exp(-14 * Time.unscaledDeltaTime);
            rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, Mathf.Lerp(rect.anchoredPosition.y, y, k));
            rect.localScale = Vector3.one * Mathf.Lerp(rect.localScale.x, scale, k);
            Group.alpha = Mathf.Lerp(Group.alpha, Usable || Selected ? 1 : .55f, k);
            if (lifted || Selected && !AnyHover) transform.SetAsLastSibling();
        }
    }
}
