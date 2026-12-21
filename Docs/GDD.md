# Factory Tycoon — Oyun Tasarım Belgesi (GDD v0.3)

## 1. Oyun Özeti ve Temel İlkeler

**Factory Tycoon**, oyuncunun boş bir sanayi arazisinden başlayarak kendi üretim şirketini kurduğu, bina yerleşimini planladığı, makineleri ve personeli yönettiği, ham madde tedarik edip sözleşmelerle ürün sattığı ve zamanla çoklu fabrikalı bir sanayi grubuna dönüştüğü bir **3D PC yönetim/simülasyon** oyunudur.

- **Oyuncu Rolü:** "Tepeden yöneten el" — oyuncu avatarı/karakteri yoktur. Şirket adını oyuncu belirler.
- **Zorluk ve Bitiş:** Zorluk seviyesi ve kesin oyun sonu (*game over / win screen*) yoktur; açık uçlu büyüme ve şirket değeri/prestij rekabeti esastır.
- **Ana KPI'lar (Oyuncunun Sürekli İzlediği Göstergeler):**

| Gösterge | Kapsam |
|---|---|
| Para (Nakit) | Şirket geneli |
| Prestij (0–100) | Şirket geneli |
| Personel Mutluluğu | Fabrika özelinde |
| Ham Madde Depo Doluluğu | Fabrika özelinde |
| Sevkiyat Depo Doluluğu | Fabrika özelinde |

---

## 2. Temel Oyun Döngüsü

```text
Müşteri Talebi
  → Maliyet ve Kapasite Analizi
  → Fiyat Teklifi ve Pazarlık
      ├── Anlaşma Yok → Yeni Müşteri Talebi
      └── Anlaşma Var
            → Ham Madde Temini (Dış Tedarikçiler)
            → Üretim (FIFO + Hammadde Önceliği)
            → Kalite Hesabı & Defo Ayıklama → Sevkiyat Deposu
            → Sevkiyat & Teslimat
            → Tahsilat & Prestij Güncellemesi
            → Yatırım, AR-GE/ÜR-GE ve Büyüme
```

- Oyuncu hem **siparişe üretim** hem de **stoğa üretim** yapabilir. Stokta bekleyen ürünler için ayrıca müşteri aranabilir.

---

## 3. Başlangıç Sistemi (Bootstrap)

Oyunun başlangıç kilitlenmesini önlemek için (İK/Satın Alma/Satış olmadan personel alınamaması paradoksu) kesinleştirilen başlangıç kuralları:

- **Sermaye:** `150.000 $`
- **Arazi:** Ücretsiz `4×4` (16 kare) boş arazi — 4 zorunlu binayı tam sığdırır, ekstra binalara yer kalmaz.
- **Başlangıç Personeli:** `1 İnsan Kaynakları (İK)` personeli. İdari ofis inşa edilene kadar doğrudan şirket menüsünden erişilebilir.
- **Başlangıç Binası / Makinesi:** Yok.
- **Başlangıç Sektörü Seçimi (İlk Sürüm):** `Beyaz eşya` veya `Mobilya ve dekorasyon`.
- **Başlangıç Durumu:** Oyun **duraklatılmış** başlar. Oyuncu 4 zorunlu binayı sığdıramayacak şekilde yerleştirirse sistem uyarı verir.

---

## 4. Üretim Sektörleri (8 Sektör)

İlk sürümde **`Beyaz eşya`** ve **`Mobilya ve dekorasyon`** aktif olur; diğer 6 sektör veri odaklı mimariyle genişlemeye hazır tanımlanır:

| # | Sektör | Karakteristik |
|---|---|---|
| 1 | **Beyaz eşya** *(İlk sürüm)* | Teknoloji ve kalite odaklı |
| 2 | **Mobilya ve dekorasyon** *(İlk sürüm)* | Depolama ve malzeme verimliliği |
| 3 | Cam ve seramik | Kırılma ve enerji maliyeti |
| 4 | Kimya ve plastik | Ham madde verimliliği |
| 5 | Metal ve makine | Yüksek yatırım ihtiyacı |
| 6 | Otomotiv | Karmaşık tedarik zinciri |
| 7 | Tekstil | Yüksek üretim hacmi |
| 8 | Savunma | Özel sözleşmeler ve yüksek kalite şartları |

> **Sektör Dengesi Kuralı:** Başlangıçta hangi sektör seçilirse seçilsin, başlangıç ürününün makinesi ve kârlılık matematiği eşitlenmiş olarak başlar (bkz. [Balance.md](./Balance.md)).

---

## 5. Arazi, Binalar ve İnşaat Sistemi

### 5.1. Yerleşim Kuralları
- Kare tabanlı (grid) yerleşim kullanılır; grid çizgileri **yalnızca inşaat modunda** görünür.
- Binalar 90° adımlarla döndürülebilir.
- **Komşuluk kuralı:** Binaların yan yana olmasının herhangi bir bonus veya ceza etkisi **yoktur** (komşuluk bonus/cezaları bilinçli olarak kaldırılmıştır).
- Ek arazi, mevcut araziye bitişik parsel (`2×4`) satın alınarak genişletilir.

### 5.2. Bina Türleri (11 Aktif + 1 Kaldırılan)
- **Zorunlu İlk 4 Bina:**
  1. `İdari ofis` (`2×2`)
  2. `Üretim binası` (`2×4`, Seviye 1–5 yükseltilebilir)
  3. `Ham madde deposu` (`2×1`)
  4. `Sevkiyat deposu` (`2×1`)
- **Opsiyonel / Genişleme Binaları (7 adet):**
  5. `AR-GE` (`2×2`)
  6. `ÜR-GE` (`2×2`)
  7. `Güvenlik noktası` (`1×1`)
  8. `Yemekhane` (`2×2`)
  9. `Lojman` (`2×3`)
  10. `Araç garajı` (`2×2`)
  11. `Fabrika satış mağazası` (`2×2`)
- **Kaldırılan Bina:** `Ham madde üretim binası` — oyuncu kendi ham maddesini üretmez, dış tedarikçilerden satın alır.

### 5.3. Kademeli Bina Yükseltmesi
- Binalar yükseltildiğinde kapladıkları taban alanı değişmez; kat/yükseklik, cephe tasarımı, iç düzen ve kapasite artar (ör. Üretim binası Seviye 1 = 2 makine → Seviye 5 = 10 makine).

### 5.4. İnşaat Süreci
- İnşaat süreleri normal hızda (`1×`) **2–3 oyun günü** (`40–60 sn`) sürer.
- Birden fazla bina aynı anda paralel inşa edilebilir.
- İnşaat halindeki binaya tıklandığında tamamlanma yüzdesi (`%`) ve kalan süre görünür.
- Görsel 7 aşamalı inşaat animasyonu detayları için bkz. [ArtStyle.md](./ArtStyle.md).

---

## 6. Zaman, Takvim ve Vardiya Sistemi

- **Vardiya:** Her zaman **tek vardiya, Pazartesi–Cuma 07:00–17:00**. Cumartesi–Pazar tatildir; fazla mesai ve gece vardiyası yoktur.
- **Zaman Akışı:** *Cities: Skylines* benzeri kontrol — **Duraklat** + **5 hızlandırma kademesi** (`1×`, `2×`, `3×`, `4×`, `6×`, `8×`).
- **Normal Hız (`1×`):** `1 oyun günü = 20 saniye`.
- **Finansal Takvim:** `28 gün (4 hafta) = 1 dönem`; `13 dönem (364 gün) = 1 oyun yılı` (`1×` hızda ~2 saat 1 dakika).
- **Kritik Olaylarda Otomatik Duraklatma:** Nakit krizi, önemli sözleşme/emeklilik bildirimi vb. kritik olaylarda oyun otomatik duraklatılır ve ekranda bildirim gösterilir.

---

## 7. Makineler, Üretim, Kalite ve Depolama

### 7.1. Makineler
- Her makine **yalnızca kendi ürün ailesine** özeldir.
- Her ürün için 3 makine kademesi bulunur: **Ekonomik**, **Standart**, **Gelişmiş** (satın alma fiyatı, operatör ihtiyacı, günlük üretim, üretim kalitesi, defo ihtimali ve günlük elektrik tüketimi farklılaşır).
- **Eksik Operatör Kuralı:** `0 operatör = üretim durur` (ve elektrik harcamaz); eksik operatörde üretim orantılı yavaşlar.
- **Elektrik:** Makinenin tasarlanan operatör kapasitesine göre hesaplanır; makine duruyorsa elektrik gideri oluşmaz.
- **Arıza & Tamir:** Teknik servis departmanı yoktur. Seyrek oluşan arızalarda dışarıdan servis gelip tamir eder ve yalnızca tamir maliyeti kasaya yansır.

### 7.2. Parçalar & Reçeteler
- Ham maddeler `kg / lt` yerine **adet** bazlı parçalarla tanımlanır (ör. `Elektronik parça`, `Mekanik parça`, `Ahşap panel`, `Bağlantı seti`).

### 7.3. Üretim Sırası (FIFO + Hammadde Önceliği)
- Üretim planlama departmanı **yoktur**.
- Siparişler alınış sırasına göre (**FIFO**) kuyruğa girer.
- Kuyruktaki bir siparişin parçası eksikse makine boş beklemez, bir sonraki hammaddesi hazır siparişe geçer; eksik parça temin edildiğinde eski sipariş önceliğini geri alır.

### 7.4. Ürün Seviyesi, Kalite ve Defo Ayrımı
- Kalite kontrol departmanı **yoktur**.
- Üç kavram birbirinden tamamen ayrıdır:
  1. **Ürün Seviyesi (`1–5`):** Teknolojik/tasarımsal kademe (ÜR-GE ile yükselir).
  2. **Ürün Kalitesi (`1–100`):**
     $$\text{Kalite} = (\text{Ham Madde Kalitesi} \times 0.40) + (\text{Operatör Kalitesi} \times 0.30) + (\text{Makine Kalitesi} \times 0.30)$$
  3. **Defo:** Ayrı olasılıkla hesaplanır; defolu ürünler **otomatik hurdaya ayrılır ve kaybolur**.

### 7.5. Hacim Bazlı Depolama
- Hem Ham Madde Deposu hem Sevkiyat Deposu **hacim birimi** ile çalışır.
- Depo personeli ayrıldığı için bonus kapasite mevcut stokun altına düşerse stok silinmez; ancak doluluk normal kapasitenin altına inene kadar yeni giriş durur.

---

## 8. İnsan Kaynakları (İK) Sistemi

### 8.1. Aktif Departman / Roller
`İnsan kaynakları (İK)`, `Muhasebe`, `Satın alma`, `Satış ve pazarlama`, `Ham madde depo personeli`, `Sevkiyat depo personeli`, `Üretim operatörü`, `Güvenlik`, `AR-GE / Mühendis`, `ÜR-GE`, `Şoför`, `Mağaza personeli`.

*(Kaldırılan departmanlar: Teknik servis, Üretim planlama, Kalite kontrol.)*

### 8.2. Radar Yetenek Standardı (`1–100`, Tamamı Yüksek = Olumlu)
Tüm radar özellikleri pozitif yönlüdür (`1` en düşük, `100` en iyi):
- Eski negatif kavramların dönüştürülmüş halleri: `Dikkat`, `Dayanıklılık`, `Güvenilirlik`, `Üretim tutarlılığı`, `Yakıt verimliliği`.
- Diğer yetenekler: `Üretim kalitesi`, `Bağlılık`, `Pazarlık`, `Keşfedicilik (İK)`, `Alan yönetimi (Depo)`, `Zekâ`, `Potansiyel`, `Mutluluk`.
- **Maaş beklentisi** radar grafiği dışında parasal değer olarak gösterilir.

### 8.3. Yaş, İşe Alım ve Gelişim
- İşe alım yaşı `18+`. Genç adaylar çoğunlukla daha ucuz/düşük yetenekli, yaşlı adaylar daha pahalı/yeteneklidir; ancak nadir olarak yetenekli genç adaylar da çıkabilir.
- Personel çalıştıkça **çok yönlü** gelişir; yaşlı çalışanın gence mentorluk yapması mekaniği **yoktur**.
- **Üretim Unvanları** (yalnızca ismin yanında görünür, yaptığı iş değişmez):
  `Çırak (0 saat)` → `Üretim operatörü (200 saat)` → `Kıdemli operatör (1.000 saat)` → `Ustabaşı (2.500 saat)` → `Üretim şefi (5.000 saat)`.

### 8.4. Mutluluk, Grev, İstifa, Kıdem Tazminatı ve Emeklilik
- **Grev:** Tamamen kaldırılmıştır. Mutsuz personel çalışmaya devam eder ancak verimi düşer (`+%10` ile `-%15` arası).
- **İstifa (< 5 Yıl Kıdem):** `Mutluluk < 20` **ve** `Bağlılık < 30` durumu **en az 14 oyun günü** sürerse haftalık `%10` istifa ihtimali doğar.
- **5+ Yıl Kıdem Koruması:** `5 yıl ve üzeri` kıdemli çalışan içerideki kıdem tazminatı nedeniyle **istifa etmez**; düşük verimle çalışmaya devam eder (oyuncu tazminatını ödeyerek işten çıkarabilir).
- **Kıdem Tazminatı:** 1 yıldan az çalışana ödenmez; 1 yıl ve sonrasında `Güncel Dönem Maaşı × Kıdem Yılı` (küsuratlı süreler dahil).
- **Emeklilik:** `60 yaş`ta emeklilik bildirimi, `65 yaş`ta zorunlu emeklilik (birikmiş tazminat ödenir). İK, 1 oyun yılı önceden oyuncuyu bilgilendirir. 5 yıllık istifa koruması emekliliği engellemez.

### 8.5. Yıllık Ekonomik Artış ve Maksimum %5 Zam
- Her oyun yılı başında piyasa yıllık artış oranı (`%1–%5`, çoğunlukla `%2–%3`) belirlenir; ürün fiyatları, ham madde, makineler, binalar, arazi, nakliye, elektrik ve yeni aday maaş beklentileri bu oranla ölçeklenir.
- Yıllık zam kararını oyuncu tek tek verebilir veya İK yeteneğine göre İK'ya devredebilir.
- **Kesin Sınır:** Hiçbir çalışanın zam beklentisi ve yıllık zammı **`%5`'i geçmez** (`%0` zam yapılabilir ancak mutluluk ve bağlılık düşer).

---

## 9. AR-GE ve ÜR-GE (Şirket Geneli Ortak)

- **AR-GE:** Yeni ürün aileleri keşfeder (ör. `Masa → Sandalye → Koltuk / Yatak`, `Masa → Dolap → Kitaplık`). Yeni ürün ailesi için yeni makine alınmalıdır.
- **ÜR-GE:** Mevcut ürünü `Seviye 1 → 5` arası geliştirir (ör. `Sandalye → Ofis sandalyesi → Ergonomik ofis sandalyesi → Yönetici koltuğu → Premium yönetici koltuğu`). Geliştirilmiş modeller **mevcut makinede** üretilebilir.
- **Ortak Bilgi Kuralı:** AR-GE ve ÜR-GE araştırmaları tüm şirkette ortaktır; aynı araştırma iki kez yapılmaz. Birden fazla araştırma binası farklı projelerde paralel çalışabilir; bina satılsa bile öğrenilmiş teknolojiler kaybolmaz.

---

## 10. Tedarik, Sözleşmeler, Finans, Prestij ve Çoklu Fabrika

### 10.1. Tedarikçiler & Sözleşmeler
- **Tedarikçi Parametreleri:** Birim fiyat, ham madde kalitesi, teslimat süresi, günlük/aylık kapasite, güvenilirlik, minimum sipariş miktarı, ödeme vadesi.
- **Sözleşme Alanları:** Müşteri, ürün, ürün seviyesi, minimum kalite, adet, teslimat adresi, termin tarihi, birim satış fiyatı, ödeme vadesi, gecikme cezası, kısmi teslimat izni, avans oranı.
- **Pazarlık Müşteri Parametreleri:** Pazarlık sabrı, bütçe, kalite hassasiyeti, teslimat hassasiyeti, şirkete güven.
- **Tahsilat:** Teslimat gerçekleştiğinde yapılır. Kârlılık gösteriminde tek bir standart yöntem seçilip tüm UI'da tutarlı kullanılır.

### 10.2. Finans, İflas ve Krediler
- **Finansal Aşamalar:** Pozitif nakit → Ödemeler karşılanamıyor *(Sarı uyarı)* → Nakit eksiye düşüyor *(Kritik uyarı + duraklatma)* → Ödeme yapılamıyor *(Borç)* → Uzun süreli borç *(Prestij ve mutluluk kaybı)*.
- **Kurtarma Araçları:** Makine/araç/bina/arazi satışı, personel çıkarma, indirimli stok satışı ve banka kredisi (aynı anda **en fazla 1 aktif kredi**).
- **Muhasebe Raporlaması:** Toplam kıdem tazminatı yükü, önümüzdeki yıl emekli olacak personeller ve tahmini emeklilik ödemeleri gösterilir.

### 10.3. Şirket Geneli vs. Fabrika Özelinde Kapsam Ayrımı
- **Şirket Geneli:** Para, Prestij, Şirket değeri, Banka kredisi, AR-GE araştırmaları, ÜR-GE araştırmaları, Başarımlar, Yıllık ekonomik artış oranı.
- **Fabrika Özelinde:** Personeller, Mutluluk, Makineler, Stoklar, Üretim sırası, Sözleşmeler, Araçlar, Otomasyon.

### 10.4. Piyasa, Rakipler ve Olaylar
- **Dönemsel Talep Dalgalanması:** `±%15`.
- **Rakipler:** *Nordex Industries*, *Voltera Group*, *Atlas Manufacturing*, *Westline* vb. arka planda basitleştirilmiş simülasyonla şirket değeri, prestij ve çalışan sayısına göre sıralanır.
- **Rastgele Olaylar:** Olumsuz olaylar seyrek olur; olumlu rastgele olaylara yer verilmez.

### 10.5. Otonom Fabrika Yönetimi (201+ Personel)
- Toplam şirket personeli **200'ü geçtiğinde (201. personelde)** fabrika bazlı isteğe bağlı otomasyon açılır ve personel sayısı sonradan düşse bile kalıcı olarak açık kalır.
- Otomasyona alınan fabrika tedarik, sözleşme, üretim ve sevkiyatı kendisi yürütür; büyük yatırımlar oyuncuda kalır.
