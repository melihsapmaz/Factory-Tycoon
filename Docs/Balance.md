# Factory Tycoon — Sayısal Denge ve Formül Referansı (v0.3)

Bu belge, `FactoryTycoon.Simulation` ve `Assets/_Project/Data/` altındaki tüm ScriptableObject değerlerinin temel sayısal kaynağıdır.

---

## 1. Binalar, Boyutlar, Maliyetler ve İnşaat Süreleri

### 1.1. Zorunlu Başlangıç Binaları (Toplam 16 kare = `84.000 $`)

| Bina | Taban Boyutu | Fiyat | İnşaat Süresi (`1×`) |
|---|---|---|---|
| İdari ofis | `2×2` | `18.000 $` | 2 gün (`40 sn`) |
| Üretim binası (Seviye 1) | `2×4` | `38.000 $` | 3 gün (`60 sn`) |
| Ham madde deposu | `2×1` | `12.000 $` | 2 gün (`40 sn`) |
| Sevkiyat deposu | `2×1` | `16.000 $` | 2 gün (`40 sn`) |

### 1.2. Genişleme ve Opsiyonel Binalar

| Bina / Arazi | Taban Boyutu | Fiyat | İnşaat Süresi (`1×`) |
|---|---|---|---|
| Ek arazi (bitişik parsel) | `2×4` | `24.000 $` | Anında |
| AR-GE | `2×2` | `18.000 $` | 3 gün (`60 sn`) |
| ÜR-GE | `2×2` | `16.000 $` | 3 gün (`60 sn`) |
| Güvenlik noktası | `1×1` | `6.000 $` | 2 gün (`40 sn`) |
| Yemekhane | `2×2` | `14.000 $` | 2 gün (`40 sn`) |
| Lojman | `2×3` | `28.000 $` | 3 gün (`60 sn`) |
| Araç garajı | `2×2` | `20.000 $` | 2 gün (`40 sn`) |
| Fabrika satış mağazası | `2×2` | `17.000 $` | 2 gün (`40 sn`) |

### 1.3. Üretim Binası Kademeli Yükseltme (`2×4` Sabit Taban)

| Seviye | Makine Kapasitesi | İnşaat / Yükseltme Bedeli | Mimari Görünüm |
|---|---|---|---|
| Seviye 1 | `2` makine | `38.000 $` | Küçük sanayi atölyesi |
| Seviye 2 | `4` makine | `30.000 $` | Modern üretim atölyesi |
| Seviye 3 | `6` makine | `45.000 $` | Orta ölçekli fabrika |
| Seviye 4 | `8` makine | `65.000 $` | Büyük endüstriyel tesis |
| Seviye 5 | `10` makine | `90.000 $` | Gelişmiş üretim kompleksi |

---

## 2. Zaman ve Takvim Hız Tablosu

- **Çalışma Günleri:** Pazartesi–Cuma `07:00–17:00` (haftada 5 iş günü, 1 dönemde 20 iş günü).
- **1 Finansal Dönem:** `28 gün` (4 hafta).
- **1 Oyun Yılı:** `13 dönem` (`364 gün`), `1×` hızda `~2 saat 1 dakika`.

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

## 3. Makine Kademeleri ve Başlangıç Reçeteleri

### 3.1. Su Isıtıcısı Makine Kademeleri

| Özellik | Ekonomik | Standart | Gelişmiş |
|---|---|---|---|
| Satın alma fiyatı | `18.000 $` | `30.000 $` | `48.000 $` |
| Operatör kapasitesi | `3` | `2` | `1` |
| Günlük üretim | `32 adet` | `40 adet` | `52 adet` |
| Üretim kalitesi | `60` | `75` | `90` |
| Defo ihtimali | `%4` | `%2` | `%1` |
| Günlük elektrik (tam kapasite) | `30 $` | `20 $` | `10 $` |

- **Eksik Operatör Formülü (Standart örnek):** `2/2 → 40 adet/gün`, `1/2 → 20 adet/gün`, `0/2 → 0 adet/gün` (elektrik = `0 $`).

### 3.2. Başlangıç Ürünleri Dengesi (Beyaz Eşya vs. Mobilya)

| Özellik | Su Isıtıcısı *(Beyaz Eşya)* | Masa *(Mobilya)* |
|---|---|---|
| Standart makine fiyatı | `30.000 $` | `30.000 $` |
| Operatör sayısı | `2` | `2` |
| Günlük üretim | `40 adet` | `20 adet` |
| Parça reçetesi & maliyeti | `48 $` (`1× Elektronik 24$` + `2× Mekanik 24$`) | `96 $` (`2× Ahşap panel 64$` + `4× Bağlantı seti 32$`) |
| Referans satış fiyatı | `100 $` | `200 $` |
| Birim nakliye | `6 $` | `12 $` |
| Depo hacmi | `1 birim` | `2 birim` |

### 3.3. Kalite Formülü
$$\text{Ürün Kalitesi} = 0.40 \times Q_{\text{hammadde}} + 0.30 \times Q_{\text{operatör}} + 0.30 \times Q_{\text{makine}}$$

---

## 4. Başlangıç Ekonomisi ve 4 Haftalık Simülasyon

### 4.1. Başlangıç Nakit Akışı (`150.000 $` Sermaye)
- 4 Zorunlu bina: `-84.000 $` (Kalan: `66.000 $`)
- 1 Standart makine: `-30.000 $` (Kalan: `36.000 $`)
- İlk haftalık parça alımı: `-9.600 $` (Kalan çalışma sermayesi: **`26.400 $`**)

### 4.2. Önerilen Başlangıç Kadrosu (8 Kişi = `11.200 $ / dönem`)

| Rol | Adet | Dönem Maaşı | Toplam |
|---|---|---|---|
| İnsan kaynakları | 1 | `1.800 $` | `1.800 $` |
| Muhasebe | 1 | `1.600 $` | `1.600 $` |
| Satın alma | 1 | `1.500 $` | `1.500 $` |
| Satış ve pazarlama | 1 | `1.700 $` | `1.700 $` |
| Ham madde depo personeli | 1 | `1.100 $` | `1.100 $` |
| Sevkiyat depo personeli | 1 | `1.100 $` | `1.100 $` |
| Üretim operatörü | 2 | `1.200 $` | `2.400 $` |
| **Toplam** | **8** | — | **`11.200 $`** |

### 4.3. Departman İş Yükü Kapasiteleri (Personel Başına)

| Departman | Kapasite |
|---|---|
| İnsan kaynakları | `50 çalışan` |
| Muhasebe | `60 çalışan` |
| Satın alma | `Haftalık 8 işlem` |
| Satış ve pazarlama | `Haftalık 5 sözleşme` |
| Depo personeli | `Günlük 180 hacim birimi` |

*(Kapasite aşımında ilgili departmanda verim ve mutluluk düşer.)*

### 4.4. 1 Dönemlik (4 Hafta) %75 Kapasite Kârlılık Özeti
- **Üretim:** `600` su ısıtıcısı (`12` defo → `588` satılabilir) / `300` masa (`6` defo → `294` satılabilir)
- **Satış Geliri:** `+58.800 $`
- **Giderler:** Parça `-28.800 $` · Maaş `-11.200 $` · Elektrik `-300 $` · Nakliye `-3.528 $` · Diğer sabit giderler `-1.800 $` *(Toplam sabit gider: `13.000 $`)*
- **Faaliyet Kârı:** `13.172 $` → **Vergi (`%10`, pozitif faaliyet kârından):** `-1.317 $`
- **Net Kâr:** **`11.855 $ / dönem`**
- **Başabaş Noktası:** `293 su ısıtıcısı` veya `147 masa` (`~%37` kapasite)
- **Makine Kademesine Göre Net Kâr (588 satışta):** Ekonomik `9.988 $` · Standart `11.855 $` · Gelişmiş `13.364 $`
- **İlk Genişleme Hedefi:** 3. dönem sonunda (`~28 dk` `1×`) kasa `~71.564 $` → Ek arazi (`24k`) + AR-GE (`18k`) + mühendis/araştırma (`4k`) sonrası `~25.564 $` nakit kalır.

---

## 5. İK, Mutluluk, Kıdem, Emeklilik ve Enflasyon Tabloları

### 5.1. Mutluluk → Verim Etkisi

| Mutluluk | Durum | Verim Etkisi |
|---|---|---|
| `90–100` | Çok mutlu | `+%10` |
| `75–89` | Mutlu | `+%5` |
| `60–74` | Normal | `%0` |
| `40–59` | Memnuniyetsiz | `-%5` |
| `20–39` | Mutsuz | `-%10` |
| `0–19` | Çok mutsuz | `-%15` |

### 5.2. Kıdem, İstifa ve Emeklilik Kuralları
- **İstifa (< 5 yıl):** `Mutluluk < 20` ve `Bağlılık < 30` durumu `≥ 14 gün` sürerse haftalık `%10` istifa ihtimali.
- **5+ Yıl Kıdem:** İstifa ihtimali `%0`.
- **Kıdem Tazminatı:** $\text{Tazminat} = \text{Güncel Dönem Maaşı} \times \text{Kıdem Yılı}$ (1 yıl altında `0 $`, 1 yıl üstünde küsuratlı süreler dahil).
- **Emeklilik:** İşe alım `18+` · Bildirim `60 yaş` (1 oyun yılı önce İK uyarır) · Zorunlu emeklilik `65 yaş`.

### 5.3. Yıllık Ekonomik Artış ve %5 Zam Sınırı
- **Yıllık Piyasa Artışı:** Durgun `%1` · Düşük `%2` · Normal `%3` *(en sık `%2–%3`)* · Hareketli `%4` · Yüksek `%5`.
- **Çalışan Zam Beklentisi (Piyasa `+%3` iken örnek):** Düşük performans `%2` · Normal `%3` · Yüksek `%4` · Çok başarılı `%5` · Piyasa üstü maaş `%1`.
- **Üst Sınır:** Maksimum `%5` (`%0` zam mümkün, mutluluk/bağlılık düşer).

---

## 6. Banka Kredileri, Prestij ve Şirket Değeri

### 6.1. Banka Kredileri (Aynı Anda En Fazla 1 Aktif Kredi)

| Paket | Anapara | Vade | Toplam Geri Ödeme | Koşul |
|---|---|---|---|---|
| Küçük | `10.000 $` | `6 dönem` | `11.000 $` (`%10`) | Başlangıçtan itibaren |
| Orta | `30.000 $` | `12 dönem` | `34.500 $` (`%15`) | Başlangıçtan itibaren |
| Büyük | `100.000 $` | `24 dönem` | `120.000 $` (`%20`) | Şirket değeri ve ödeme geçmişi |

### 6.2. Prestij (`0–100`) Ağırlıkları

| Bileşen | Ağırlık |
|---|---|
| Zamanında teslimat | `%30` |
| Ürün kalitesi | `%25` |
| Müşteri memnuniyeti | `%20` |
| Finansal istikrar | `%10` |
| Personel mutluluğu | `%10` |
| Kurumsal altyapı | `%5` |

### 6.3. Şirket Değeri & Piyasa
- **Şirket Değeri:**
  $$\text{Şirket Değeri} = \text{Nakit} + \text{Varlık Satış Değerleri} + \text{Stok Maliyet Değeri} - \text{Toplam Borçlar}$$
- **Dönemsel Talep Dalgalanması:** `±%15`
- **Otomasyon Eşiği:** Toplam şirket çalışanı `> 200` (`201.` personelde kalıcı açılır). *(Denge notu: Max seviye fabrikada ~42 çalışan olduğundan ~5 gelişmiş fabrika gerektirir; oyun testlerinde izlenecektir.)*
