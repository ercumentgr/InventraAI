# İlerleme

- Ortam ve temel altyapı hazır. .NET 10 solution, altı kaynak katmanı, EF Core PostgreSQL migration'ları ve Docker Compose.
- API'de Identity, JWT ve refresh rotation, sabit roller, depo kapsamı, ürün arama ve CRUD, stok hareketi, atomik transfer, tek adımlı sayım, denetim ve XLSX hazır.
- WPF ekranları, Türkçe/İngilizce etiketler ve ZXing etiket PNG işlevi derlendi. Windows x64 yayınlandı. Windows çalıştırma testi ve ekran görüntüleri bekliyor.
- OpenAI, Gemini ve Ollama istemcileri salt okunur stok özeti için bağlandı. Harici sağlayıcı çalıştırma doğrulaması bekliyor.
- Son Release derlemesi 0 uyarı, 0 hata. Testler 12/12.
- Compose sağlık, oturum, demo, sayım listesi, XLSX, tekrar başlatma ve PostgreSQL yedek/geri yükleme senaryoları doğrulandı.
- SDK Docker imajı disk kotasına takıldığı için Compose yerel API yayını kullanıyor. Konteyner dosya sahipliği sorunu giderildi.
- Çalıştırma: README.md ve DEMO_GUIDE.md. Ayrıntılı kapsam: FINAL_REPORT.md.
- WPF Siparişler ekranı, tek satırlı alım ve satış, onay, iptal ve stok hareketiyle tamamlama eklendi.
- Sıradaki görevler Windows uçtan uca testi, çok satırlı siparişler, iade, transfer onay akışları ve canlı sağlayıcı doğrulaması.

- Satış geçmişine dayalı stok tahmini, talep senaryosu, yerel Tesseract OCR ve yetkili güvenlik özet ekranı eklendi. PostgreSQL yetki ve veri testleri geçti.
