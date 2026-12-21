# Factory Tycoon — Unity Teknik Mimari

Bu belge, **Factory Tycoon** Unity 6 (`6000.6.7f1`, URP 3D, Windows PC) projesinin kod organizasyonunu, katman bağımlılıklarını ve temel teknik kararlarını tanımlar.

---

## 1. Klasör Yapısı

```text
Factory Tycoon/
├── Docs/                          # Proje dokümantasyonu (Unity import etmez)
└── Assets/
    ├── _Project/                  # Tüm proje varlıkları (Project penceresinde en üstte)
    │   ├── Art/                   # Animations, Materials, Models, Shaders, Textures, VFX
    │   ├── Audio/                 # Mixers, Music, SFX (Ambient, Buildings, UI)
    │   ├── Data/                  # ScriptableObjects (Buildings, Economy, HR, Products, Research)
    │   ├── Prefabs/               # Buildings, Characters, Environment, Systems, UI, Vehicles
    │   ├── Scenes/                # Bootstrap, MainMenu, Gameplay, Sandbox
    │   ├── Scripts/               # Katmanlı C# kodları (her klasörde kendi .asmdef'i)
    │   ├── Tests/                 # EditMode (saf C# testler) & PlayMode (entegrasyon)
    │   └── UI/                    # Fonts, Icons, Layouts (UXML/Prefab), Styles (USS)
    ├── Settings/                  # Unity URP / Renderer varlıkları
    └── ThirdParty/                # Harici / Asset Store paketleri (izole)
```

---

## 2. Assembly Definition (`.asmdef`) Katman Mimarisi

Derleme süresini kısa tutmak, spagetti kodu derleyici seviyesinde engellemek ve simülasyonu EditMode testleriyle bağımsız doğrulamak için tek yönlü bağımlılık grafiği uygulanır:

```mermaid
flowchart TD
    Core["FactoryTycoon.Core"]
    Util["FactoryTycoon.Utilities"]
    Sim["FactoryTycoon.Simulation"]
    Grid["FactoryTycoon.Grid"]
    Cam["FactoryTycoon.Camera"]
    Aud["FactoryTycoon.Audio"]
    UI["FactoryTycoon.UI"]
    Ed["FactoryTycoon.Editor (Editor Only)"]
    TE["Tests.EditMode"]
    TP["Tests.PlayMode"]

    Sim --> Core
    Sim --> Util
    Grid --> Core
    Grid --> Sim
    Grid --> Util
    Cam --> Core
    Cam --> Util
    Aud --> Core
    Aud --> Util
    UI --> Core
    UI --> Sim
    UI --> Grid
    UI --> Aud
    UI --> Util
    Ed --> Core
    Ed --> Sim
    Ed --> Grid
    Ed --> Util
    TE --> Sim
    TE --> Grid
    TP --> UI
    TP --> Cam
```

### Katman Kuralları
- **`FactoryTycoon.Core`:** Sıfır bağımlılık. Temel arayüzler, oyun durumu, zaman/takvim sözleşmeleri, event/mesajlaşma ve Save/Load kontratları.
- **`FactoryTycoon.Utilities`:** Sıfır bağımlılık. Genel amaçlı matematik, koleksiyon, formatlama yardımcıları.
- **`FactoryTycoon.Simulation`:** **Tamamen saf C# oyun mantığı.** `UI`, `Camera`, `Audio` veya sahne `MonoBehaviour` sınıflarına asla bağımlı olmaz. Ekonomi, üretim kuyruğu (FIFO), kalite/defo, İK, AR-GE/ÜR-GE, sözleşmeler, krediler, prestij ve rakip simülasyonu burada yaşar.
- **`FactoryTycoon.Grid`:** Arazi parsel yönetimi, `4×4` / `2×4` grid koordinatları, bina döndürme, yerleşim doğrulama ve inşaat durumu takibi.
- **`FactoryTycoon.Camera` & `FactoryTycoon.Audio`:** Yalnızca görsel/işitsel sunum; `Core` üzerinden gelen olayları dinler.
- **`FactoryTycoon.UI`:** `Simulation` ve `Grid` verilerini okuyup ekrana yansıtır, kullanıcı komutlarını (inşa et, işe al, zam yap, hız değiştir) ilgili sistemlere iletir.
- **`FactoryTycoon.Editor`:** Yalnızca Unity Editör'de derlenir (`includePlatforms: ["Editor"]`); Windows `.exe` çıktısına dahil edilmez.

---

## 3. Temel Mimari İlkeler

### 3.1. Simülasyon — Görsel Dünya Ayrımı
- Ekonomik ve operasyonel simülasyon `MonoBehaviour.Update()` içinde dağınık çalışmaz; merkezi bir **Simulation Clock / Tick** sürücüsü tarafından deterministik adımlarla ilerletilir.
- **Çoklu Fabrika Desteği:** Oyuncunun kamerası A fabrikasına bakarken B fabrikası 3D sahnede render edilmese bile `FactoryTycoon.Simulation` içinde arka planda hesaplanmaya devam eder.
- **Araç/NPC Bağımsızlığı:** Kamyon, forklift ve çalışan NPC animasyonları görsel geri bildirimdir; `8×` hızda fizik/navigasyon bozulmasını önlemek için takvim tick'iyle birebir fiziksel senkron zorunlu tutulmaz.

### 3.2. Veri Odaklı Tasarım (ScriptableObject)
- Tüm binalar, üretim sektörleri, ürünler, reçeteler, makine kademeleri, personel rolleri ve araştırma düğümleri `Assets/_Project/Data/` altında **ScriptableObject** olarak tanımlanır.
- Yeni bir sektör (ör. `Otomotiv` veya `Tekstil`) ya da yeni bir ürün eklemek kod değişikliği gerektirmeden yeni veri varlıkları oluşturarak yapılabilmelidir.
- Çalışma zamanı verileri (anlık stok, nakit, personel durumu) düz C# sınıflarında/struct'larında tutulur; ScriptableObject'ler çalışma zamanında **mutasyona uğratılmaz (read-only tanım)**.

### 3.3. Zaman, Hız ve Determinizm Mimarisi
- Zaman motoru `Duraklat (0×)` ve `1×, 2×, 3×, 4×, 6×, 8×` hızlarını destekler.
- Normal hızda (`1×`) `1 oyun günü = 20 sn` (`07:00–17:00` çalışma penceresi).
- **Hız Determinizmi Kuralı:** Aynı kayıt dosyası `1×` ve `8×` hızda eşit oyun süresi ilerletildiğinde **stok, nakit ve üretim kuyruğu birebir aynı kalmalıdır.** Bu nedenle simülasyon sabit adım (*fixed simulation tick*) ile ilerler, değişken `Time.deltaTime` doğrudan ekonomik hesaplara girmez.
- Dönem sonu (her 28 günde bir: maaşlar, sabit giderler, vergi, kredi taksiti, talep dalgalanması) ve yıl sonu (her 13 dönemde bir: enflasyon artışı, yıllık fiyat endeksi, yıllık zamlar, emeklilik/kıdem güncellemeleri) olay tabanlı tetiklenir.
- Kritik olaylar (nakit eksiye düşme, emeklilik uyarısı, üretimin durması vb.) zaman motorunu otomatik olarak `0×` durumuna çekebilir; aynı sorun çözümsüz beklerken oyuncuyu tekrar tekrar duraklatmaz.

### 3.4. Kayıt Sistemi (Save / Load)
- Hem **otomatik kayıt** (dönem başı / belirli aralıklarla) hem **manuel kayıt** desteklenir.
- `FactoryTycoon.Simulation` saf C# veri modellerinden oluştuğu için tüm şirket, fabrika, bina, makine, personel, sözleşme, araştırma ve finans durumu tek bir serileştirilebilir `SaveData` kök nesnesiyle dışa aktarılır (sürüm numaralı JSON formatı).

---

## 4. Kod Standardı ve Test Stratejisi

- **Format & İsimlendirme:** Proje kökündeki [.editorconfig](../.editorconfig) geçerlidir (UTF-8, 4 boşluk, Allman süslü parantez, özel alanlar `_camelCase`, genel üyeler `PascalCase`).
- **EditMode Birim Testleri (`Assets/_Project/Tests/EditMode/`):**
  - `1×` vs `8×` hız determinizmi testi (aynı başlangıç durumunda birebir aynı nakit, stok ve kuyruk).
  - Kalite formülü (`%40 + %30 + %30`), elektrik formülü, başabaş/vergi hesabı, FIFO + parça rezervasyonu, 5+ yıl kıdem/tazminat/emeklilik (`60/64/65`), maksimum `%5` zam sınırı, kredi açılış/geri ödeme kuralları ve olay `14 gün` soğuma sınırı.
- **PlayMode Testleri (`Assets/_Project/Tests/PlayMode/`):**
  - Sahne yükleme, grid yerleşimi, kamera sınırları ve temel UI etkileşimleri.

---

## 5. Geliştirme Araçları & Kaynak Kontrolü

- **Unity Sürümü:** `6000.6.7f1` (`x86_64`), URP `17.6.0`
- **Canlı Editör & Ajan Kontrolü:** `com.unity.pipeline` (`1.2.0`) yüklü, `runInBackground: 1` aktif, Antigravity MCP sunucusu yapılandırılmış.
- **Git Stratejisi:** Her temel adım temiz bir geri dönüş noktası olarak commit edilir (`Library/`, `Logs/`, `UserSettings/`, `*.csproj`, `*.sln` `.gitignore` ile hariç tutulur).
