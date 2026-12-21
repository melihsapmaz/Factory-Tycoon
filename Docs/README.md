# Factory Tycoon — Proje Dokümantasyonu

Bu klasör, **Factory Tycoon** (Windows PC, 3D Low Poly endüstriyel yönetim ve simülasyon oyunu) için tek doğruluk kaynağıdır (*Single Source of Truth*). Tüm oyun mekanikleri, sayısal denge tabloları, görsel dil ve Unity teknik mimarisi buradaki belgelere göre geliştirilir.

## Belge İndeksi

| Belge | İçerik |
|---|---|
| [GDD.md](./GDD.md) | **Oyun Tasarım Belgesi (v0.3):** Temel döngü, başlangıç akışı, sektörler, binalar, zaman/takvim, üretim/FIFO, İK/kıdem/emeklilik, AR-GE/ÜR-GE, sözleşmeler, finans/iflas, prestij ve 201+ personel otomasyonu. |
| [Balance.md](./Balance.md) | **Sayısal Denge & Formüller:** Bina/arazi maliyetleri, inşaat süreleri, makine kademeleri, başlangıç reçeteleri, 4 haftalık kârlılık simülasyonu, başabaş noktası, departman kapasiteleri, maaş/zam/enflasyon ve kredi tabloları. |
| [ArtStyle.md](./ArtStyle.md) | **Görsel Stil & UX Rehberi:** 3D Low Poly sanayi estetiği, HEX renk paleti, 360° kamera ve çatı açılma görünümü, 7 aşamalı inşaat animasyonu, çevre detayları ve hedef donanım performans ilkeleri. |
| [Architecture.md](./Architecture.md) | **Unity Teknik Mimari:** Klasör yapısı, `.asmdef` katman bağımlılıkları, görsel-simülasyon ayrımı, ScriptableObject veri modeli, zaman/tick mimarisi, Save/Load ve test stratejisi. |

## Proje Kimliği & Teknoloji Yığını

- **Oyun Adı:** Factory Tycoon *(KARO GAMES)*
- **Hedef Platform:** Windows (PC Desktop)
- **Motor & Render Pipeline:** Unity `6000.6.7f1` (`x86_64`) — Universal Render Pipeline (URP `17.6.0`)
- **Girdi Sistemi:** Unity New Input System (`com.unity.inputsystem`)
- **Hedef Donanım Tabanı:** Ryzen 7 5700U / 8 GB RAM sınıfı dahili grafikli PC'lerde akıcı çalışma
- **Tasarım Sürümü:** v0.4 *(v0.3 Ekonomik Denge + `FactoryBaskı.pdf` tam birleşimi)*
- **İlham Kaynakları:**
  - *Startup Company* — Şirket ve üretim yönetimi
  - *Civilization* — Stratejik arazi ve bina yerleşimi
  - *Football Manager* — Personel keşfi, radar yetenekleri ve gelişimi

## Geliştirme Fazları (Yol Haritası)

1. **Faz 0 — Temel & Altyapı *(Aktif)*:** Klasör yapısı, katmanlı `.asmdef` mimarisi, `.editorconfig`, `Docs/` dokümantasyonu, temel sahneler (`Bootstrap`, `MainMenu`, `Gameplay`), URP PC görsel temeli.
2. **Faz 1 — Çekirdek & Dünya:** Zaman/takvim/hız motoru (`Duraklat`, `1×–8×`, hız determinizmi), 360° izometrik kamera, ızgara (grid) ve bina yerleştirme/döndürme + 7 aşamalı inşaat sistemi.
3. **Faz 2 — Ekonomi & Üretim Döngüsü:** Başlangıç sektörleri (`Beyaz eşya` 14 ürün, `Mobilya ve dekorasyon` 6 aile), makineler, parça tedariki, FIFO + rezervasyon üretim sırası, hacim bazlı depolar, kalite/defo hesabı, sözleşme/pazarlık, ilk müşteri akışı ve 28 günlük dönem finansı.
4. **Faz 3 — İK, Hizmetler & Araştırma:** 11 rolün 6–7 eksenli pozitif radar yetenekleri, takım çalışması sinerjisi, zekâ–potansiyel ilişkisi, unvanlar, mutluluk/verim, 5+ yıl kıdem & tazminat, emeklilik (`60/64/65`), yıllık enflasyon & `%5` zam sınırı, vergi teşvikleri, işletme hizmetleri (yemekhane/temizlik/İSG/sigorta/eğitim), şirket geneli ortak AR-GE ve ÜR-GE.
5. **Faz 4 — Ölçekleme & Yaşam Döngüsü:** İlk yatırım kilit açma yolu, kademeli bina yükseltme (Seviye 1–5), banka kredileri ve borç/kurtarma akışı, prestij & kilometre taşları (başarımlar), rakip sıralaması, merkeze uzaklık parametreli çoklu fabrika, `201+` personelde fabrika otomasyonu, fabrika satış mağazası, Save/Load.
6. **Faz 5 — Son Faz (İleri Olaylar & Grev Mekaniği):** Fabrika geneli grev sistemi (pankart, üretim durması, talep/termin pazarlık penceresi), nadir olağandışı olaylar (hırsızlık, iş kazası, elektrik kesintisi/jeneratör, doğal afet, araç kazası) ve son cilalama.
