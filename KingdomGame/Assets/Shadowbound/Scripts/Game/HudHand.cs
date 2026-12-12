using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Shadowbound
{
    // Savaş ekranının altındaki kart eli ve mana taşları. Her yetenek bir kart:
    // tıklanan ya da 1-2-3 ile seçilen kart öne çıkar, harcayacağı mana taşları parlar.
    public partial class HudView
    {
        const float CardWidth = 200, CardHeight = 280, CardGap = 18, CardSunk = -62;
        static readonly Color CardBack = new Color(.08f, .055f, .12f, .97f);
        static readonly Color CardArt = new Color(.16f, .1f, .26f);
        static readonly Color CardRim = new Color(.74f, .58f, .32f);
        static readonly Color CardRimSelected = new Color(.88f, .76f, 1f);
        static readonly Color CardRimIdle = new Color(.32f, .29f, .36f);
        static readonly Color ManaCore = new Color(.36f, .2f, .74f);
        static readonly Color ManaFull = new Color(.62f, .42f, 1f);
        static readonly Color ManaSpent = new Color(.17f, .13f, .23f);
        static readonly Color ManaPreview = new Color(1f, .78f, .3f);

        RectTransform hand, pipRow;
        Text manaText;
        readonly List<HandCard> handCards = new List<HandCard>();
        readonly List<Image> pips = new List<Image>();
        Sprite rounded;

        Sprite Rounded => rounded != null ? rounded : rounded = Sprite.Create(ViewUtil.Fill.texture,
            new Rect(0, 0, 64, 64), Vector2.one * .5f, 100, 0, SpriteMeshType.FullRect, Vector4.one * 22);

        void BuildHand(RectTransform battle)
        {
            hand = Anchored("El", battle, new Vector2(.5f, 0), Vector2.zero, new Vector2(10, 10));

            RectTransform orb = Anchored("Mana", battle, new Vector2(.5f, 0), new Vector2(-440, 28), new Vector2(160, 196));
            Shape(orb, ViewUtil.Disc, CardRim, new Vector2(.5f, 1), Vector2.zero, new Vector2(132, 132));
            Shape(orb, ViewUtil.Disc, new Color(.06f, .04f, .1f), new Vector2(.5f, 1), new Vector2(0, -6), new Vector2(120, 120));
            Shape(orb, ViewUtil.Disc, ManaCore, new Vector2(.5f, 1), new Vector2(0, -12), new Vector2(108, 108));
            manaText = Label(orb, "", 60, TextAnchor.MiddleCenter, new Vector2(.5f, 1), new Vector2(0, -12), new Vector2(108, 108));
            manaText.fontStyle = FontStyle.Bold;
            Label(orb, "MANA", 20, TextAnchor.MiddleCenter, new Vector2(.5f, 1), new Vector2(0, -134), new Vector2(160, 24)).color = CardRim;
            pipRow = Anchored("Taşlar", orb, new Vector2(.5f, 0), Vector2.zero, new Vector2(160, 30));

            // Kartlar alt ortayı aldı; ipucu yazısı sol alta geçer.
            RectTransform hint = hintText.rectTransform;
            hint.anchorMin = hint.anchorMax = hint.pivot = Vector2.zero;
            hint.anchoredPosition = new Vector2(44, 40);
            hint.sizeDelta = new Vector2(400, 220);
            hintText.fontSize = 23;
            hintText.alignment = TextAnchor.LowerLeft;
            hintText.verticalOverflow = VerticalWrapMode.Truncate;
            hintText.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(2, -2);
        }

        void ShowHand(string[] titles, string[] descriptions, int[] costs, bool[] usable, int selected,
            int mana, int maxMana, AbilityKind[] kinds)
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

            manaText.text = mana.ToString();
            while (pips.Count < maxMana) pips.Add(Pip(pips.Count));
            int spend = selected >= 0 && selected < costs.Length && usable[selected] ? costs[selected] : 0;
            for (int i = 0; i < pips.Count; i++)
            {
                pips[i].gameObject.SetActive(i < maxMana);
                pips[i].rectTransform.anchoredPosition = new Vector2((i - (maxMana - 1) / 2f) * 30, 15);
                pips[i].color = i >= mana ? ManaSpent : i >= mana - spend ? ManaPreview : ManaFull;
            }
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

                card.Rim = Panel9(rect, CardRim, 0);
                card.Rim.raycastTarget = true;
                Panel9(rect, CardBack, 5);
                Image window = Panel9(Anchored("Resim", rect, new Vector2(.5f, 1), new Vector2(0, -12), new Vector2(176, 86)), CardArt, 0);
                card.Art = Shape(window.transform, figure, Color.white, new Vector2(.5f, 0), new Vector2(0, -8), new Vector2(150, 150));
                card.Art.preserveAspect = true;
                window.gameObject.AddComponent<RectMask2D>();

                card.Title = Label(rect, "", 26, TextAnchor.MiddleCenter, new Vector2(.5f, 1), new Vector2(0, -102), new Vector2(190, 32));
                card.Title.color = ViewUtil.Gold;
                card.Title.fontStyle = FontStyle.Bold;
                card.Description = Label(rect, "", 17, TextAnchor.UpperCenter, new Vector2(.5f, 1), new Vector2(0, -136), new Vector2(178, 84));
                card.Description.horizontalOverflow = HorizontalWrapMode.Wrap;
                Label(rect, $"[{i + 1}]", 16, TextAnchor.MiddleRight, new Vector2(1, 1), new Vector2(-14, -14), new Vector2(40, 20)).color = new Color(.7f, .64f, .8f);

                Shape(rect, ViewUtil.Disc, CardRim, TopLeft, new Vector2(-14, 14), new Vector2(58, 58));
                Shape(rect, ViewUtil.Disc, ManaCore, TopLeft, new Vector2(-9, 9), new Vector2(48, 48));
                card.Cost = Label(rect, "", 30, TextAnchor.MiddleCenter, TopLeft, new Vector2(-9, 9), new Vector2(48, 48));
                card.Cost.fontStyle = FontStyle.Bold;
                handCards.Add(card);
            }
        }

        Image Pip(int index)
        {
            Image pip = Shape(pipRow, ViewUtil.Fill, ManaFull, new Vector2(.5f, 0), Vector2.zero, new Vector2(20, 20));
            pip.rectTransform.pivot = Center;
            pip.rectTransform.localRotation = Quaternion.Euler(0, 0, 45);
            return pip;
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

        public void OnPointerEnter(PointerEventData e) => hover = true;
        public void OnPointerExit(PointerEventData e) => hover = false;
        public void OnPointerClick(PointerEventData e)
        {
            if (Usable) Clicked?.Invoke(Index);
        }

        void Update()
        {
            var rect = (RectTransform)transform;
            bool lifted = hover && Usable;
            float y = Rest + (Selected ? 48 : lifted ? 30 : Usable ? 0 : -36);
            float scale = Selected ? 1.08f : lifted ? 1.04f : 1f;
            float k = 1 - Mathf.Exp(-14 * Time.unscaledDeltaTime);
            rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, Mathf.Lerp(rect.anchoredPosition.y, y, k));
            rect.localScale = Vector3.one * Mathf.Lerp(rect.localScale.x, scale, k);
            Group.alpha = Mathf.Lerp(Group.alpha, Usable || Selected ? 1 : .55f, k);
            if (Selected) transform.SetAsLastSibling();
        }
    }
}
