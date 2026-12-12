# KingdomGamejam

Kingdom Jam 2026 (11–13 Aralık 2026) için Unity ile geliştirilen oyun.

## Oyun

**Shadowbound** (geçici ad), tema: The Bond.

Bir şövalyenin gölgesisin. Şövalye kendi başına savaşır; sen onunla aynı düz veya çapraz çizgide durduğunda aranızdaki bağ gerilir ve arada kalan bütün düşmanları keser. Yenilen düşmanların gölgelerini emip kart seçersin.

Her tur gölge şövalyenin ayağından başlar ve 2 mana dolar. Mana yettikçe seçenekleri istediğin kadar kullanırsın; tur bitince gölge şövalyeye geri döner:

| Tuş | Seçenek | Mana | İş |
|-----|---------|------|----|
| 1 | Uzat | 1 | Gölgeyi 2 kareye kadar uzat |
| 2 | Çek | 1 | Şövalyeyi bağ boyunca gölgeye çek, yoldakiler kesilir |
| 3 | Uzun uzat | 2 | Gölgeyi 4 kareye kadar uzat |

Unity 6000.3.10f1 ile `KingdomGame` klasörünü aç, `Assets/Shadowbound/Scenes/Main.unity` sahnesini oynat.

- **Denge, odalar, kartlar:** `Assets/Shadowbound/Config/GameConfig.asset`
- **Karakter çizimi:** `Assets/Shadowbound/Resources/Characters/goblin_idle.png` gibi adlandır. Saldırı ve hasar pozları `goblin_attack.png`, `goblin_hurt.png`. 1024x1024, saydam, ayaklar alttan 128 px yukarıda.
- **Ses:** `Resources/Sounds/cut` gibi her sesin kendi klasörü var; klasördeki kayıtlardan rastgele biri çalar. Hepsi `KingdomGame/Tools/Audio/synth.py` ile üretilir (`python Tools/Audio/synth.py`, numpy ve ffmpeg gerekir); bir klasöre başka kayıt koymak da yeter.
- **Müzik:** `Resources/Music` içinde `menu`, `dungeon`, `gothic`, `boss`; aynı betikle üretilir, döngüleri dikişsizdir.
- **Seçenekler ve mana:** `GameConfig.asset` içinde `manaPerTurn` ve `abilities` (ad, açıklama, mana, erişim).
- **Kural testleri:** Window > General > Test Runner
- **Arayüz:** Tamamı kodla kurulur. Savaş ekranı `Scripts/Game/HudView.cs`; ana menü, duraklatma, ayarlar, nasıl oynanır ve onay pencereleri `Scripts/Game/HudMenus.cs`.
- **Ayarlar:** `Scripts/Game/GameSettings.cs`. Müzik ve efekt sesi, oyun hızı, ekran sarsıntısı `PlayerPrefs` ile saklanır. Tam ekran ve çözünürlüğü Unity kendisi saklar.
- **Düğme sesi:** `Resources/Sounds/click`. Büyücü, rahip ve vezirin büyüsü `Resources/Sounds/cast`.
- **Denge botu:** `KingdomGame/Assets/Shadowbound/Scripts/Core/Balance`. Odaları acemi ve usta botlarla yüzlerce kez oynatıp kazanma oranını raporlar.

## Kontroller

| Girdi | İş |
|-------|----|
| 1, 2, 3 | Seçenek seç: Uzat, Çek, Uzun uzat |
| Sol tık | Seçili seçeneği mor kareye kullan (karakterin gövdesine tıklamak da olur) |
| Boşluk | Turu bitir |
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
| Menüler ve ayarlar | Claude Code | Ana menü, duraklatma, ayarlar ve nasıl oynanır ekranlarının kodu ile ayar kaydı; Duygu'nun isteği ve yönlendirmesiyle |
| Oda yerleşimi ve ışık | Claude Code | Hazır paketlerin parçaları takımın verdiği referansa göre yerleştirildi, oda haritaları çizildi; odaların çevresindeki mağara ve avlu zemini de aynı paketlerin parçalarıyla kuruldu |
| Kare işaretleri ve karakter hareketleri | Claude Code | Kare çerçeveleri, tehlike çizgileri ve gölge şeridinin dokusu kodla çizilen basit şekiller. Şövalye ve kılıç takımın çizimi; kılıcın salınımı, vuruşu ve karakterlerin nefes alması kodla yapıldı |
| Geçici görsel | Claude Code | Prototipteki karakterler kodla üretildi; takımın çizimleriyle değiştiriliyor |
| Efektler | Claude Code | Kesik, hasar, ölüm, ruh, büyü topu ve bağ efektleri; parçacıklar, ışık parlamaları ve sayılar kodla çizilen basit şekillerden. Renkler ve tarz Berke'nin yönlendirmesiyle |
| Ses efektleri ve müzik | Claude Code | Bütün sesler ve dört müzik parçası `Tools/Audio/synth.py` ile sentezlendi: osilatör, gürültü, süzgeç ve yankı. Hiçbir kayıt ya da hazır örnek kullanılmadı. Ses tarifi ve müziklerin tonu, akorları, ritmi Berke'nin isteğiyle |
| Denge botu | Claude Code | Odaları bütün kurallarıyla oynayan bot ve kazanma oranı raporları; düşman değerleri bu raporlara göre ayarlandı |

## Harici kaynaklar

### Ortam

| Kaynak | Yazar / Link | Lisans |
|--------|--------------|--------|
| FANTASTIC Dungeon Pack (zemin, dungeon odaları, eşyalar ve ateş efektleri) | Tidal Flask, https://www.tidalflask.com | Fab'den alınan ücretli paket; dosyalar ayrıca dağıtılamaz |
| Modular Cathedral Kit (gotik duvarlar, pencereler, sütunlar, kuleler) | SigilsVault (Kevin Barany), https://sigilsvault.itch.io/modular-cathedral-kit | CC0 |

### Arayüz

| Kaynak | Yazar / Link | Lisans |
|--------|--------------|--------|

### Ses ve müzik

Harici ses ya da müzik kaynağı yok. Bütün efektler ve müzikler `KingdomGame/Tools/Audio/synth.py` ile sıfırdan sentezlendi.

| Kaynak | Yazar / Link | Lisans |
|--------|--------------|--------|
