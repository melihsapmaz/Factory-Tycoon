# Factory Tycoon — Oyun Tasarım Belgesi (GDD v0.4)

## 1. Oyun Özeti ve Temel İlkeler

**Factory Tycoon** *(KARO GAMES)*, oyuncunun boş bir sanayi arazisinden başlayarak kendi üretim şirketini kurduğu, bina yerleşimini planladığı, makineleri ve personeli yönettiği, ham madde tedarik edip sözleşmelerle ürün sattığı ve zamanla çoklu fabrikalı bir sanayi grubuna dönüştüğü bir **3D PC yönetim/simülasyon** oyunudur.

- **Oyuncu Rolü:** "Tepeden yöneten el" — oyuncu avatarı/karakteri yoktur. Şirket adını oyuncu belirler.
- **Zorluk ve Bitiş:** Zorluk seviyesi ve kesin oyun sonu (*game over / win screen*) yoktur; açık uçlu büyüme, kilometre taşları ve şirket değeri/prestij rekabeti esastır.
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
  → Maliyet ve Kapasite Analizi (Satış & Pazarlama raporu)
  → Fiyat Teklifi ve Pazarlık (Oyuncu maliyet üzerine kâr yüzdesi girer)
      ├── Anlaşma Yok → Yeni Müşteri Talebi
      └── Anlaşma Var
            → Ham Madde Temini (Dış Tedarikçiler)
            → Üretim (FIFO + Hammadde Önceliği + Parça Rezervasyonu)
            → Kalite Hesabı & Defo Ayıklama → Sevkiyat Deposu
            → Sevkiyat & Teslimat (veya Fabrika Satış Mağazası perakende)
            → Tahsilat & Prestij Güncellemesi
            → Yatırım, AR-GE/ÜR-GE ve Büyüme
```

- Oyuncu hem **siparişe üretim** hem de **stoğa üretim** yapabilir. Stokta bekleyen ürünler için müşteri aranabilir veya Fabrika Satış Mağazası'nda perakende satılabilir.

---

## 3. Başlangıç Sistemi (Bootstrap)

- **Sermaye:** `150.000 $`
- **Arazi:** Ücretsiz `4×4` (16 kare) boş arazi — 4 zorunlu binayı tam sığdırır, ekstra binalara yer kalmaz.
- **Başlangıç Personeli:** `1 İnsan Kaynakları (İK)` personeli. İdari ofis inşa edilene kadar şirket menüsünden erişilir.
- **İK Güvenlik Ağı:** İlk İK ayrılırsa **tek adaylık ücretsiz işe alım ekranı** açılır (yeni İK maaşlıdır), böylece oyun kilitlenmez.
- **Başlangıç Binası / Makinesi:** Yok.
- **Başlangıç Sektörü Seçimi (İlk Sürüm):** `Beyaz eşya` veya `Mobilya ve dekorasyon`.
- **Kurulum Kuralları:**
  - Oyun **duraklatılmış** başlar; maaşlar zaman ilerleyince işler.
  - İnşaat harcamaları inşaat **başında** kasadan düşer.
  - Kalan zorunlu binaların sığıp sığmadığı yerleştirme sırasında kontrol edilir; **ilk açılışa kadar bina taşıma ücretsizdir**.
  - İlk makine alımında kasada en az **`15.000 $`** işletme sermayesi bırakılması önerilir.
- **İlk Müşteri (Onboarding):** İlk hafta için düşük riskli **`140 su ısıtıcısı`** veya **`70 masa`** talebi sunulur (standart makine 5 iş gününde ortalama `196` veya `98` sağlam ürün verir). Teklif reddedilirse yeni müşteri aranabilir.

---

## 4. Üretim Sektörleri ve Ürün Katalogları

### 4.1. 8 Üretim Sektörü

| # | Sektör | Karakteristik |
|---|---|---|
| 1 | **Beyaz eşya** *(İlk sürüm)* | Teknoloji ve kalite odaklı |
| 2 | **Mobilya ve dekorasyon** *(İlk sürüm)* | Depolama ve malzeme verimliliği |
| 3 | Cam, seramik ve porselen | Kırılma ve enerji maliyeti |
| 4 | Kimya ve plastik | Ham madde verimliliği |
| 5 | Metal eşya ve makine | Yüksek yatırım ihtiyacı |
| 6 | Otomotiv | Karmaşık tedarik zinciri |
| 7 | Tekstil, giyim ve deri | Yüksek üretim hacmi |
| 8 | Savunma | Özel sözleşmeler ve yüksek kalite şartları |

> **Sektör Dengesi Kuralı:** Başlangıçta hangi sektör seçilirse seçilsin başlangıç ürününün makinesi ve kârlılık matematiği eşitlenmiş olarak başlar (bkz. [Balance.md](./Balance.md)).

### 4.2. İlk 2 Sektörün Tam Ürün Katalogları
- **Beyaz Eşya (14 Ürün):**
  - *AR-GE Öncesi:* `Su ısıtıcı`, `Ütü`
  - *AR-GE ile Açılanlar:* `Fırın`, `Mikrodalga fırın`, `Ocak`, `Buzdolabı`, `Derin dondurucu`, `Bulaşık makinesi`, `Çamaşır makinesi`, `Kurutma makinesi`, `Saç kurutma makinesi`, `Elektrikli süpürge`, `Klima`, `Vantilatör`
- **Mobilya ve Dekorasyon (6 Ana Aile + ÜR-GE Seviyeleri):**
  - *AR-GE Öncesi:* `Masa`, `Sandalye`
  - *AR-GE ile Açılanlar:* `Dolap`, `Yatak`, `Koltuk`, `Kitaplık` *(her aile ÜR-GE ile Seviye 1 → 5 / V2–V5 arası gelişir)*

---

## 5. Arazi, Binalar, Hizmetler ve İnşaat Sistemi

### 5.1. Arazi ve Yerleşim Kuralları
- Kare tabanlı (grid) yerleşim kullanılır; grid çizgileri **yalnızca inşaat modunda** görünür.
- Binalar 90° adımlarla döndürülebilir. **Komşuluk, kapı yönü ve bina mesafesi üretimi etkilemez** (iç yollar görseldir).
- Bitişik parsel (`2×4`) mevcut fabrikanın parçasıdır; 4 temel bina tekrarlanmaz.
- **Yeni Bağımsız Tesis Arsası (Çoklu Fabrika):** Satın alım sırasında **fiyat**, **birim kare sayısı** ve **sevkiyat merkezine uzaklık** (teslimat hızına etki) stratejik parametreler olarak değerlendirilir. Yeni sektöre geçildiğinde 4 zorunlu bina o tesiste yeniden kurulmalıdır.

### 5.2. Bina Türleri ve İşlevleri (11 Aktif)
- **Zorunlu İlk 4 Bina:**
  1. `İdari ofis` (`2×2`) — İK, Muhasebe, Satın Alma, Satış & Pazarlama.
  2. `Üretim binası` (`2×4`, Seviye 1–5) — Makineler ve operatörler.
  3. `Ham madde (Parça) deposu` (`2×1`) — Tedarik edilen parçaların depolanması (`1.200` hacim).
  4. `Sevkiyat deposu` (`2×1`) — Nihai ürün depolama ve yükleme (`600` hacim).
- **Opsiyonel / Genişleme Binaları (7 adet):**
  5. `AR-GE` (`2×2`) — Yeni ürün aileleri keşfi.
  6. `ÜR-GE` (`2×2`) — Mevcut ürün ailelerini Seviye `1–5` geliştirme.
  7. `Güvenlik noktası` (`1×1`) — Hırsızlık olasılığını azaltır ve prestije katkı sağlar (fabrika büyüdükçe güvenlik ihtiyacı artar).
  8. `Yemekhane` (`2×2`) — Kurulmadığında dışarıdan yemek arabası gelir *(düşük maliyet + düşük mutluluk)*; kurulduğunda maliyet artar ama çalışan mutluluğunu ciddi oranda yükseltir.
  9. `Lojman` (`2×3`) — O tesiste çalışanların mutluluğunu artırır.
  10. `Araç garajı` (`2×2`) — Şirketin kendi sevkiyat kamyon/tırlarını satın alabilmesi için zorunludur *(başlangıçta nakliye şoför dahil dışarıdan alınır)*.
  11. `Fabrika satış mağazası` (`2×2`) — Faaliyet gösterilen her sektör için 1 adet kurulabilir; depodaki ürünlerin perakende satışını yapar.
- **Kaldırılan Bina:** `Ham madde üretim alanı` (oyuncu kendi ham maddesini üretmez, dış tedarikçilerden satın alır).

### 5.3. İşletme Hizmetleri
- `Temizlik hizmeti` *(personel mutluluğuna doğrudan etki)*
- `İSG hizmeti` *(iş kazası riskini azaltma)*
- `Personel eğitimi` *(kilometre taşı ile açılır; yetenek gelişimini destekler)*
- `Doğal afet sigortası` *(olağandışı afet maliyetini hafifletir)*

### 5.4. İnşaat ve Kademeli Yükseltme Kuralları
- İnşaat süreleri **takvim günüyle** (hafta sonu dahil) ölçülür (`1×` hızda `2–3 gün` = `40–60 sn`).
- Birden fazla bina paralel inşa edilebilir; tıklandığında `%` ilerleme ve kalan süre görünür.
- **Üretim Binası Yükseltmesi (Seviye 1–5):** Taban alanı (`2×4`) değişmez; yeni makine slotları **`3 günlük`** geliştirme bitince açılır ve **mevcut makineler geliştirme boyunca çalışmaya devam eder**.
- 7 aşamalı inşaat animasyonu detayları için bkz. [ArtStyle.md](./ArtStyle.md).

---

## 6. Zaman, Takvim ve Vardiya Sistemi

- **Vardiya:** Tek vardiya, Pazartesi–Cuma **`07:00–17:00`** (10 saat); Cumartesi–Pazar üretim yapılmaz.
- **Zaman Akışı:** **Duraklat (`0×`)** + 5 hızlandırma kademesi (`1×`, `2×`, `3×`, `4×`, `6×`, `8×`). Normal hızda `1 oyun günü = 20 sn`.
- **Finansal Takvim:** `28 gün (4 hafta) = 1 dönem`; `13 dönem (364 gün) = 1 oyun yılı`.
- **Kritik Olaylarda Duraklatma:** Ödenemeyen ücret, tüm üretimin durması, nakit eksiye düşmesi, yetişmeyecek sözleşme vb. durumlarda zaman durur; pencere sebebi, etkilenen tesisi ve çözüm seçeneklerini gösterir. **Aynı sorun tekrar tekrar duraklatmaz.**

---

## 7. Makineler, Üretim, Kalite ve Depolama

### 7.1. Makineler ve Parçalar
- Her makine yalnızca **tek bir ürün ailesini** ve onun ÜR-GE sürümlerini üretir; 3 kademe bulunur (**Ekonomik**, **Standart**, **Gelişmiş**).
- **Eksik Operatör & Elektrik:** Hız, dolu operatör oranıyla çarpılır; `0 operatör = üretim ve elektrik durur`. Elektrik: `Tasarlanan operatör sayısı × çalışılan saat × 1 $`.
- **Parçalar:** `kg / lt` yerine **adet** bazlıdır (`1 parça = 1 hacim birimi`).
- **Arıza & Bakım:** Bakım kadrosu kurulmaz; dış servis arızayı otomatik giderir ve ücreti kasaya yansır.

### 7.2. Üretim Sırası (FIFO), Rezervasyon ve Stok Riski
- Üretim planlama departmanı yoktur; her makine kendi ürününe ait en eski uygun siparişi işler.
- Parçası eksik olan iş bekler; eksikleri tamamlanınca mevcut birim bitirilir ve sıra eski işe döner.
- **Rezervasyon:** Ayrılmış parça veya ürün başka siparişte kullanılamaz. **Stok emirleri sözleşmelerden sonra gelir.**
- **Stok Nakit Riski:** Stok emrinden önce yaklaşan maaşlar, parça ödemeleri ve beklenen tahsilatlar gösterilir; 1 dönemlik sabit giderin (`13.000 $`) altına düşülüyorsa uyarı çıkar. Talep yokken üretimi durdurma hakkı oyuncudadır.

### 7.3. Ürün Seviyesi, Kalite ve Defo Ayrımı
- Kalite kontrol departmanı yoktur; üç kavram birbirinden ayrıdır:
  1. **Ürün Seviyesi (`1–5`):** ÜR-GE ile yükselir; eski sürüm sözleşmeleri aynı makinede tamamlanabilir.
  2. **Ürün Kalitesi (`1–100`):** `Parça kalitesi %40 + Operatör kalitesi %30 + Makine kalitesi %30`.
  3. **Defo:** Ayrı olasılıkla hesaplanır; kusurlu ürün otomatik hurdaya gider (parça ve enerji geri alınmaz). **Sağlam ama düşük kalite puanlı ürün hurdaya gitmez, daha düşük beklentili bir müşteriye satılabilir.**

### 7.4. Depolama ve Sevkiyat
- Parça deposu `1.200`, sevkiyat deposu `600`, sevkiyat aracı `200` hacim birimidir (ek sefer gerekirse termin uzar).
- Gelen sipariş için depoda yer ayrılır; çıkış deposu dolarsa makine bekler.
- Depo personeli ayrıldığı için bonus kapasite düşerse mevcut stok korunur, kapasite normale dönene kadar yeni giriş durur.

---

## 8. İnsan Kaynakları (İK) ve Radar Yetenek Sistemi

### 8.1. Pozitif Radar Standardı (`1–100`, Yüksek = İyi)
Tüm radar eksenleri pozitif yönlüdür; **Maaş Beklentisi** radar dışında parasal değer olarak gösterilir.

- **Ortak Özellikler:** `Bağlılık` *(istifa eşiği)* · `Dayanıklılık` *(hastalık/iş gücü kaybı direnci)* · `Zekâ` *(yaş aldıkça mesleki yeteneklerin ulaşabileceği maksimum potansiyel tavanı)*
- **Takım Çalışması Sinerjisi:** Aynı arazide aynı işi yapan yüksek `Takım Çalışması` değerine sahip personeller birbirinin bağlılığına, mutluluğuna ve ana mesleki yeteneğine bonus verir.

| Rol / Varlık | Özel Radar Eksenleri *(Ortak: Bağlılık, Dayanıklılık, Zekâ + aşağıdakiler)* |
|---|---|
| **İnsan Kaynakları (İK)** | `Keşfedicilik` *(aday havuzu & puan aralığı netliği)*, `İkna Kabiliyeti` *(aday maaş pazarlığı)*, `Takım Çalışması` |
| **Muhasebe** | `Teşvik Bilgisi` *(vergi teşviki araştırma)*, `Hesaplama Yeteneği` *(maaş/vergi zamanında ödeme)*, `Takım Çalışması` |
| **Satın Alma** | `Pazarlık Becerisi` *(tedarik indirimi)*, `Keşfedicilik` *(tedarikçi yelpazesi)*, `Takım Çalışması` |
| **Satış & Pazarlama** | `Pazarlık Becerisi` *(satış kârlılığı)*, `Keşfedicilik` *(müşteri yelpazesi)*, `Takım Çalışması` |
| **Üretim Operatörü** | `Üretim Kalitesi`, `Çalışma Hızı`, `Dikkat` *(iş kazası önleme)* |
| **Depo Personeli (Ham Madde / Sevkiyat)** | `Alan Yönetimi` *(istifleme ile depo kapasitesine küçük bonus)*, `Çalışma Hızı`, `Dikkat` |
| **Sevkiyat Şoförü** | `Sevkiyat Hızı`, `Araç Bakımı` *(yolda arıza giderme)*, `Dikkat` |
| **ÜR-GE Mühendisi** | `Geliştirme Hızı`, `Geliştirme Yeteneği` *(araştırma barı ilerleme gücü)*, `Takım Çalışması` |
| **AR-GE Mühendisi** | `Araştırma Hızı`, `Araştırma Yeteneği` *(araştırma barı ilerleme gücü)*, `Takım Çalışması` |
| **Güvenlik Personeli** | `İçgüdü` *(hırsızlık/güvenlik müdahalesi)*, `Prestij Etkisi`, `Takım Çalışması` |
| **Fabrika Satış Personeli** | `Çalışma Hızı`, `Prestij Etkisi`, `Alan Yönetimi` |
| **Makineler *(7 eksen)*** | `Üretim Kalitesi`, `Üretim Hızı`, `Güvenilirlik`, `Kullanım Kolaylığı` *(operatör mutluluğu +/-)*, `Üretim Tutarlılığı` *(defo)*, `Tamir Maliyeti`, `Enerji Verimliliği` |
| **Sevkiyat Araçları *(7 eksen)*** | `Yakıt Verimliliği`, `Depo Kapasitesi`, `Bakım Aralığı`, `Hız`, `Güvenilirlik`, `Kullanım Kolaylığı` *(şoför mutluluğu +/-)*, `Bakım Maliyeti` |

### 8.2. Gelişim, Unvanlar, Kıdem, İstifa ve Emeklilik
- **Gelişim:** Yalnızca **aktif çalışılan saatler** deneyim kazandırır (boşta geçen süre gelişim sağlamaz). Her dönem tüm mesleki özellikler potansiyel sınırına kadar farklı hızlarda gelişir. Yaşlı çalışanın gence mentorluk bonusu **yoktur**.
- **Üretim Unvanları (iş tanımı değişmez, ismin yanında görünür):**
  `Çırak (0 saat)` → `Üretim operatörü (200)` → `Kıdemli operatör (1.000)` → `Ustabaşı (2.500)` → `Üretim şefi (5.000)`.
- **İstifa (< 5 Yıl Kıdem):** `Mutluluk < 20` **ve** `Bağlılık < 30` durumu **14 gün kesintisiz** sürerse haftalık `%10` istifa kontrolü yapılır. Puanlardan biri düzelirse sayaç sıfırlanır. Tam 5. yılın dolduğu gün koruma istifa kontrolünden **önce** uygulanır.
- **5+ Yıl Kıdem Koruması:** İstifa ihtimali `%0`; çalışan düşük verimle çalışmaya devam eder (kıdem şirket içi tesis değiştirince korunur).
- **Kıdem Tazminatı:** İşten çıkarma veya emeklilikte en az `364 gün` hizmeti olanlara `Güncel dönem maaşı × hizmet günü / 364` ödenir (`< 1 yıl` veya gönüllü istifada `0 $`).
- **Emeklilik:** İşe giriş `18+` · Bildirim `60 yaş` · **1 yıllık uyarı `64 yaş`** · Zorunlu emeklilik **`65 yaş`** (önce çalışılan günlerin ücreti ve tazminat ödenir, sonra kadro boşaltılır; ödeme gününe kadar kasadan karşılık kesilmez).

### 8.3. Yıllık Ekonomik Artış ve Maksimum `%5` Zam
- Her `364 günde` piyasa artışı `%1–%5` arasında belirlenir; yeni teklifler, parçalar, enerji, nakliye, yeni işe alım ve yatırım fiyatları güncellenir. **İmzalanmış satışlar ve mevcut kredi taksitleri değişmez.**
- Oyuncu veya yetkilendirilmiş İK her çalışana yılda 1 kez `%0–%5` zam verebilir (parçalı zamla `%5` sınırı aşılamaz; yeni ücret ertesi iş günü başlar).

### 8.4. Grev Mekaniği *(Faz 5 — Son Faz)*
- **Faz 1–4:** Grev kapalıdır; mutsuz çalışan görevine devam eder (hız kaybı en fazla `-%15`).
- **Faz 5 (Son Faz):** Fabrika genelinde mutluluk kritik eşiğin altına düşerse (maaş gecikmesi, zam beklentisi karşılanmaması, temizlik/hizmet eksikliği vb.) **fabrika genelinde grev** başlar ve üretim durur.
  - Çalışanlar toplu pankart gösterir; tıklandığında **pazarlık penceresi** açılır.
  - Pencerede maaş, lojman vb. talepler ve bunları gerçekleştirmek için **termin tarihi** belirtilir; oyuncu kabul veya ret eder *(talebin azlığı/çokluğu pazarlık edilemez)*.

---

## 9. AR-GE, ÜR-GE, Sözleşmeler, Finans, Kilometre Taşları ve Otomasyon

### 9.1. AR-GE & ÜR-GE (Şirket Geneli Ortak)
- **AR-GE** yeni ürün ailesi açar (yeni makine gerekir); **ÜR-GE** mevcut aileyi `1–5` seviye yükseltir (mevcut makinede üretilir, eski sürüm siparişleri iptal edilmez).
- Bilgiler aynı sektördeki tüm fabrikalarca paylaşılır; paralel projeler farklı olmalıdır; araştırma binası satılsa da kazanılan bilgiler korunur.

### 9.2. Sözleşme ve Pazarlık
- Müşteri fiyat söylemez; Satış & Pazarlama tahmini birim maliyeti raporlar, oyuncu üzerine ekleyeceği **kâr yüzdesini** girer.
- Pazarlamacının yeteneği kabul ihtimalini etkiler; büyük fark veya üst üste diretme müşteriyi kaçırır.
- Tahsilat teslim anında, parça ödemesi siparişte yapılır.

### 9.3. Finans, İflas, Vergi Teşviki ve Krediler
- Pozitif faaliyet kârından **`%10` oyun vergisi** alınır; Muhasebe personelinin `Teşvik Bilgisi` ile vergi teşvikleri araştırılabilir.
- Aynı anda **en fazla 1 aktif banka kredisi** kullanılabilir (taksit ve açılış eşikleri için bkz. [Balance.md](./Balance.md)).
- Nakit eksiye düşerse oyun bitmez; borç uyarısı açılır; varlık/indirimli stok satışı, kadro azaltma ve küçük kurtarma kredisi kullanılabilir.

### 9.4. Kilometre Taşları (Başarımlar) ve İlk Yatırım Yolu
- **5 Ana Tetikleyici:** `Prestij` *(ana)*, `Personel sayısı`, `Toplam kazanılan para`, `Yapılan sevkiyat sayısı`, `Toplam üretilen ürün adedi`.
- **Ödüller:** Bina ve yeni arazi kilitleri, nakit ödül, yeni sevkiyat araçları ve **Personel Eğitim mekaniğinin aktifleşmesi**.
- Kademeli kilit açma tablosu için bkz. [Balance.md](./Balance.md).

### 9.5. Rastgele Olumsuz Olaylar *(Faz 5'te Genişletilir)*
- **İlk 4 hafta (1. dönem)** rastgele olumsuz olay yoktur; sonrasında şirket genelinde iki olay arasında **en az 14 gün** bulunur *(oyuncu kararından doğan stok/teslimat sorunları bu sınıra girmez)*.
- Olumlu rastgele olay yoktur.
- Olası olağandışı olay/gider türleri: Makine arızası, iş kazası, elektrik kesintisi (jeneratör yakıtı), hırsızlık, doğal afet, araç arızası/kazası, vergi gecikme cezası.

### 9.6. Çoklu Fabrika ve Otonom Yönetim (`201+` Personel)
- **Şirket Geneli:** Para, Prestij, Şirket değeri, Banka kredisi, AR-GE/ÜR-GE, Başarımlar, Yıllık ekonomik artış oranı & fiyat endeksi.
- **Fabrika Özelinde:** Personeller, Mutluluk, Makineler, Stoklar, Üretim sırası, Sözleşmeler, Araçlar, Otomasyon.
- Toplam şirket çalışanı **`201`'e ilk kez ulaştığında** tesis bazlı otomasyon kalıcı açılır. Her tesis ayrı seçilir; otomatik tesisin **harcama tavanı** diğer fabrikaların bütçesini korur. Büyük yatırımlar ve işe alımlar oyuncudadır.
