# Factory Tycoon — Görsel Stil ve UX Rehberi

## 1. Sanat Yönetimi Vizyonu

**"Canlı ama sanayi ruhu"** — Temiz, okunabilir, renkli fakat gerçekçi organize sanayi kimliğini koruyan **3D Low Poly** endüstriyel yönetim estetiği.

- **Geometri:** Sade, net kenarlı low-poly mimari ve makineler; karmaşık mikro-detaylar yerine güçlü siluetler ve renk kodlaması.
- **Işıklandırma:** Sıcak gün ışığı (Directional Light), belirgin fakat yumuşak gölgeler, yüksek okunabilirlik.
- **Çevre:** Organize sanayi bölgesi hissi veren asfalt yollar, beton zeminler ve yol kenarlarında stilize canlı yeşil ağaçlar.

---

## 2. Resmî Renk Paleti (URP Materyal Standardı)

| Kullanım Alanı | Renk Adı | HEX |
|---|---|---|
| Fabrika cepheleri | Çelik mavisi | `#526D82` |
| Metal yüzeyler & çatılar | Antrasit | `#343A40` |
| Fabrika & avlu betonu | Beton grisi | `#B8B5AD` |
| Güvenlik çizgileri & şeritler | Sanayi sarısı | `#FFCC00` |
| Makineler & endüstriyel ekipman | Endüstriyel turuncu | `#E87522` |
| Çevre & bitki örtüsü | Canlı yeşil | `#76B947` |
| Gökyüzü & atmosfer | Açık turkuaz | `#A8E6E8` |
| Uyarılar, arıza & kritik ikonlar | Uyarı kırmızısı | `#D64545` |

---

## 3. Kamera, Arazi Grid'i ve Bina İçi Görünüm

- **Kamera Açısı:** Açılı kuşbakışı / izometrik RTS kamerası.
- **Kontroller:**
  - `360°` serbest döndürme (orbit)
  - Kademeli yakınlaştırma/uzaklaştırma (zoom)
  - Akıcı yatay kaydırma (pan)
- **Grid Görünürlüğü:** Kare tabanlı yerleştirme ızgarası **yalnızca inşaat / yerleştirme modunda** görünür; normal oynanışta zemin doğal organize sanayi görünümünde kalır.
- **Bina İçi Görünüm (Çatı Açılma Sistemi):**
  - Bir üretim binasına çift tıklandığında çatı görünmez hale gelir (fade/hide).
  - İçeride çalışan makineler, operatörler, istiflenmiş paletler ve forkliftler görünür.
  - Bant/kablo bağlama gibi mikro yerleşim zorunluluğu yoktur; görsel yaşam simülasyonu yansıtır.

---

## 4. Endüstriyel Detaylar, Araçlar ve NPC'ler

- **Mimari & Çevre Props (`Assets/_Project/Art/Models/`):**
  - Çatılarda havalandırma motorları, fabrika bacaları ve hafif duman efektleri
  - Sarı-siyah güvenlik şeritleri ve yükleme rampaları
  - Tel örgüler, güvenlik kulübeleri, elektrik trafoları ve jeneratörler
  - İstiflenmiş paletler ve yol kenarı stilize ağaçlar
- **Araçlar & NPC'ler:**
  - Hareket eden forkliftler, kamyon ve tır trafiği
  - Baretli ve reflektör yelekli çalışan NPC'ler
  - **Önemli Senkronizasyon Kuralı:** Sokaktaki araç ve NPC hareketleri görsel akışa göre çalışır; takvim hızıyla `1:1` fiziksel senkron zorunlu değildir (bkz. [Architecture.md](./Architecture.md)).

---

## 5. 7 Aşamalı İnşaat Animasyonu

Her yeni bina inşaatı normal hızda 2–3 oyun günü sürer ve ilerleme yüzdesine göre 7 görsel aşamadan geçer:

| İlerleme | Görsel Aşama |
|---|---|
| `%0–15` | Alan çevrilir, güvenlik bariyerleri kurulur |
| `%15–30` | Zemin tesviyesi ve beton temel atılır |
| `%30–50` | Çelik kolonlar ve taşıyıcı iskelet yükselir |
| `%50–70` | Dış duvarlar örülür / kaplanır |
| `%70–85` | Çatı ve pencereler yerleştirilir |
| `%85–95` | Havalandırma üniteleri ve endüstriyel detaylar eklenir |
| `%95–100` | İskeleler kalkar, bina faaliyete geçer |

- **Destekleyici Efektler:** Hareket eden vinçler, baretli inşaat işçileri, malzeme kamyonları, kaynak kıvılcımları, hafif toz partikülleri ve inşaat sesleri.

---

## 6. UI/UX ve Performans İlkeleri

### 6.1. Referans HUD Yerleşimi ve Arayüz İlkeleri
- **Üst Bilgi Çubuğu:** Tarih (`01.01.2024`), hız kontrolleri (`Duraklat`, `1×`, `2×`, `3×`, `4×`, `6×`, `8×`), nakit, prestij (taç ikonu), çalışan mutluluğu, personel sayısı, sözleşmeler/görev panosu ve bildirim zili.
- **Sol Dikey Menü:** Ayarlar, fabrika/inşaat menüsü, başarımlar (kilometre taşları), harita/tesisler arası geçiş.
- **Arazi & Mimari Referansları:** Sarı dış çerçeveli gri/krem yapılaşma parselleri, yaya geçitli ve trafik ışıklı organize sanayi yolları, ikiz yükleme rampalı binalar, çatı pencereleri (skylight), güneş panelleri ve çatı havalandırma üniteleri.
- **Etkileşim & Katmanlar:**
  - Bina üzerine gelindiğinde (hover) hızlı özet kartı.
  - Sorunlu binalarda (eksik operatör, depo dolu, arıza vb.) net uyarı ikonları (`#D64545` / `#FFCC00`).
  - Departmanlara göre filtreleme ve bilgi katmanları (üretim, mutluluk, trafik, depo yoğunluğu).
  - Personel kartlarında `1–100` pozitif radar yetenek grafiği + maaş beklentisi ayrı gösterim.
  - **Faz 5 (Grev Görseli):** Grev anında bina önünde toplu pankart göstergesi ve tıklayınca açılan talep/termin pazarlık penceresi.

### 6.2. Hedef Donanım & Optimizasyon (`Ryzen 7 5700U / 8 GB RAM`)
- Uzak binalar ve props için **LOD (Level of Detail)** grupları.
- Paylaşımlı URP renk paleti materyalleri / texture atlas ile düşük draw call (SRP Batcher uyumlu).
- Kamera dışında kalan fabrikaların 3D görselleştirmesi uyutulurken ekonomik simülasyonları arka planda hafif veri yapılarıyla hesaplanmaya devam eder.
