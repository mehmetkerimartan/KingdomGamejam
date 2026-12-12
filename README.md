# KingdomGamejam

Kingdom Jam 2026 (11–13 Aralık 2026) için Unity ile geliştirilen oyun.

## Oyun

**Shadowbound** (geçici ad), tema: The Bond.

Bir şövalyenin gölgesisin. Şövalye yanına gelen düşmana kendi başına vurur, yürüyüşünü ise sen yönetirsin; şövalyeden uzaklaştığında aranızdaki bağ gerilir ve hangi açıda olursa olsun değdiği bütün düşmanları keser; gölgenin durduğu kare de sayılır. Bağ yerde uzandığı için alçak engellerin üstünden geçer. Gölgeyi uzattığında ya da şövalyeyi yürüttüğünde bağın üstündeki her düşman yeniden kesilir. Düşmanların sırasında biri yürüyerek gergin bağa ya da gölgenin üstüne basarsa o da kesilir; bağ boyunca yürümeye devam ederken ikinci kez kesilmez. Yenilen düşmanların gölgelerini emip kart seçersin.

Her tur gölge şövalyenin ayağından başlar ve 2 gölge enerjisi dolar. Seçenekler ekranın altında kart olarak durur; kartı seçip mor kareye tıklarsın. Gölge enerjin yettikçe kartları istediğin kadar oynarsın, şövalyeyi de turda bir kare yürütebilirsin; tur bitince gölge şövalyeye geri döner:

| Tuş | Seçenek | Enerji | İş |
|-----|---------|------|----|
| 1 | Uzat | 1 | Gölgeyi 2 kareye kadar uzat |
| 2 | Uzun uzat | 2 | Gölgeyi 4 kareye kadar uzat |
| 3 | Adım | 0 | Şövalyeyi bir kare yürüt, turda bir kez; gerilen bağ değdiği düşmanları keser |

Unity 6000.3.10f1 ile `KingdomGame` klasörünü aç, `Assets/Shadowbound/Scenes/Main.unity` sahnesini oynat.

- **Denge, odalar, kartlar:** `Assets/Shadowbound/Config/GameConfig.asset`
- **Karakter çizimi:** `Assets/Shadowbound/Resources/Characters/goblin_idle.png` gibi adlandır. Saldırı ve hasar pozları `goblin_attack.png`, `goblin_hurt.png`. 1024x1024, saydam, ayaklar alttan 128 px yukarıda.
- **Ses:** `Resources/Sounds/cut` gibi her sesin kendi klasörü var; klasördeki kayıtlardan rastgele biri çalar. Kayıtlar Kenney'nin CC0 paketlerinden; kaynakları aşağıda. Bir klasöre başka kayıt koymak yeter.
- **Müzik:** `Resources/Music` içinde `menu`, `dungeon`, `gothic`, `boss`; OpenGameArt'tan CC0 parçalar, döngüde çalar.
- **Seçenekler ve mana:** `GameConfig.asset` içinde `manaPerTurn` ve `abilities` (ad, açıklama, mana, erişim).
- **Kural testleri:** Window > General > Test Runner
- **Arayüz:** Tamamı kodla kurulur. Savaş ekranı `Scripts/Game/HudView.cs`, alttaki kart eli ve mana göstergesi `Scripts/Game/HudHand.cs`; ana menü, duraklatma, ayarlar, nasıl oynanır ve onay pencereleri `Scripts/Game/HudMenus.cs`.
- **Ayarlar:** `Scripts/Game/GameSettings.cs`. Müzik ve efekt sesi, oyun hızı, ekran sarsıntısı `PlayerPrefs` ile saklanır. Tam ekran ve çözünürlüğü Unity kendisi saklar.
- **Düğme sesi:** `Resources/Sounds/click`. Büyücü, rahip ve vezirin büyüsü `Resources/Sounds/cast`.
- **Denge botu:** `KingdomGame/Assets/Shadowbound/Scripts/Core/Balance`. Odaları acemi ve usta botlarla yüzlerce kez oynatıp kazanma oranını raporlar.

## Kontroller

| Girdi | İş |
|-------|----|
| 1, 2, 3 ya da karta tıkla | Kart seç: Uzat, Uzun uzat, Adım |
| Sol tık | Seçili kartı mor kareye oyna; karakterler tıklamayı tutmaz, arkalarındaki kare seçilir |
| Boşluk | Gölgeyi bırakıp şövalyenin adımına geç (enerji kalsa da olur); bir daha basınca turu bitir. Enerji ve adım bitince tur kendiliğinden biter |
| Q, E | Kamerayı tahtanın çevresinde 90° döndür; önü kapatan duvarlar saydamlaşır (deneysel) |
| 1, 2, 3 (kart ekranında) | Kart seç |
| Esc | Duraklat; menüdeyken geri |
| F1–F7 | İlgili odadan başla (yalnızca editör ve geliştirme build'i) |

## Takım

| Kişi | Alan |
|------|------|
| Mehmet | Dungeon ve gotik odalar, ışık, sahne |
| Duygu | Arayüz, menüler, ayarlar |
| Berke | Ses, müzik, efektler, oynanış ve denge |

Karakterleri üçümüz çiziyoruz.

## Yapay zekâ kullanım beyanı

Kural kitapçığı gereği yapay zekâ kullanımı burada güncel tutulur.

| Alan | Araç | Ne ölçüde |
|------|------|-----------|
| Repo kurulumu | Claude Code | `.gitignore`, `.gitattributes`, README iskeleti |
| Tasarım | Claude Code | Takımın fikrinden yola çıkan mekanik önerileri, denge değerleri, GDD yazımı |
| Kod | Claude Code | Oyun kuralları, sahne kurulumu, arayüz kodu, testler |
| Menüler, ayarlar ve arayüz | Claude Code | Ana menü, duraklatma, ayarlar ve nasıl oynanır ekranlarının kodu ile ayar kaydı; can küresi, gölge enerjisi barı ve savaş ekranındaki kutuların kodu (can küresinin önündeki gül pencere ile bütün kutu, düğme, kart, portre ve enerji barının perçinli demir çerçeveleri Katedral kitinin pencere ve kapı dokularından üretildi; dönen sıvı, enerji küreleri ve yanıp sönen enerji bedeli kodla çizildi); Kenney çerçevelerinin ve fontların seçilip arayüze yerleştirilmesi. Duygu'nun isteği ve yönlendirmesiyle |
| Oda yerleşimi ve ışık | Claude Code | Hazır paketlerin parçaları takımın verdiği referansa göre yerleştirildi, oda haritaları çizildi; odaların çevresindeki mağara ve avlu zemini, odalardaki alçak taş duvarlar, korkuluklar ve çevredeki kamp, mangal, fener köşeleri de aynı paketlerin parçalarıyla kuruldu; zindan odaları uçurumda asılı kale platformu olarak kuruldu (payandalar, mazgallı kenarlar, zincirler, dev kolonlar, uzak adacıklar); at boss odası takımın referansına göre geniş, düzensiz kenarlı bir salon (basamaklı kürsü, taht, halı, uçurum oyukları) olarak kuruldu; oda içindeki örümcek ağları, ahşap iskele ve merdiven, raflar da aynı paketin parçaları, takımın verdiği referansa göre yerleştirildi; odanın dışını karartan perde ve kenar kararması, ortamdaki dış hat mürekkep çizgisi ve renk bastırma (ekran efekti shader'ı), meşale ışıklarının kısılıp ortam ışığının artırılması, toz zerreleri ve yerdeki sis kodla yapıldı |
| Kare işaretleri, gölgeler ve karakter hareketleri | Claude Code | Kare çerçeveleri, tehlike çizgileri, oyuncunun yerdeki esnek ve kenarı yumuşak gölgesi, şövalyenin ayağının altındaki yumuşak gölge, düşmanların yer gölgeleri ve karakterlerin ince beyaz konturu (shader) kodla çizilen basit şekiller. Şövalye, kılıç, goblinler, taş, ogre (dört renk) ve sopası, büyücüler (iki renk) ve asaları, at boss takımın çizimi; kılıcın, sopanın ve asanın elde tutulup savrulması, taşın fırlatılması, gölgenin tur sonunda pasifçe geri sürünmesi ve karakterlerin nefes alması kodla yapıldı. Karakterlerin meşale ışığını alması için normal haritaları takımın çizimlerinden kodla türetildi ve shader'da ışıkla birleştirildi; karakterler odanın ortam rengini alır, ayakları zemine doğru kararır |
| Geçici görsel | Claude Code | Prototipteki karakterler kodla üretildi; takımın çizimleriyle değiştiriliyor. İskelet, mızraklı, rahip ve vezir hâlâ bu geçici çizimlerle |
| Efektler | Claude Code | Kesik, hasar, ölüm, ruh, büyü topu ve bağ efektleri; büyücünün asasına güç toplaması ve işaretlediği karelerin rün, ateş sütunu ve dumanla patlaması; vurulanın beyaz parlaması, geri tepmesi, hit stop ve sarsıntı kodla yapıldı. Kesik hilalleri, kıvılcımlar, duman, yanık izi, ruh girdabı ve izleri, patlamadaki rün Kenney Particle Pack'in çizimleri; ışın, ışık parlamaları, sayılar ve kalan parçacıklar kodla çizilen basit şekiller. Paket seçimi, renkler ve tarz Berke'nin yönlendirmesiyle |
| Ses seçimi | Claude Code | Sesler ve müzikler insan yapımı CC0 kayıtlar (kaynaklar aşağıda); yapay zekâyla ses üretilmedi. Hangi kaydın nerede çalacağı seçildi, sessiz başlangıçlar kesildi ve ses seviyeleri eşitlendi; Berke'nin isteğiyle |
| Denge botu | Claude Code | Odaları bütün kurallarıyla oynayan bot ve kazanma oranı raporları; düşman değerleri bu raporlara göre ayarlandı |

## Harici kaynaklar

### Ortam

| Kaynak | Yazar / Link | Lisans |
|--------|--------------|--------|
| FANTASTIC Dungeon Pack (zemin, dungeon odaları, eşyalar ve ateş efektleri) | Tidal Flask, https://www.tidalflask.com | Fab'den alınan ücretli paket; dosyalar ayrıca dağıtılamaz |
| Modular Cathedral Kit (gotik duvarlar, pencereler, sütunlar, kuleler; can küresinin gül penceresi ve arayüzün demir çerçeveleri bu kitin dokularından üretildi: `Resources/Hud/HudRose`, `Resources/UI/gothic-*`) | SigilsVault (Kevin Barany), https://sigilsvault.itch.io/modular-cathedral-kit | CC0 |

### Arayüz

| Kaynak | Yazar / Link | Lisans |
|--------|--------------|--------|
| Fantasy UI Borders (başlık süsü) | Kenney, https://kenney.nl/assets/fantasy-ui-borders | CC0 (`Art/UI/Licenses`) |
| Cinzel (başlık fontu) | Natanael Gama, https://github.com/NDISCOVER/Cinzel | SIL Open Font License 1.1 (`Art/UI/Licenses`) |
| Alegreya Sans (yazı fontu) | Huerta Tipográfica, https://github.com/huertatipografica/Alegreya-Sans | SIL Open Font License 1.1 (`Art/UI/Licenses`) |

### Efektler

| Kaynak | Yazar / Link | Lisans |
|--------|--------------|--------|
| Particle Pack (kesik, kıvılcım, duman, yanık, yıldız, girdap ve iz çizimleri) | Kenney, https://kenney.nl/assets/particle-pack | CC0 (`Resources/Fx/Kenney/License.txt`) |

### Ses ve müzik

| Kaynak | Yazar / Link | Lisans |
|--------|--------------|--------|
| RPG Audio (gölge hareketi, kesik, vuruşun kesik katmanı, kart) | Kenney, https://kenney.nl/assets/rpg-audio | CC0 |
| Impact Sounds (vuruş, şövalyenin hasarı, ölüm, adım) | Kenney, https://kenney.nl/assets/impact-sounds | CC0 |
| Interface Sounds (tıklama, ruh, büyü) | Kenney, https://kenney.nl/assets/interface-sounds | CC0 |
| Music Jingles (kazanma, kaybetme) | Kenney, https://kenney.nl/assets/music-jingles | CC0 |
| Dungeon Ambience (zindan odaları, `dungeon`) | yd, https://opengameart.org/content/dungeon-ambience | CC0 |
| Dark Forest Theme (gotik odalar, `gothic`) | cynicmusic, https://opengameart.org/content/dark-forest-theme | CC0 |
| The Final Battle (son oda, `boss`) | skrjablin, https://opengameart.org/content/the-final-battle | CC0 |
| Dark Theme (menü, `menu`) | JaggedStone, https://opengameart.org/content/dark-theme | CC0 |
