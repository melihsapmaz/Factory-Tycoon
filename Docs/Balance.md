# Factory Tycoon — Sayısal Denge ve Formül Referansı (v0.4)

Bu belge, `FactoryTycoon.Simulation` ve `Assets/_Project/Data/` altındaki tüm ScriptableObject değerlerinin kesin sayısal kaynağıdır.

---

## 1. Binalar, Boyutlar, Maliyetler ve İnşaat Süreleri

*(İnşaat süreleri **takvim günüyle** ölçülür, hafta sonları dahildir. Kurulum bedeli inşaat başında düşer. İlk açılışa kadar bina taşıma ücretsizdir.)*

### 1.1. Zorunlu Başlangıç Binaları (Toplam 16 kare = `84.000 $`)

| Bina | Taban Boyutu | Fiyat | İnşaat Süresi (`1×`) |
|---|---|---|---|
| İdari ofis | `2×2` | `18.000 $` | 2 gün (`40 sn`) |
| Üretim binası (Seviye 1) | `2×4` | `38.000 $` | 3 gün (`60 sn`) |
| Parça (Ham madde) deposu | `2×1` | `12.000 $` | 2 gün (`40 sn`) |
| Sevkiyat deposu | `2×1` | `16.000 $` | 2 gün (`40 sn`) |

### 1.2. Genişleme ve Opsiyonel Binalar

| Bina / Arazi | Taban Boyutu | Fiyat | İnşaat Süresi (`1×`) |
|---|---|---|---|
| Ek arazi (bitişik parsel) | `2×4` | `24.000 $` | Anında |
| İkinci bağımsız tesis arsası | Bağımsız | `45.000 $` | Anında |
| AR-GE | `2×2` | `18.000 $` | 3 gün (`60 sn`) |
| ÜR-GE | `2×2` | `16.000 $` | 3 gün (`60 sn`) |
| Güvenlik noktası | `1×1` | `6.000 $` | 2 gün (`40 sn`) |
| Yemekhane | `2×2` | `14.000 $` | 2 gün (`40 sn`) |
| Lojman | `2×3` | `28.000 $` | 3 gün (`60 sn`) |
| Araç garajı | `2×2` | `20.000 $` | 2 gün (`40 sn`) |
| Fabrika satış mağazası | `2×2` | `17.000 $` | 2 gün (`40 sn`) |

### 1.3. Üretim Binası Kademeli Yükseltme (`2×4` Sabit Taban, Her Yükseltme `3 Gün`)
*(Mevcut makineler 3 günlük geliştirme boyunca çalışmaya devam eder.)*

| Seviye | Makine Yeri | O Seviyeye Geçiş Bedeli | Mimari Görünüm |
|---|---|---|---|
| Seviye 1 | `2` makine | `38.000 $` *(ilk inşaat)* | Küçük sanayi atölyesi |
| Seviye 2 | `4` makine | `30.000 $` | Modern üretim atölyesi |
| Seviye 3 | `6` makine | `45.000 $` | Orta ölçekli fabrika |
| Seviye 4 | `8` makine | `65.000 $` | Büyük endüstriyel tesis |
| Seviye 5 | `10` makine | `90.000 $` | Gelişmiş üretim kompleksi |

---

## 2. İlk Yatırım Yolu (Kilit Açma Koşulları)

| Koşul | Açılan Seçenek | Önerilen Bedel |
|---|---|---|
| İlk teslimat | Stok satışına hızlı erişim | Ücretsiz |
| `3` zamanında teslimat | Bitişik `2×4` ek parsel | `24.000 $` |
| İlk ek parsel | `2×2` AR-GE binası | `18.000 $` |
| İlk yeni ürün | `2×2` ÜR-GE binası | `16.000 $` |
| `Prestij 35` ve `10` teslimat | İkinci bağımsız tesis arsası | `45.000 $` |
| `201` çalışan | Tesis bazlı otomasyon *(kalıcı)* | Ücretsiz |

- **İlk AR-GE Projesi:** `4 hafta` sürer (`Mühendis ücreti 2.000 $` + `Proje gideri 2.000 $` = `4.000 $`).

---

## 3. Zaman ve Takvim Hız Tablosu

- **Çalışma Saatleri:** Pazartesi–Cuma `07:00–17:00` (`10 saat`, haftada `5` iş günü, 1 dönemde `20` iş günü).
- **1 Finansal Dönem:** `28 gün` (4 hafta) · **1 Oyun Yılı:** `13 dönem` (`364 gün`, `1×` hızda `~2 saat 1 dakika`).

| Hız Kademesi | 1 Oyun Günü | 1 Dönem (28 Gün) |
|---|---|---|
| `Duraklat (0×)` | — | — |
| `1×` | `20,00 sn` | `9 dk 20 sn` |
| `2×` | `10,00 sn` | `4 dk 40 sn` |
| `3×` | `6,67 sn` | `3 dk 07 sn` |
| `4×` | `5,00 sn` | `2 dk 20 sn` |
| `6×` | `3,33 sn` | `1 dk 33 sn` |
| `8×` | `2,50 sn` | `1 dk 10 sn` |

---

## 4. Makine Kademeleri, Reçeteler ve Depo Hacimleri

### 4.1. Makine Kademeleri (`Su Isıtıcısı / Masa`)

| Makine | Fiyat | Kadro | Günlük Adet | Kalite | Hurda (Defo) | Günlük Elektrik (Tam) |
|---|---|---|---|---|---|---|
| Ekonomik | `18.000 $` | `3` | `32 / 16` | `60` | `%4` | `30 $` |
| Standart | `30.000 $` | `2` | `40 / 20` | `75` | `%2` | `20 $` |
| Gelişmiş | `48.000 $` | `1` | `52 / 26` | `90` | `%1` | `10 $` |

- **Elektrik Formülü:** $\text{Elektrik} = \text{Tasarlanan Kadro} \times \text{Çalışılan Saat} \times 1\,\$$ (`0` operatörde `0 $`).
- **Hız Çarpanı:** $\text{Efektif Hız} = \text{Günlük Adet} \times \frac{\text{Mevcut Operatör}}{\text{Tasarlanan Kadro}}$.
- **Geri Dönüş Süresi (`588` satışta):** Standart makinenin `+12.000 $` farkı `~6,4 dönem`, Gelişmiş makinenin `+18.000 $` farkı `~11,9 dönem`.

### 4.2. Başlangıç Ürünleri & Depo / Araç Hacimleri

| Ürün | Adet Bazlı Reçete | Parça Maliyeti | Referans Satış | Nakliye | Depo Hacmi |
|---|---|---|---|---|---|
| Su ısıtıcısı | `1× Elektronik (24 $)` + `2× Mekanik (12 $)` | `48 $` | `100 $` | `6 $` | `1 birim` |
| Masa | `2× Ahşap panel (32 $)` + `4× Bağlantı seti (8 $)` | `96 $` | `200 $` | `12 $` | `2 birim` |

- **Önerilen Kapasiteler:** Parça deposu `1.200` birim (`1 parça = 1 birim`) · Sevkiyat deposu `600` birim · Sevkiyat aracı `200` birim.
- **Kalite Formülü:** $\text{Kalite} = 0.40 \times Q_{\text{parça}} + 0.30 \times Q_{\text{operatör}} + 0.30 \times Q_{\text{makine}}$.

---

## 5. Başlangıç Ekonomisi ve 4 Haftalık Kâr Testi

### 5.1. Başlangıç Yatırımı (`150.000 $` Sermaye)
- 4 Zorunlu bina: `-84.000 $` → `66.000 $`
- 1 Standart makine: `-30.000 $` → `36.000 $` *(min. `15.000 $` işletme sermayesi bırakılmalı)*
- İlk 5 iş günü için parça (`200` ısıtıcı / `100` masa): `-9.600 $` → **`26.400 $`** çalışma sermayesi
- İlk müşteri talebi (1. hafta): `140` su ısıtıcısı veya `70` masa.

### 5.2. 8 Kişilik Başlangıç Kadrosu (`11.200 $ / dönem`) & İş Yükleri

| Görev | Kişi | Kişi Başı | Önerilen İş Yükü |
|---|---|---|---|
| İnsan kaynakları | 1 | `1.800 $` | `50` çalışan |
| Muhasebe | 1 | `1.600 $` | `60` çalışan |
| Satın alma | 1 | `1.500 $` | Haftada `8` alım |
| Satış ve pazarlama | 1 | `1.700 $` | Haftada `5` sözleşme |
| Depo görevlisi | 2 | `1.100 $` | Günde `180` hacim birimi / kişi |
| Operatör | 2 | `1.200 $` | Standart makine başına `2` |

- **Sabit Giderler:** `11.200 $` maaş + `1.800 $` bina/yemek/temel hizmet = **`13.000 $ / dönem`**.

### 5.3. 4 Haftalık (`%75` Kapasite) Kâr & Talep Duyarlılığı
- **Temel Senaryo (`588` ısıtıcı / `294` masa):** Gelir `+58.800 $` − Parça `28.800 $` − Elektrik `300 $` − Sevkiyat `3.528 $` − Sabit `13.000 $` = `13.172 $` vergi öncesi → **`%10` vergi (`1.317,20 $`)** → **Net Kâr: `11.854,80 $`**.
- **Birim Katkı & Başabaş:** Sağlam ısıtıcı katkısı `44,51 $` (masa `89,02 $`) → Başabaş: **`293` ısıtıcı** veya **`147` masa** (`~%37` kapasite).
- **Talep Senaryoları (Isıtıcı / Masa → Net Sonuç):**
  `0 / 0 → -13.000 $` · `280 / 140 → -537 $` · `320 / 160 → +1.119 $` · `480 / 240 → +7.528 $` · `588 / 294 → +11.855 $` · `784 / 392 (Tam) → +19.706 $`.
- **İlk Genişleme (3. Dönem Sonu, `~28 dk` `1×`):** Kasa `71.564,40 $` − Ek parsel (`24k`) − AR-GE (`18k`) − İlk proje & mühendis (`4k`) = `25.564,40 $`.

---

## 6. İK, Mutluluk, Kıdem, Emeklilik ve Enflasyon

### 6.1. Mutluluk → Verim Çarpanı

| Mutluluk | Verim Çarpanı | Durum |
|---|---|---|
| `90–100` | `1,10` (`+%10`) | Çok mutlu |
| `75–89` | `1,05` (`+%5`) | Mutlu |
| `60–74` | `1,00` (`%0`) | Normal |
| `40–59` | `0,95` (`-%5`) | Memnuniyetsiz |
| `20–39` | `0,90` (`-%10`) | Mutsuz |
| `0–19` | `0,85` (`-%15`) | Çok mutsuz |

### 6.2. Kıdem, İstifa, Tazminat ve Emeklilik
- **İstifa (`< 5 yıl`):** `Mutluluk < 20` + `Bağlılık < 30` + `14 gün` kesintisiz → haftalık `%10` olasılık (`5+ yıl` = `%0`).
- **Tazminat:** $\text{Tazminat} = \text{Güncel Dönem Maaşı} \times \frac{\text{Hizmet Günü}}{364}$ (`< 364 gün` veya istifada `0 $`).
- **Emeklilik:** Giriş `18+` · Bildirim `60` · 1 yıllık uyarı `64` · Zorunlu emeklilik `65`.

### 6.3. Yıllık Ekonomik Artış ve `%5` Zam Sınırı
- **Yıllık Piyasa Artışı (`%1 / %2 / %3 / %4 / %5`) Olasılıkları:** Sırasıyla **`%10, %30, %35, %20, %5`**.
- **20 Yıllık `%3` Örnek Seyir (Sabit Hacim):** Başlangıç `100 $ / 11.200 $ / 11.855 $` → Yıl 5 `115,93 $ / 12.984 $ / 13.743 $` → Yıl 10 `134,39 $ / 15.052 $ / 15.932 $` → Yıl 20 `180,61 $ / 20.228 $ / 21.411 $`.
- Satın alma gücü karşılaştırması için **yıllık fiyat endeksi** tutulur.

---

## 7. Banka Kredileri, Prestij, Şirket Değeri ve Olay Sınırları

### 7.1. Tek Aktif Kredi Paketleri

| Paket | Anapara | Vade | Dönem Taksiti | Toplam Ödeme | Açılış Koşulu |
|---|---|---|---|---|---|
| Küçük | `10.000 $` | `6 dönem` | `1.833,33 $` *(son: `1.833,35 $`)* | `11.000 $` | Kurtarma için her zaman açık |
| Orta | `30.000 $` | `12 dönem` | `2.875,00 $` | `34.500 $` | `75.000 $` şirket değeri |
| Büyük | `100.000 $` | `24 dönem` | `5.000,00 $` | `120.000 $` | `250.000 $` şirket değeri + min. `1` kapanmış kredi |

### 7.2. Prestij (`0–100`) ve Şirket Değeri
- **Prestij Ağırlıkları:** Zamanında teslimat `%30` · Kalite `%25` · Müşteri memnuniyeti `%20` · Mali istikrar `%10` · Çalışan memnuniyeti `%10` · Altyapı/Güvenlik/Mağaza `%5`.
- **Şirket Değeri:** $\text{Nakit} + \text{Varlık Satış Bedeli} + \text{Maliyetle İzlenen Stok} - \text{Kalan Anapara ve Borçlar}$ *(kredi kullanımı anlık şirket değerini artırmaz; eksi bakiye ikinci kez borç düşülmez)*.
- **Piyasa & Olaylar:** Dönemsel talep dalgalanması `±%15` · İlk `4 hafta` rastgele olumsuz olay `0` · Sonrasında iki rastgele olumsuz olay arası min. `14 gün`.
- **Otomasyon Eşiği:** `201.` personelde kalıcı açılır *(max seviye fabrikada ~42 çalışan → ~5 gelişmiş fabrika; testte izlenecek)*.
