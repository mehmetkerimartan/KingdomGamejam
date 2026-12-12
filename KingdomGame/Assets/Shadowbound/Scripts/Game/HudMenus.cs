using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace Shadowbound
{
    /// <summary>
    /// Menüler: ana menü, duraklatma, ayarlar, nasıl oynanır ve onay pencereleri.
    /// Sayfalar üst üste yığılır; Geri en üsttekini kapatır, alttaki yeniden görünür.
    /// Menü açıkken kart seçimi gibi pencereler gizlenir, menü kapanınca geri gelir.
    /// </summary>
    public partial class HudView
    {
        static readonly Color PageShade = new Color(.03f, .02f, .06f, .93f);
        static readonly Color TitleShade = new Color(.03f, .02f, .06f, .62f);
        static readonly Color Muted = new Color(.72f, .68f, .78f);

        readonly List<GameObject> pages = new List<GameObject>();
        Transform menuRoot;
        float lastPreview;

        /// <summary>Herhangi bir menü sayfası açık mı. Açıkken oyun girdisi okunmaz.</summary>
        public bool MenuOpen => pages.Count > 0;

        /// <summary>Herhangi bir düğmeye basıldı (tıklama sesi için).</summary>
        public event Action Clicked;
        /// <summary>Efekt sesi kaydırıcısı oynatıldı; yeni seviyeyi duyurmak için örnek ses çal.</summary>
        public event Action SfxPreview;
        /// <summary>Oyun hızı ayarı değişti.</summary>
        public event Action SpeedChanged;

        void BuildMenuRoot()
        {
            menuRoot = Rect("Menüler", root, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            menuRoot.SetAsLastSibling();
        }

        // ---------- Sayfalar ----------

        public void ShowMainMenu(Action onNewGame)
        {
            CloseMenus();
            RectTransform page = PushPage("Ana menü", TitleShade);
            Label(page, "Shadowbound", 120, TextAnchor.MiddleCenter, Center, new Vector2(0, 300), new Vector2(1600, 160)).color = ViewUtil.Violet;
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
            Label(page, "Duraklatıldı", 80, TextAnchor.MiddleCenter, Center, new Vector2(0, 280), new Vector2(1200, 120));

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
            Label(page, "Ayarlar", 80, TextAnchor.MiddleCenter, Center, new Vector2(0, 400), new Vector2(1200, 120));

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
            Label(page, "Nasıl oynanır", 80, TextAnchor.MiddleCenter, Center, new Vector2(0, 400), new Vector2(1200, 120));

            HelpColumn(page, -420, "Bağ",
                "Sen bir şövalyenin gölgesisin. Şövalye kendi başına yürür ve savaşır.\n\n" +
                "Şövalyeyle aynı düz ya da çapraz çizgiye geçtiğinde aranızdaki bağ gerilir " +
                "ve arada kalan bütün düşmanları keser.\n\n" +
                "Ölen düşmanlar yerde ruh bırakır. Gölgen üzerinden geçince ruhu emer, " +
                "Gölge XP'si dolunca bir kart seçersin.\n\n" +
                "Şövalye düşerse bağ kopar ve koşu biter.");

            HelpColumn(page, 420, "Tahtayı okumak",
                "<color=#A86BFF>Mor kare</color>  gölgenin gidebileceği yer\n" +
                "<color=#D9B8FF>Parlak mor kare</color>  oraya gidersen düşman kesersin\n" +
                "<color=#FF5A50>Kırmızı kare</color>  düşman sonraki turda oraya vuracak\n" +
                "<color=#7FB2FF>Mavi nokta</color>  şövalyenin gideceği yer\n\n" +
                "<b>Kontroller</b>\n" +
                "Sol tık  gölgeyi taşı\n" +
                "Boşluk  turu geç\n" +
                "R  Geri Çağır (kartı alındıysa)\n" +
                "1, 2, 3  kart seç\n" +
                "Esc  duraklat / geri");

            MakeButton(page, "Geri  [Esc]", Center, new Vector2(0, -400), new Vector2(380, 80), () => Back());
        }

        /// <summary>Evet/vazgeç sorusu. Vazgeç ve Esc pencereyi kapatır.</summary>
        public void ShowConfirm(string question, string detail, string yes, Action onYes)
        {
            RectTransform page = PushPage("Onay", PageShade);
            Label(page, question, 60, TextAnchor.MiddleCenter, Center, new Vector2(0, 140), new Vector2(1500, 100));
            if (detail.Length > 0) Label(page, detail, 32, TextAnchor.MiddleCenter, Center, new Vector2(0, 50), new Vector2(1300, 60)).color = Muted;
            MakeButton(page, yes, Center, new Vector2(-220, -110), new Vector2(380, 84), onYes);
            MakeButton(page, "Vazgeç  [Esc]", Center, new Vector2(220, -110), new Vector2(380, 84), () => Back());
        }

        // ---------- Yığın ----------

        /// <summary>Üstteki sayfayı kapatır. En alttaki sayfa (ana menü, duraklatma) kapanmaz; o zaman false döner.</summary>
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
            if (pages.Count > 0) pages[pages.Count - 1].SetActive(false);
            if (overlay != null) overlay.SetActive(false);
            HideBanner();
            RectTransform page = Rect(label, menuRoot, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            page.gameObject.AddComponent<Image>().color = shade;
            pages.Add(page.gameObject);
            return page;
        }

        // ---------- Satırlar ----------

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
            Label(box, title, 40, TextAnchor.MiddleLeft, TopLeft, new Vector2(36, -24), new Vector2(700, 60)).color = ViewUtil.Gold;
            Text text = Label(box, body, 28, TextAnchor.UpperLeft, TopLeft, new Vector2(36, -100), new Vector2(708, 500));
            text.supportRichText = true;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.lineSpacing = 1.1f;
        }

        Slider MakeSlider(Transform parent, Vector2 pos, Vector2 size, float value, Action<float> onChange)
        {
            RectTransform rect = Anchored("Kaydırıcı", parent, Center, pos, size);

            RectTransform back = Rect("Zemin", rect, new Vector2(0, .3f), new Vector2(1, .7f), Vector2.zero, Vector2.zero);
            back.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, .6f);

            RectTransform fillArea = Rect("Dolgu alanı", rect, new Vector2(0, .3f), new Vector2(1, .7f), Vector2.zero, Vector2.zero);
            RectTransform fill = Rect("Dolgu", fillArea, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            fill.gameObject.AddComponent<Image>().color = ViewUtil.Violet;

            RectTransform handleArea = Rect("Tutamak alanı", rect, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-size.y, 0));
            RectTransform handle = Rect("Tutamak", handleArea, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(size.y, 0));
            var knob = handle.gameObject.AddComponent<Image>();
            knob.color = Ink;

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

        // ---------- Yardımcılar ----------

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
}
