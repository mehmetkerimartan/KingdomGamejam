using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace Shadowbound
{
    public partial class HudView
    {
        static readonly Color PageShade = new Color(.03f, .02f, .06f, .93f);
        static readonly Color TitleShade = new Color(.03f, .02f, .06f, .62f);
        static readonly Color Muted = new Color(.72f, .68f, .78f);

        readonly List<GameObject> pages = new List<GameObject>();
        Transform menuRoot;
        float lastPreview;

        public bool MenuOpen => pages.Count > 0;

        public event Action Clicked;
        public event Action SfxPreview;
        public event Action SpeedChanged;

        void BuildMenuRoot()
        {
            menuRoot = Rect("Menüler", root, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            menuRoot.SetAsLastSibling();
        }

        public void ShowMainMenu(Action onNewGame)
        {
            CloseMenus();
            RectTransform page = PushPage("Ana menü", TitleShade);
            PageTitle(page, "Shadowbound", 120, 300).color = ViewUtil.Violet;
            Label(page, "Bir şövalye. Bir gölge. Aralarında tek bir bağ.", 34, TextAnchor.MiddleCenter, Center, new Vector2(0, 195), new Vector2(1400, 60)).color = Muted;

            var items = new List<(string, Action)>
            {
                ("Yeni oyun", () => { CloseMenus(); onNewGame(); }),
                ("Nasıl oynanır", ShowHelp),
                ("Ayarlar", ShowSettings),
            };
            if (CanQuit) items.Add(("Çıkış", () => ShowConfirm("Oyundan çıkılsın mı?", "", "Çık", Quit)));
            ButtonColumn(page, items, 40);

            Label(page, "Kingdom Jam 2026", 24, TextAnchor.MiddleCenter, new Vector2(.5f, 0), new Vector2(0, 36), new Vector2(600, 40)).color = Muted;
        }

        public void ShowPause(Action onResume, Action onMainMenu)
        {
            CloseMenus();
            RectTransform page = PushPage("Duraklatıldı", PageShade);
            PageTitle(page, "Duraklatıldı", 80, 280);

            var items = new List<(string, Action)>
            {
                ("Devam et  [Esc]", onResume),
                ("Nasıl oynanır", ShowHelp),
                ("Ayarlar", ShowSettings),
                ("Ana menü", () => ShowConfirm("Ana menüye dönülsün mü?", "Bu koşudaki ilerleme kaybolur.", "Ana menüye dön", onMainMenu)),
            };
            if (CanQuit) items.Add(("Çıkış", () => ShowConfirm("Oyundan çıkılsın mı?", "Bu koşudaki ilerleme kaybolur.", "Çık", Quit)));
            ButtonColumn(page, items, 120);
        }

        public void ShowSettings()
        {
            RectTransform page = PushPage("Ayarlar", PageShade);
            PageTitle(page, "Ayarlar", 80, 400);

            float y = 250;
            const float Step = 92;

            SliderRow(page, "Müzik", y, GameSettings.MusicVolume, v => GameSettings.MusicVolume = v);
            y -= Step;
            SliderRow(page, "Efektler", y, GameSettings.SfxVolume, v =>
            {
                GameSettings.SfxVolume = v;
                if (Time.unscaledTime - lastPreview < .12f) return;
                lastPreview = Time.unscaledTime;
                SfxPreview?.Invoke();
            });
            y -= Step;

            int speed = Array.IndexOf(GameSettings.Speeds, GameSettings.GameSpeed);
            StepperRow(page, "Oyun hızı", y, () => SpeedLabel(GameSettings.GameSpeed), dir =>
            {
                speed = Mathf.Clamp(speed + dir, 0, GameSettings.Speeds.Length - 1);
                GameSettings.GameSpeed = GameSettings.Speeds[speed];
                SpeedChanged?.Invoke();
            });
            y -= Step;

            ToggleRow(page, "Ekran sarsıntısı", y, () => GameSettings.ScreenShake, () => GameSettings.ScreenShake = !GameSettings.ScreenShake);
            y -= Step;

            bool fullScreen = Screen.fullScreen;
            ToggleRow(page, "Tam ekran", y, () => fullScreen, () => Screen.fullScreen = fullScreen = !fullScreen);
            y -= Step;

#if UNITY_STANDALONE && !UNITY_EDITOR
            Resolution[] sizes = Screen.resolutions
                .GroupBy(r => (r.width, r.height)).Select(g => g.Last())
                .OrderBy(r => r.width).ThenBy(r => r.height).ToArray();
            if (sizes.Length > 1)
            {
                int size = Array.FindIndex(sizes, r => r.width == Screen.width && r.height == Screen.height);
                string shown = $"{Screen.width} × {Screen.height}";
                StepperRow(page, "Çözünürlük", y, () => shown, dir =>
                {
                    size = size < 0 ? (dir > 0 ? 0 : sizes.Length - 1) : Mathf.Clamp(size + dir, 0, sizes.Length - 1);
                    Resolution r = sizes[size];
                    Screen.SetResolution(r.width, r.height, Screen.fullScreenMode);
                    shown = $"{r.width} × {r.height}";
                });
                y -= Step;
            }
#endif

            MakeButton(page, "Varsayılanlar", Center, new Vector2(-220, -400), new Vector2(380, 80), () =>
            {
                GameSettings.ResetDefaults();
                SpeedChanged?.Invoke();
                Back();
                ShowSettings();
            });
            MakeButton(page, "Geri  [Esc]", Center, new Vector2(220, -400), new Vector2(380, 80), () => Back());
        }

        public void ShowHelp()
        {
            RectTransform page = PushPage("Nasıl oynanır", PageShade);
            PageTitle(page, "Nasıl oynanır", 80, 400);

            HelpColumn(page, -420, "Bağ",
                "Sen bir şövalyenin gölgesisin. Her tur gölgen şövalyenin ayağından başlar ve 2 gölge enerjisi dolar.\n\n" +
                "Alttan bir kart seç, mor kareye tıkla: gölge oraya uzanır. Aranızdaki bağ, hangi açıda " +
                "olursa olsun değdiği her düşmanı keser. Gölgenin durduğu kare de sayılır, bağ alçak engellerin üstünden geçer.\n\n" +
                "Gölge enerjin yettikçe kart oynamaya devam et; her uzatmada ve adımda bağdaki düşmanlar yeniden kesilir. " +
                "Tur bitince gölge şövalyeye döner, dönerken kesmez.\n\n" +
                "Gölgen ruhların üstünden geçince onları emer; Gölge XP dolunca yeni bir kart seçersin. " +
                "Şövalye düşerse koşu biter.");

            HelpColumn(page, 420, "Kartlar ve tahta",
                "1  <b>Uzat</b>, 1 enerji: gölgeyi 2 kareye kadar uzat\n" +
                "2  <b>Uzun uzat</b>, 2 enerji: 4 kareye kadar uzat\n" +
                "3  <b>Adım</b>, 0 enerji: şövalyeyi bir kare yürüt, turda bir kez\n\n" +
                "<color=#B48CFF>Mor kare</color>  gölgenin gidebileceği yer\n" +
                "<color=#EED9FF>Parlak kare</color>  oraya gidersen düşman kesersin\n" +
                "<color=#FF4A46>Kırmızı çizgili kare</color>  düşman sonraki turda vuracak\n" +
                "<color=#FFD166>Altın çizgili kare</color>  oraya yeni düşman çağrılacak\n" +
                "<color=#FFE6B3>Açık sarı çizgi</color>  şövalye yanındaki düşmana vuracak\n\n" +
                "<b>Boşluk</b>  şövalyenin adımına geç, bir daha basınca turu bitir\n" +
                "<b>Q, E</b>  kamerayı döndür     <b>Esc</b>  duraklat / geri");

            MakeButton(page, "Geri  [Esc]", Center, new Vector2(0, -400), new Vector2(380, 80), () => Back());
        }

        public void ShowConfirm(string question, string detail, string yes, Action onYes)
        {
            RectTransform page = PushPage("Onay", PageShade);
            PageTitle(page, question, 60, 140);
            if (detail.Length > 0) Label(page, detail, 32, TextAnchor.MiddleCenter, Center, new Vector2(0, 50), new Vector2(1300, 60)).color = Muted;
            MakeButton(page, yes, Center, new Vector2(-220, -110), new Vector2(380, 84), onYes);
            MakeButton(page, "Vazgeç  [Esc]", Center, new Vector2(220, -110), new Vector2(380, 84), () => Back());
        }

        public bool Back()
        {
            if (pages.Count < 2) return false;
            GameSettings.Save();
            Destroy(pages[pages.Count - 1]);
            pages.RemoveAt(pages.Count - 1);
            pages[pages.Count - 1].SetActive(true);
            return true;
        }

        public void CloseMenus()
        {
            if (pages.Count > 0) GameSettings.Save();
            foreach (GameObject page in pages) Destroy(page);
            pages.Clear();
            if (overlay != null) overlay.SetActive(true);
        }

        RectTransform PushPage(string label, Color shade)
        {
            bool covered = pages.Count > 0;
            if (covered) pages[pages.Count - 1].SetActive(false);
            if (overlay != null) overlay.SetActive(false);
            HideBanner();
            RectTransform page = Rect(label, menuRoot, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var back = page.gameObject.AddComponent<Image>();
            back.color = shade;
            RectTransform content = Rect("İçerik", page, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            // Sayfadan sayfaya geçerken karartma zaten ekranda; yalnızca ilk açılışta o da solarak gelir.
            page.gameObject.AddComponent<PageFade>().Init(content.gameObject.AddComponent<CanvasGroup>(), covered ? null : back);
            pages.Add(page.gameObject);
            return content;
        }

        void ButtonColumn(Transform page, List<(string text, Action onClick)> items, float top)
        {
            for (int i = 0; i < items.Count; i++)
                MakeButton(page, items[i].text, Center, new Vector2(0, top - i * 100), new Vector2(460, 84), items[i].onClick);
        }

        void RowLabel(Transform page, string text, float y) =>
            Label(page, text, 34, TextAnchor.MiddleRight, Center, new Vector2(-370, y), new Vector2(520, 70));

        void SliderRow(Transform page, string text, float y, float value, Action<float> onChange)
        {
            RowLabel(page, text, y);
            Text percent = Label(page, Percent(value), 30, TextAnchor.MiddleLeft, Center, new Vector2(500, y), new Vector2(140, 70));
            MakeSlider(page, new Vector2(170, y), new Vector2(480, 34), value, v =>
            {
                percent.text = Percent(v);
                onChange(v);
            });
        }

        void StepperRow(Transform page, string text, float y, Func<string> value, Action<int> onStep)
        {
            RowLabel(page, text, y);
            Text shown = Label(page, value(), 32, TextAnchor.MiddleCenter, Center, new Vector2(170, y), new Vector2(330, 70));
            MakeButton(page, "‹", Center, new Vector2(-25, y), new Vector2(70, 70), () => { onStep(-1); shown.text = value(); });
            MakeButton(page, "›", Center, new Vector2(365, y), new Vector2(70, 70), () => { onStep(1); shown.text = value(); });
        }

        void ToggleRow(Transform page, string text, float y, Func<bool> value, Action toggle)
        {
            RowLabel(page, text, y);
            Text shown = null;
            Button button = MakeButton(page, OnOff(value()), Center, new Vector2(170, y), new Vector2(470, 70), () =>
            {
                toggle();
                shown.text = OnOff(value());
            });
            shown = button.GetComponentInChildren<Text>();
        }

        void HelpColumn(Transform page, float x, string title, string body)
        {
            RectTransform box = Box(title, page, Center, new Vector2(x, 20), new Vector2(780, 620));
            Heading(box, title, 40, TextAnchor.MiddleLeft, TopLeft, new Vector2(36, -24), new Vector2(700, 60)).color = ViewUtil.Gold;
            Text text = Label(box, body, 26, TextAnchor.UpperLeft, TopLeft, new Vector2(36, -96), new Vector2(708, 500));
            text.supportRichText = true;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.lineSpacing = 1.1f;
        }

        Slider MakeSlider(Transform parent, Vector2 pos, Vector2 size, float value, Action<float> onChange)
        {
            RectTransform rect = Anchored("Kaydırıcı", parent, Center, pos, size);

            RectTransform back = Rect("Zemin", rect, new Vector2(0, .3f), new Vector2(1, .7f), Vector2.zero, Vector2.zero);
            Framed(back, new Color(.08f, .06f, .11f), MetalDim, .12f);

            RectTransform fillArea = Rect("Dolgu alanı", rect, new Vector2(0, .3f), new Vector2(1, .7f), Vector2.zero, Vector2.zero);
            RectTransform fill = Rect("Dolgu", fillArea, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            fill.gameObject.AddComponent<Image>().color = ViewUtil.Violet;

            RectTransform handleArea = Rect("Tutamak alanı", rect, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-size.y, 0));
            RectTransform handle = Rect("Tutamak", handleArea, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(size.y, 0));
            var knob = handle.gameObject.AddComponent<Image>();
            knob.sprite = ViewUtil.Disc;
            knob.color = Metal;

            var slider = rect.gameObject.AddComponent<Slider>();
            slider.fillRect = fill;
            slider.handleRect = handle;
            slider.targetGraphic = knob;
            slider.direction = Slider.Direction.LeftToRight;
            slider.navigation = new Navigation { mode = Navigation.Mode.None };
            slider.minValue = 0;
            slider.maxValue = 1;
            slider.SetValueWithoutNotify(value);
            slider.onValueChanged.AddListener(v => onChange(v));
            return slider;
        }

        static string Percent(float v) => $"%{Mathf.RoundToInt(v * 100)}";
        static string OnOff(bool on) => on ? "Açık" : "Kapalı";
        static string SpeedLabel(float speed) => speed.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture).Replace('.', ',') + "x";

        static bool CanQuit => Application.platform != RuntimePlatform.WebGLPlayer;

        static void Quit()
        {
            GameSettings.Save();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }

    // Sayfa her açıldığında (geri dönünce de) solarak ve hafifçe küçülerek yerine oturur.
    public class PageFade : MonoBehaviour
    {
        const float Duration = .2f;
        CanvasGroup group;
        Image shade;
        float shadeAlpha, time = Duration;

        public void Init(CanvasGroup content, Image back)
        {
            group = content;
            shade = back;
            if (shade != null) shadeAlpha = shade.color.a;
            OnEnable();
        }

        void OnEnable()
        {
            time = 0;
            Apply(0);
        }

        void Update()
        {
            if (time >= Duration) return;
            time += Time.unscaledDeltaTime;
            Apply(Mathf.Clamp01(time / Duration));
            if (time >= Duration) shade = null;
        }

        void Apply(float t)
        {
            if (group == null) return;
            float k = 1 - (1 - t) * (1 - t) * (1 - t);
            group.alpha = k;
            group.transform.localScale = Vector3.one * (1.03f - .03f * k);
            if (shade != null)
            {
                Color c = shade.color;
                c.a = shadeAlpha * k;
                shade.color = c;
            }
        }
    }
}
