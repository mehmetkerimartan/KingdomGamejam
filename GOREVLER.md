# Görev dağılımı

Geliştirme Pazar 17:30'da bitiyor, teslim 18:30'da kapanıyor. Başlamadan önce ve her push'tan önce `git pull --rebase`. Herkes kendi dosyalarında çalışır; başkasının dosyasında değişiklik gerekiyorsa sahibine yazar.

## Yeni oynanış

**Gölge artık ayrı bir karakter değil, şövalyenin içinden çıkan gölgesi** (LoL'deki Vex gibi). Tur başında şövalyenin ayağının dibinde durur, oyuncu onu dışarı uzatır, tur oynanıp bitince şövalyenin o anki yerine geri döner. Gölge her tur şövalyeden başlar.

**Her tur solda 3 seçenek çıkar.** Oyuncu birini seçer, gidebileceği kareler yanar, kareye tıklar, mana düşer. Mana yettikçe aynı turda birden fazla seçenek kullanılabilir.

| Tuş | Seçenek | Mana |
|---|---|---|
| 1 | Gölgeyi 2 kareye kadar uzat | 1 |
| 2 | Şövalyeyi gölgeye doğru çek | 1 |
| 3 | Gölgeyi 4 kareye kadar uzat | 2 |

Tur başına 2 mana, her tur yenilenir. Bağ kesiği aynı kalıyor: gölge ile şövalye aynı çizgideyse aradaki düşmanlar kesilir. Üçüncü seçenek ve sayılar başlangıç önerisi, oynayarak değişecek.

## Berke: kurallar, ses, müzik

Dosyalar: `Scripts/Core/`, `Tests/`, `Config/GameConfig.asset`, `GameDirector.cs`, `Fx.cs`, `Sfx.cs`, `Music.cs`, `Resources/Sounds/`, `Resources/Music/`

1. **Yeni tur kuralı.** Mana, üç seçenek ve gölgenin tur sonunda şövalyeye dönmesi. Duygu ve Mehmet buna bağlı, ilk bu bitsin. Sayılar `GameConfig.asset` içinde dursun.
2. **Kartları yeni kurala uydur.** Geri Çağır kartı artık 2. seçenek oldu, yerine başka bir kart koy. Uzun Bağ ve At Hamlesi yeni hareketle çalışsın.
3. **Sesler.** `Resources/Sounds/` altındaki 10 klasörde hâlâ geçici sesler var: `move, cut, hit, hurt, die, soul, step, card, win, lose`. Hepsini gerçek kayıtlarla değiştir. Düğme sesi için `click` klasörünü aç.
4. **Müzik.** `Resources/Music/` içine `dungeon.ogg`, `gothic.ogg`, `boss.ogg` ve menü müziği.
5. **Tıklama.** Karakterin veya kolonun üstüne tıklayınca doğru kare seçilsin.
6. Büyücünün saldırısına efekt.
7. Denge botunu yeni kurala uydur, zorluğu yeniden ayarla, testleri güncelle.
8. README'ye ses ve müziklerin kaynağını, yapay zekâ tablosuna efektleri yaz.

**Duygu'dan not:**
- `SetAbilities` ve `AbilityClicked` `HudView.cs`'te hazır (içi şimdilik boş), `GameDirector`'dan bağlayabilirsin. Seçili seçenek yoksa `selected = -1`.
- Jüri repoyu inceleyecek: kendi dosyalarındaki gereksiz `///` açıklamaları ve `// ----------` bölüm çizgilerini silebilir misin? Kodun neden öyle yazıldığını anlatan kısa notlar kalabilir. Ben kendi dosyalarımda yaptım.

## Duygu: arayüz

Dosyalar: `HudView.cs`, `HudMenus.cs`, `GameSettings.cs`, `Prefabs/Hud.prefab`, `Art/UI/`

1. **Sol panel.** Üç seçenek alt alta: ikon, ad, mana bedeli, tuşu. Seçili olan belli olsun, manası yetmeyen sönük dursun. Üzerine gelince kısa açıklama çıksın.
2. **Mana göstergesi** panelin üstünde.
3. ~~Berke'nin çağıracağı metot ve olay, önce boş haliyle pushla: `SetAbilities(string[] titles, string[] descriptions, int[] costs, bool[] usable, int selected, int mana, int maxMana)` ve `AbilityClicked(int index)`.~~ **Yapıldı.**
4. **Arayüzün görünüşü.** Düz renk kutular gidecek: hazır bir fantastik arayüz paketi ve Türkçe harfleri tam bir font. Menü, duraklatma, ayarlar, nasıl oynanır, kart seçimi ve bitiş ekranlarının hepsi aynı stilde olsun.
5. Düğmeye basınca açılan sayfalar birden belirmesin, kısa bir geçişle gelsin.
6. Nasıl oynanır sayfasını ve ilk odadaki ipuçlarını yeni kurala göre yaz.
7. **Mehmet'ten: arayüzün hepsini temaya uydur.** Oyun karanlık bir zindan ve gotik katedralde geçiyor; oyuncu şövalyenin siyah gölgesi, düşmanlar soluk kırmızı gölgeli. Arayüz de bu havada olsun: koyu taş ya da eski metal çerçeveler, mor gölge vurguları, okunaklı fantastik bir başlık fontu. Üst bilgi kutuları (can, XP, oda adı), Menü ve Turu geç düğmeleri, ipucu yazısı, düşman bilgi kutusu, kart seçimi ve bütün menüler aynı stilde olsun. Ekranın ortasını, yani tahtayı kapatmasın. Kamera artık daha yakın; ekran görüntüsü almak için oyunu açman yeterli.

**Duygu'nun yaptıkları:**
- Ana menü, duraklatma (Esc), ayarlar, nasıl oynanır ve onay pencereleri main'de.
- Boş `SetAbilities` ve `AbilityClicked` main'de (3. madde).
- Kendi dosyalarımdaki gereksiz yorumları sildim.

## Mehmet: odalar, karakterler, teslim

Dosyalar: `BoardView.cs`, `RoomView.cs`, `UnitView.cs`, `ShadowView.cs`, `ViewUtil.cs`, `Scripts/Editor/`, `Scenes/`, `Prefabs/Rooms/`, `Prefabs/Board.prefab`, `Art/`

1. **Tıklanacak yer belli olsun.** Kare işaretleri dekorun içinde kayboluyor. Gidilebilen kareler, kesik atılacak kareler ve tehlikeli kareler ilk bakışta ayrılsın, farenin üstündeki kare parlasın, zemin biraz sakinleşsin.
2. **Önde kalan kolonlar.** Kareleri ve karakterleri kapatan kolonları kırık, alçak parçalarla değiştir veya kaldır.
3. **Havada duran odalar.** Odalar boşlukta uçuyor gibi. Altlarını ve çevrelerini doldur: dungeon'da kaya ve mağara zemini, gotikte katedralin kalanı ve avlu.
4. **Şövalye.** Yeni çizimi oyuna koy. Kılıç ayrı parça: beklerken hafif salınsın, vururken savrulsun.
5. **Gölgenin görünüşü.** Şövalyenin ayağından uzayan, yerde akan bir gölge. Tur bitince geri çekilsin.
6. Karakterlerde hafif nefes alma hareketi.
7. Pazar 15:00'ten sonra build, itch.io sayfası, form ve jüriye repo erişimi.

**Duygu'dan not:** Jüri repoyu inceleyecek: kendi dosyalarındaki gereksiz `///` açıklamaları ve `// ----------` bölüm çizgilerini silebilir misin? Kodun neden öyle yazıldığını anlatan kısa notlar kalabilir. Ben kendi dosyalarımda yaptım. `HudView.cs`'teki düğme boyama notunu senin yazdığın için bıraktım, gerekmiyorsa silebilirsin.

## Karakter çizimleri

1024x1024, saydam PNG, `Resources/Characters/` içine `<ad>_idle.png`.

| Duygu | Mehmet | Berke |
|---|---|---|
| `cleric`, `wizard` | `goblin`, `ogre`, `centaur` | `skeleton`, `spearman`, `vizier` |

`knight` çizildi.

## Takvim

| Ne zaman | Ne bitmiş olacak |
|---|---|
| Cumartesi 14:00 | Duygu: boş `SetAbilities`. Mehmet: şövalye ve kılıç |
| Cumartesi 17:00 | Berke: yeni tur kuralı |
| Cumartesi 22:00 | Sol panel, gerçek sesler, kare işaretleri, kolonlar |
| Pazar 12:00 | Müzik, arayüz stili, oda çevreleri, çizimler |
| Pazar 15:00 | Yeni özellik yok; hata düzeltme, denge, build |
