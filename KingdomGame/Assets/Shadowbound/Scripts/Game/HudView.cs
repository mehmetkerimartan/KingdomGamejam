using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace Shadowbound
{
    public partial class HudView : MonoBehaviour
    {
        static readonly Color Ink = new Color(.94f, .91f, .86f);
        static readonly Vector2 TopLeft = new Vector2(0, 1);
        static readonly Vector2 Center = new Vector2(.5f, .5f);

        [SerializeField] Font font;
        Font bodyFont, titleFont;

        Transform root;
        Text roomText, xpText, hintText, cardsText, tooltipText, bannerText, recallText;
        RectTransform xpFill, tooltip;
        Button passButton, recallButton;
        CanvasGroup battleGroup, bannerGroup;
        GameObject overlay;

        public Font Font => BodyFont;

        Font BodyFont => bodyFont != null ? bodyFont : bodyFont = Resources.Load<Font>("UI/AlegreyaSans-Regular") ?? font;
        Font TitleFont => titleFont != null ? titleFont : titleFont = Resources.Load<Font>("UI/Cinzel-Bold") ?? BodyFont;
        public event Action PassClicked;
        public event Action RecallClicked;
        public event Action PauseClicked;
        public event Action<int> AbilityClicked;

        public void Build()
        {
            var canvas = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster)).GetComponent<Canvas>();
            canvas.transform.SetParent(transform, false);
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = .5f;
            root = canvas.transform;

            RectTransform battle = Rect("Savaş", root, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            battleGroup = battle.gameObject.AddComponent<CanvasGroup>();

            RectTransform status = Box("Durum", battle, TopLeft, new Vector2(40, -40), new Vector2(430, 96));
            xpText = Label(status, "", 26, TextAnchor.MiddleLeft, TopLeft, new Vector2(22, -12), new Vector2(386, 36));
            xpFill = Bar(status, new Vector2(22, -52), ViewUtil.Violet);

            cardsText = Label(battle, "", 24, TextAnchor.UpperLeft, TopLeft, new Vector2(46, -158), new Vector2(430, 420));
            cardsText.color = new Color(.82f, .74f, 1f);

            RectTransform roomBox = Box("Oda", battle, new Vector2(.5f, 1), new Vector2(0, -14), new Vector2(560, 62));
            roomText = Heading(roomBox, "", 28, TextAnchor.MiddleCenter, Center, Vector2.zero, new Vector2(560, 58));
            hintText = Label(battle, "", 28, TextAnchor.MiddleCenter, new Vector2(.5f, 0), new Vector2(0, 30), new Vector2(1060, 84));

            passButton = MakeButton(battle, "Turu geç  [Boşluk]", new Vector2(1, 0), new Vector2(-284, 40), new Vector2(330, 72), () => PassClicked?.Invoke());
            recallButton = MakeButton(battle, "Geri Çağır  [R]", new Vector2(1, 0), new Vector2(-284, 126), new Vector2(330, 72), () => RecallClicked?.Invoke());
            recallText = recallButton.GetComponentInChildren<Text>();

            MakeButton(battle, "Menü  [Esc]", new Vector2(1, 1), new Vector2(-40, -40), new Vector2(230, 64), () => PauseClicked?.Invoke());

            tooltip = Box("Bilgi", battle, new Vector2(1, 1), new Vector2(-40, -124), new Vector2(430, 190));
            tooltipText = Label(tooltip, "", 24, TextAnchor.UpperLeft, TopLeft, new Vector2(20, -16), new Vector2(390, 160));

            RectTransform banner = Box("Afiş", root, Center, Vector2.zero, new Vector2(2600, 190));
            bannerText = Heading(banner, "", 60, TextAnchor.MiddleCenter, Center, Vector2.zero, new Vector2(1600, 180));
            bannerGroup = banner.gameObject.AddComponent<CanvasGroup>();
            bannerGroup.alpha = 0;
            bannerGroup.blocksRaycasts = false;

            BuildHand(battle);
            BuildOrbs(battle);
            BuildMenuRoot();
            ShowBattle(false);
        }

        public void ShowBattle(bool visible)
        {
            battleGroup.alpha = visible ? 1 : 0;
            battleGroup.interactable = battleGroup.blocksRaycasts = visible;
        }

        public void SetRoom(string text) => roomText.text = text;
        public void SetHint(string text)
        {
            hintText.text = text;
            FitHint();
        }
        public void SetPassEnabled(bool enabled) => passButton.interactable = enabled;

        public void SetHp(int hp, int max) => hpOrb.Set(hp, max);

        public void SetXp(int xp, int needed)
        {
            xpText.text = $"Gölge XP  {xp}/{needed}";
            xpFill.anchorMax = new Vector2(Mathf.Clamp01((float)xp / needed), 1);
        }

        public void SetCards(GameConfig config, RunState run)
        {
            IEnumerable<string> lines = config.cards.Where(c => run.Has(c.id))
                .Select(c => run.Stacks(c.id) > 1 ? $"{c.title} x{run.Stacks(c.id)}" : c.title);
            cardsText.text = string.Join("\n", lines);
        }

        public void SetRecall(bool owned, bool usable, int cooldown)
        {
            recallButton.gameObject.SetActive(owned);
            recallButton.interactable = usable;
            recallText.text = cooldown > 0 ? $"Geri Çağır  ({cooldown} tur)" : "Geri Çağır  [R]";
        }

        // selected: seçili yoksa -1. manaSlots: mana barındaki yuva sayısı (açılmamışlar kilitli görünür).
        public void SetAbilities(string[] titles, string[] descriptions, int[] costs, bool[] usable, int selected, int mana, int maxMana,
            AbilityKind[] kinds = null, int manaSlots = 0) =>
            ShowHand(titles, descriptions, costs, usable, selected, mana, maxMana, kinds, manaSlots);

        public void SetTooltip(Unit unit)
        {
            tooltip.gameObject.SetActive(unit != null);
            if (unit != null) tooltipText.text = $"<b>{unit.Def.displayName}</b>   {unit.Hp}/{unit.MaxHp} can\n{unit.Def.description}";
        }

        public void HideBanner() => bannerGroup.alpha = 0;

        public IEnumerator Banner(string text, float hold)
        {
            bannerText.text = text;
            yield return ViewUtil.Tween(.2f, t => bannerGroup.alpha = t);
            yield return new WaitForSeconds(hold);
            yield return ViewUtil.Tween(.25f, t => bannerGroup.alpha = 1 - t);
        }

        public void ShowMessage(string title, string body, string button, Action onClick, string button2 = null, Action onClick2 = null)
        {
            RectTransform panel = OpenOverlay();
            Heading(panel, title, 92, TextAnchor.MiddleCenter, Center, new Vector2(0, 250), new Vector2(1500, 130));
            Label(panel, body, 34, TextAnchor.MiddleCenter, Center, new Vector2(0, 30), new Vector2(1240, 320));
            bool two = button2 != null;
            MakeButton(panel, button, Center, new Vector2(two ? -220 : 0, -230), new Vector2(400, 92), onClick);
            if (two) MakeButton(panel, button2, Center, new Vector2(220, -230), new Vector2(400, 92), onClick2);
        }

        public void ShowCards(List<CardDef> offer, Action<int> onPick)
        {
            RectTransform panel = OpenOverlay();
            Heading(panel, "Bağ güçleniyor: bir kart seç", 54, TextAnchor.MiddleCenter, Center, new Vector2(0, 330), new Vector2(1300, 80));
            for (int i = 0; i < offer.Count; i++)
            {
                int index = i;
                float x = (i - (offer.Count - 1) / 2f) * 430;
                Button card = MakeButton(panel, "", Center, new Vector2(x, -20), new Vector2(380, 500), () => onPick(index));
                Transform face = card.transform;
                Heading(face, offer[i].title, 42, TextAnchor.MiddleCenter, new Vector2(.5f, 1), new Vector2(0, -50), new Vector2(340, 110)).color = ViewUtil.Gold;
                Label(face, offer[i].description, 29, TextAnchor.UpperCenter, new Vector2(.5f, 1), new Vector2(0, -190), new Vector2(320, 230));
                Label(face, $"[{i + 1}]", 28, TextAnchor.MiddleCenter, new Vector2(.5f, 0), new Vector2(0, 24), new Vector2(100, 40));
            }
        }

        public void CloseOverlay()
        {
            if (overlay != null) Destroy(overlay);
            overlay = null;
        }

        RectTransform OpenOverlay()
        {
            CloseOverlay();
            RectTransform panel = Rect("Pencere", root, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            panel.gameObject.AddComponent<Image>().color = new Color(.03f, .02f, .06f, .84f);
            panel.gameObject.AddComponent<PageFade>().Init(panel.gameObject.AddComponent<CanvasGroup>(), null);
            overlay = panel.gameObject;
            menuRoot.SetAsLastSibling();
            overlay.SetActive(!MenuOpen);
            return panel;
        }

        static RectTransform Rect(string label, Transform parent, Vector2 min, Vector2 max, Vector2 pos, Vector2 size)
        {
            var rect = new GameObject(label, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.anchoredPosition = pos;
            rect.sizeDelta = size;
            return rect;
        }

        static RectTransform Anchored(string label, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            RectTransform rect = Rect(label, parent, anchor, anchor, Vector2.zero, size);
            rect.pivot = anchor;
            rect.anchoredPosition = pos;
            return rect;
        }

        static RectTransform Box(string label, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            RectTransform rect = Anchored(label, parent, anchor, pos, size);
            Framed(rect, Stone, Metal, Corner(size));
            return rect;
        }

        // Çerçeve kutunun kısa kenarına göre incelir ki köşe rozetleri birbirine binmesin.
        static float Corner(Vector2 size) => Mathf.Clamp(Mathf.Min(size.x, size.y) / 240, .24f, .32f);

        Text Label(Transform parent, string text, int size, TextAnchor align, Vector2 anchor, Vector2 pos, Vector2 box)
        {
            var label = Anchored("Yazı", parent, anchor, pos, box).gameObject.AddComponent<Text>();
            label.font = BodyFont;
            label.fontSize = size;
            label.alignment = align;
            label.color = Ink;
            label.text = text;
            label.raycastTarget = false;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            return label;
        }

        Text Heading(Transform parent, string text, int size, TextAnchor align, Vector2 anchor, Vector2 pos, Vector2 box)
        {
            Text heading = Label(parent, text, size, align, anchor, pos, box);
            heading.font = TitleFont;
            return heading;
        }

        static RectTransform Bar(Transform parent, Vector2 pos, Color color)
        {
            RectTransform back = Anchored("Çubuk", parent, TopLeft, pos, new Vector2(386, 22));
            back.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, .6f);
            RectTransform fill = Rect("Dolgu", back, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            fill.gameObject.AddComponent<Image>().color = color;
            return fill;
        }

        Button MakeButton(Transform parent, string text, Vector2 anchor, Vector2 pos, Vector2 size, Action onClick)
        {
            RectTransform rect = Anchored("Düğme", parent, anchor, pos, size);
            Image image = Framed(rect, Color.white, Metal, Corner(size));
            image.raycastTarget = true;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            ColorBlock colors = button.colors;
            colors.normalColor = new Color(.2f, .14f, .27f);
            colors.highlightedColor = new Color(.32f, .2f, .5f);
            colors.pressedColor = new Color(.46f, .3f, .72f);
            colors.selectedColor = colors.normalColor;
            colors.disabledColor = new Color(.1f, .09f, .12f, .75f);
            // İlk boyama anında olsun; yoksa düğme açılırken beyazdan solar.
            float fade = colors.fadeDuration;
            colors.fadeDuration = 0;
            button.colors = colors;
            colors.fadeDuration = fade;
            button.colors = colors;
            button.onClick.AddListener(() =>
            {
                Clicked?.Invoke();
                onClick();
            });
            if (text.Length > 0) Label(rect, text, 30, TextAnchor.MiddleCenter, Center, Vector2.zero, size).fontStyle = FontStyle.Bold;
            return button;
        }
    }
}
