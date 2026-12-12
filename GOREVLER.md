# Görev dağılımı

Geliştirme Pazar 17:30'da bitiyor, teslim 18:30'da kapanıyor. Başlamadan önce ve her push'tan önce `git pull --rebase`. Herkes kendi dosyalarında çalışır; başkasının dosyasında değişiklik gerekiyorsa sahibine yazar.

## Oyun şu an böyle

**Gölge ayrı bir karakter değil, şövalyenin içinden çıkan gölgesi** (LoL'deki Vex gibi). Tur başında şövalyenin ayağının dibinde durur, oyuncu onu dışarı uzatır, tur bitince şövalyenin o anki yerine geri döner.

**Seçenekler ekranın altında kart olarak durur** (`HudHand.cs`). Oyuncu kartı seçer, gidebileceği kareler yanar, kareye tıklar, mana düşer. Mana yettikçe aynı turda birden fazla kart oynanır. Çek kaldırıldı.

| Tuş | Kart | Mana |
|---|---|---|
| 1 | Uzat: gölgeyi 2 kareye kadar uzat | 1 |
| 2 | Uzun uzat: gölgeyi 4 kareye kadar uzat | 2 |
| 3 | Adım: şövalyeyi bir kare yürüt, turda bir kez | 0 |

Tur başına 2 mana. Bağ, şövalye ile gölge arasında hangi açıda olursa olsun değdiği bütün düşmanları keser; gölgenin durduğu kare de sayılır ve bağ alçak engellerin üstünden geçer. Gölgeyi uzatınca ya da şövalyeyi yürütünce bağın üstündeki her düşman yeniden kesilir. Tur sonundaki dönüş kesmez. Karakterler tıklamayı tutmaz, tıklama arkadaki kareye gider.

## Cumartesi yeni işler (Mehmet'ten)

Hepsi Pazar 12:00'ye kadar. Yeni hazır asset kullanırsan lisansına bak, adını, sahibini, adresini ve lisansını README'deki hazır içerik tablosuna yaz. Ücretli paketlerin dosyaları repodan dışarı çıkmaz.

**Berke**
1. **Düşmanlar daha güçlü olsun.** Bütün düşmanların canını ve hasarını artır (`GameConfig.asset` içindeki `units`). Bağ artık engellerin üstünden geçiyor ve her hamlede yeniden kesiyor; oyun bu yüzden kolaylaştı. Denge botuyla odaları yeniden ayarla, testleri güncelle.
2. **Vuruşlar tatmin etsin.** Kesik ve hasar anı şimdikinden zengin olsun: vurulanın beyaz parlayıp geri tepmesi, kısa duraksama (hit stop), sarsıntı, büyük hasar sayıları (öldüren vuruş başka renkte), ölümde parçacık ve ruh efekti, kesik sesine ikinci bir katman. Birden çok düşman kesilince her vuruş ayrı hissedilsin.
3. **Hasar efektini hazır bir efekt paketiyle değiştir.** Şimdiki kesik ve hasar efekti fena değil ama kodla çizilmiş; hazır bir VFX paketinin kesik, kıvılcım ve kan/duman efektlerini koy, gerekiyorsa şimdikini onların üstüne ekle (`Fx.cs`).

**Duygu**
1. ~~**Can ve mana Diablo'daki gibi küre olsun.** Sol altta kırmızı can küresi, sağ altta mor mana küresi; içindeki sıvı dolu/boş oranı kadar dolu, üstünde sayı. Sol üstteki can çubuğu ve kartların solundaki şimdiki mana yuvarlağı kalkar. Kart eli ve mana kodu `HudHand.cs`'te, bu dosya artık senin.~~ **Yapıldı** (`HudOrbs.cs`). Seçili kartın harcayacağı mana kürede altın renkle görünür, can düşünce açık renkli iz yavaşça iner. Turu geç ve Geri Çağır düğmeleri mana küresinin soluna, ipucu yazısı can küresinin sağına geçti.
2. ~~**Arayüz temaya uysun, hazır asset ile.** 7. maddeyi düz renklerle değil, hazır bir fantastik arayüz paketiyle yap: kart çerçeveleri, düğmeler, paneller, düşman bilgi kutusu, oda adı, menüler, kart seçme ekranı. Türkçe harfleri tam bir font.~~ **Yapıldı.** Kenney Fantasy UI Borders (CC0): paneller, düğmeler, kartlar ve kart seçme ekranı koyu taş zemin ve eski metal çerçeveyle, menü başlıklarının iki yanında süs çizgisi. Başlıklar Cinzel, yazılar Alegreya Sans (ikisi de Türkçe harfleri tam, OFL). Parçalar `Art/UI/Resources/UI` içinde. `hud.Font` artık Alegreya Sans döndürüyor, `Fx` ve `TurnTrack` yazıları da bu fonta geçti.

**Mehmet**
1. **Animasyonlar hatalı.** Yürüme, vuruş, hasar alma ve ölüm sırasında bozuk görünenleri oynayarak listele ve düzelt.
2. **Kılıç hâlâ şövalyenin elinde değil.** Kılıcın tutulduğu nokta şövalyenin eline otursun; beklerken ve vururken elden ayrılmasın.
3. **Şövalyenin başındaki can yazısı kalksın.** Can artık Duygu'nun kırmızı küresinde görünecek.
4. **Gölgenin tur sonu dönüşü pasif görünsün.** Şu an dönüş, saldırırken olduğu gibi hızlı ve güçlü; ama dönüşte hasar vermiyor ve bu garip duruyor. Dönerken yavaşlasın, sönükleşip incelsin, gözleri kapansın; saldırıdan açıkça ayrılsın.
5. **Kare işaretlerini hazır asset ile değiştir.** Gidilebilen, kesik atılacak ve tehlikeli kareler fena değil ama kodla çizilmiş; hazır bir rün/işaret paketinin çizimlerini koy, renk ayrımı kalsın.

## Berke: kurallar, ses, müzik

Dosyalar: `Scripts/Core/`, `Tests/`, `Config/GameConfig.asset`, `GameDirector.cs`, `Fx.cs`, `Sfx.cs`, `Music.cs`, `Resources/Sounds/`, `Resources/Music/`

1. **Yeni tur kuralı.** Mana, üç seçenek ve gölgenin tur sonunda şövalyeye dönmesi. Duygu ve Mehmet buna bağlı, ilk bu bitsin. Sayılar `GameConfig.asset` içinde dursun.
2. **Kartları yeni kurala uydur.** Geri Çağır kartı artık 2. seçenek oldu, yerine başka bir kart koy. Uzun Bağ ve At Hamlesi yeni hareketle çalışsın.
3. **Sesler.** `Resources/Sounds/` altındaki 10 klasörde hâlâ geçici sesler var: `move, cut, hit, hurt, die, soul, step, card, win, lose`. Hepsini gerçek kayıtlarla değiştir. Düğme sesi için `click` klasörünü aç.
4. **Müzik.** `Resources/Music/` içine `dungeon.ogg`, `gothic.ogg`, `boss.ogg` ve menü müziği.
5. **Tıklama.** Karakterin veya kolonun üstüne tıklayınca doğru kare seçilsin.
6. ~~Büyücünün saldırısına efekt.~~ **Yapıldı.** Büyücü asasına güç toplar (uca akan kıvılcımlar, dönen girdap); işaretlediği kareler sırayla patlar: yerde dönen turuncu rün ve halka, ateş sütunu, alev ve duman, kıvılcım, yanık iz. Şövalyenin durduğu kare daha sert patlar, kısa duraksama ve sarsıntıyla (`Fx.WizardCharge`, `Fx.MineBlast`).
7. Denge botunu yeni kurala uydur, zorluğu yeniden ayarla, testleri güncelle.
8. README'ye ses ve müziklerin kaynağını, yapay zekâ tablosuna efektleri yaz.

**Duygu'dan not:**
- `SetAbilities` ve `AbilityClicked` `HudView.cs`'te hazır (içi şimdilik boş), `GameDirector`'dan bağlayabilirsin. Seçili seçenek yoksa `selected = -1`.
- Jüri repoyu inceleyecek: kendi dosyalarındaki gereksiz `///` açıklamaları ve `// ----------` bölüm çizgilerini silebilir misin? Kodun neden öyle yazıldığını anlatan kısa notlar kalabilir. Ben kendi dosyalarımda yaptım.

## Duygu: arayüz

Dosyalar: `HudView.cs`, `HudHand.cs`, `HudMenus.cs`, `GameSettings.cs`, `Prefabs/Hud.prefab`, `Art/UI/`

1. **Sol panel.** Üç seçenek alt alta: ikon, ad, mana bedeli, tuşu. Seçili olan belli olsun, manası yetmeyen sönük dursun. Üzerine gelince kısa açıklama çıksın.
2. **Mana göstergesi** panelin üstünde.
3. ~~Berke'nin çağıracağı metot ve olay, önce boş haliyle pushla: `SetAbilities(string[] titles, string[] descriptions, int[] costs, bool[] usable, int selected, int mana, int maxMana)` ve `AbilityClicked(int index)`.~~ **Yapıldı.**
4. **Arayüzün görünüşü.** Düz renk kutular gidecek: hazır bir fantastik arayüz paketi ve Türkçe harfleri tam bir font. Menü, duraklatma, ayarlar, nasıl oynanır, kart seçimi ve bitiş ekranlarının hepsi aynı stilde olsun.
5. ~~Düğmeye basınca açılan sayfalar birden belirmesin, kısa bir geçişle gelsin.~~ **Yapıldı.** Menü sayfaları, kart seçme ve bitiş pencereleri 0,2 saniyede solarak ve hafifçe küçülerek açılıyor; oyun duraklatılmışken de çalışır.
6. ~~Nasıl oynanır sayfasını ve ilk odadaki ipuçlarını yeni kurala göre yaz.~~ **Yapıldı.** Sayfa yeni kuralı, üç kartı, kare renklerini ve tuşları anlatıyor. İlk odadaki ipucu `GameDirector.cs`'teki `Tutorial` metninde, Berke zaten yeni kurala göre yazmış.
7. **Mehmet'ten: arayüzün hepsini temaya uydur.** Oyun karanlık bir zindan ve gotik katedralde geçiyor; oyuncu şövalyenin siyah gölgesi, düşmanlar soluk kırmızı gölgeli. Arayüz de bu havada olsun: koyu taş ya da eski metal çerçeveler, mor gölge vurguları, okunaklı fantastik bir başlık fontu. Üst bilgi kutuları (can, XP, oda adı), Menü ve Turu geç düğmeleri, ipucu yazısı, düşman bilgi kutusu, kart seçimi ve bütün menüler aynı stilde olsun. Ekranın ortasını, yani tahtayı kapatmasın. Kamera artık daha yakın; ekran görüntüsü almak için oyunu açman yeterli.

**Duygu'nun yaptıkları:**
- Ana menü, duraklatma (Esc), ayarlar, nasıl oynanır ve onay pencereleri main'de.
- Boş `SetAbilities` ve `AbilityClicked` main'de (3. madde).
- Kendi dosyalarımdaki gereksiz yorumları sildim.
- Can ve mana küreleri main'de; sol üstte artık yalnızca XP var.
- Arayüz Kenney çerçeveleri ve yeni fontlarla giydirildi (Cumartesi 2. madde).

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
| Pazar 12:00 | Müzik, arayüz stili, oda çevreleri, çizimler, Cumartesi yeni işler |
| Pazar 15:00 | Yeni özellik yok; hata düzeltme, denge, build |
